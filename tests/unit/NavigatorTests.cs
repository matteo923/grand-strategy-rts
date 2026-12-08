// T-S3-03 : tests d'acceptation de la file de requêtes et du suivi des chemins, écrits depuis la spécification du ticket :
// champ de flux pour les groupes de plus de 8 destinations, file de requêtes tranchée dans le temps (budget : 0,5 ms par
// tick, quelle que soit la charge). Piège du sprint : cinquante soldats qui demandent un chemin au même tick. Critère du
// sprint : hash identique sur deux exécutions (et après un snapshot pris au milieu d'une recherche).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class NavigatorTests
    {
        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private sealed class World
        {
            public World(TacticalMap map, int capacity, NavigationRules? rules = null)
            {
                MovementRules movement = NavigationTests.Movement();
                Rules = rules ?? NavigationTests.Rules();
                Soldiers = new Soldiers(capacity);
                var layers = new DerivedLayers(map, null, null);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), movement);
                Grid = new NavGrid(map, layers, Array.Empty<byte>(), movement);
                Navigator = new Navigator(Soldiers, Movement, Grid, new ClusterGraph(Grid, Rules.ClusterSize), Rules);
                Rifleman = movement.RoleIndexOf("role.rifleman");
            }

            public NavigationRules Rules { get; }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public NavGrid Grid { get; }

            public Navigator Navigator { get; }

            public int Rifleman { get; }

            public int Add(int x, int y) => Soldiers.Add(1, 0, Rifleman, Cell(x, y), Fix.Zero, 100);

            public void Tick()
            {
                Navigator.Step();
                Movement.Step();
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Tick();
                }
            }
        }

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(FVec2.DistanceSquared(a, b).Raw / 4294967296.0);

        private static TacticalMap WalledMap()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 250, 180, 258, 320);
            return map;
        }

        [Test]
        public void RequestMove_MurEntreSoldatEtBut_LeContourneEtArrive()
        {
            var w = new World(WalledMap(), 1);
            w.Add(200, 250);
            w.Navigator.RequestMove(0, Cell(300, 250), Gait.Run);
            Assert.That(w.Navigator.HasGoal(0), Is.True);
            w.Run(20 * 120);
            Assert.That(Distance(w.Soldiers.PositionOf(0), Cell(300, 250)), Is.LessThan(0.01), "arrivé derrière le mur");
            Assert.That(w.Navigator.HasGoal(0), Is.False, "ordre terminé");
            Assert.That(w.Soldiers.StateOf(0), Is.EqualTo(SoldierState.Idle));
        }

        [Test]
        public void RequestMove_CheminVisible_PointsRestantsJusquAuBut()
        {
            var w = new World(WalledMap(), 1);
            w.Add(200, 250);
            w.Navigator.RequestMove(0, Cell(300, 250), Gait.Walk);
            w.Run(3);
            int n = w.Navigator.WaypointCount(0);
            Assert.That(n, Is.GreaterThanOrEqualTo(2), "le chemin passe par un bout du mur");
            Assert.That(w.Navigator.Waypoint(0, n - 1), Is.EqualTo(Cell(300, 250)));
            var points = new List<FVec2>();
            for (int k = 0; k < n; k++)
            {
                points.Add(w.Navigator.Waypoint(0, k));
            }
            NavigationTests.AssertWalkable(w.Grid, w.Soldiers.PositionOf(0), points);
        }

        [Test]
        public void RequestMove_NouvelOrdreAvantLaReponse_RemplaceLAncien()
        {
            var w = new World(WalledMap(), 1);
            w.Add(200, 250);
            w.Navigator.RequestMove(0, Cell(300, 250), Gait.Walk);
            w.Navigator.RequestMove(0, Cell(100, 100), Gait.Walk);
            w.Run(20 * 240);
            Assert.That(Distance(w.Soldiers.PositionOf(0), Cell(100, 100)), Is.LessThan(0.01));
        }

        [Test]
        public void RequestMove_ButInaccessible_SoldatSArreteSansOrdre()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 300, 0, 302, 511);
            var w = new World(map, 1);
            w.Add(200, 250);
            w.Navigator.RequestMove(0, Cell(400, 250), Gait.Walk);
            w.Run(200);
            Assert.That(w.Navigator.HasGoal(0), Is.False);
            Assert.That(w.Movement.HasDestination(0), Is.False);
        }

        private static World FiftyFarRequests(int seed)
        {
            TacticalMap map = WalledMap();
            NavigationTests.Wall(map, 60, 300, 450, 304);
            var w = new World(map, 50);
            var random = new Pcg32((ulong)seed, 1);
            for (int i = 0; i < 50; i++)
            {
                w.Add(20 + (i % 10) * 2, 20 + (i / 10) * 2);
            }
            for (int i = 0; i < 50; i++)
            {
                w.Navigator.RequestMove(i, Cell(300 + (int)random.NextUInt(200), 320 + (int)random.NextUInt(180)), Gait.Walk);
            }
            return w;
        }

        [Test]
        public void Step_CinquanteRequetesAuMemeTick_TravailParTickBorneParLeBudget()
        {
            World w = FiftyFarRequests(1);
            int ticks = 0;
            while (w.Navigator.PendingCount > 0)
            {
                w.Tick();
                Assert.That(w.Navigator.LastTickWork, Is.InRange(1, w.Rules.WorkUnitsPerTick), $"tick {ticks}");
                Assert.That(++ticks, Is.LessThan(2000), "file jamais vidée");
            }
            TestContext.WriteLine($"50 requêtes servies en {ticks} ticks");
            for (int i = 0; i < 50; i++)
            {
                Assert.That(w.Navigator.WaypointCount(i), Is.GreaterThan(0), $"soldat {i} sans chemin");
            }
        }

        [Test]
        public void Step_CinquanteRequetesAuMemeTick_SousUneDemiMillisecondeParTick()
        {
            FiftyFarRequests(2).Run(40); // chauffe (compilation à la volée)
            double best = double.MaxValue;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                // File saturée : chaque tick consomme tout le budget. Moyenne par tick, meilleure de trois répétitions
                // (comme tools/perf.py : le bruit de la machine ne fait que ralentir).
                World w = FiftyFarRequests(1);
                var watch = new Stopwatch();
                int ticks = 0;
                while (w.Navigator.PendingCount > 0)
                {
                    watch.Start();
                    w.Navigator.Step();
                    watch.Stop();
                    ticks++;
                    w.Movement.Step();
                }
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds / ticks);
                TestContext.WriteLine($"essai {attempt} : {ticks} ticks, {watch.Elapsed.TotalMilliseconds / ticks:F3} ms par tick");
            }
            Assert.That(best, Is.LessThan(0.5), "budget de 0,5 ms par tick");
        }

        [Test]
        public void RequestGroupMove_PlusDeHuitDestinations_UnChampDeFlux()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 250, 225, 258, 262); // détour dans la marge du champ
            var w = new World(map, 12);
            var soldiers = new int[12];
            var goals = new FVec2[12];
            for (int i = 0; i < 12; i++)
            {
                soldiers[i] = w.Add(200 + (i % 4) * 2, 240 + (i / 4) * 2);
                goals[i] = Cell(300 + (i % 4) * 2, 240 + (i / 4) * 2);
            }
            w.Navigator.RequestGroupMove(soldiers, goals, Gait.Run);
            Assert.That(w.Navigator.FlowFieldCount, Is.EqualTo(1));
            w.Run(20 * 150);
            for (int i = 0; i < 12; i++)
            {
                Assert.That(Distance(w.Soldiers.PositionOf(i), goals[i]), Is.LessThan(1.0), $"soldat {i} pas arrivé");
            }
        }

        [Test]
        public void RequestGroupMove_HuitDestinations_CheminsIndividuels()
        {
            var w = new World(WalledMap(), 8);
            var soldiers = new int[8];
            var goals = new FVec2[8];
            for (int i = 0; i < 8; i++)
            {
                soldiers[i] = w.Add(200 + i * 2, 250);
                goals[i] = Cell(300 + i * 2, 250);
            }
            w.Navigator.RequestGroupMove(soldiers, goals, Gait.Run);
            Assert.That(w.Navigator.FlowFieldCount, Is.Zero);
            Assert.That(w.Navigator.PendingCount, Is.EqualTo(8));
        }

        [Test]
        public void Step_SuiviDeChemin_AucuneAllocation()
        {
            var w = new World(WalledMap(), 40);
            for (int i = 0; i < 40; i++)
            {
                w.Add(150 + (i % 8) * 2, 200 + (i / 8) * 2);
                w.Navigator.RequestMove(i, Cell(350 + (i % 8) * 2, 200 + (i / 8) * 2), Gait.Walk);
            }
            while (w.Navigator.PendingCount > 0)
            {
                w.Tick();
            }
            w.Run(5);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(100);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        // Simulation complète, budget réduit pour que les recherches s'étalent sur plusieurs ticks.
        private static ulong[] Play(int saveAt, int threshold)
        {
            string text = NavigationTests.RepoFile("data", "base", "units", "navigation.json")
                .Replace("\"work_units_per_tick\": 400", "\"work_units_per_tick\": 300")
                .Replace("\"flow_field_group_threshold\": 8", $"\"flow_field_group_threshold\": {threshold}");
            NavigationRules rules = NavigationTests.Rules(text);
            Assert.That(rules.WorkUnitsPerTick, Is.EqualTo(300));
            TacticalMap map = WalledMap();
            MovementRules movement = NavigationTests.Movement();
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement, 20, rules);
            int rifleman = movement.RoleIndexOf("role.rifleman");
            for (int i = 0; i < 20; i++)
            {
                sim.Soldiers.Add(1, i / 10, rifleman, Cell(220 + (i % 5) * 2, 240 + (i / 5) * 2), Fix.Zero, 100);
            }
            var runner = new SimRunner(sim, new CommandQueue(), 20);
            for (int i = 0; i < 20; i++)
            {
                runner.Queue.Enqueue(InfantryCommands.Move(5, 0, i, sim.Soldiers.UidOf(i), Cell(300 + (i % 5) * 2, 240 + (i / 5) * 2), Gait.Run));
            }
            var hashes = new ulong[1500];
            for (int t = 0; t < hashes.Length; t++)
            {
                if (t == saveAt)
                {
                    Assert.That(sim.Navigation!.PendingCount, Is.GreaterThan(0), "snapshot pris pendant une recherche");
                    var ms = new MemoryStream();
                    sim.Save(ms);
                    ms.Position = 0;
                    sim.Load(ms);
                }
                runner.Step();
                hashes[t] = sim.Hash();
            }
            Assert.That(Distance(sim.Soldiers.PositionOf(0), Cell(300, 240)), Is.LessThan(3.0), "le groupe a franchi le mur");
            return hashes;
        }

        [TestCase(8)]
        [TestCase(100)]
        public void Simulation_DeuxExecutions_MemeHash(int threshold)
        {
            Assert.That(Play(-1, threshold), Is.EqualTo(Play(-1, threshold)));
        }

        [TestCase(8)]
        [TestCase(100)]
        public void Simulation_SnapshotPendantUneRecherche_SuiteIdentique(int threshold)
        {
            Assert.That(Play(7, threshold), Is.EqualTo(Play(-1, threshold)));
        }

        [Test]
        public void Simulation_OrdreDeGroupeAuMemeTick_ChampDeFlux()
        {
            NavigationRules rules = NavigationTests.Rules();
            TacticalMap map = WalledMap();
            MovementRules movement = NavigationTests.Movement();
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement, 10, rules);
            for (int i = 0; i < 10; i++)
            {
                sim.Soldiers.Add(1, 0, movement.RoleIndexOf("role.rifleman"), Cell(220 + i * 2, 240), Fix.Zero, 100);
            }
            var commands = new Command[10];
            for (int i = 0; i < 10; i++)
            {
                commands[i] = InfantryCommands.Move(0, 0, i, sim.Soldiers.UidOf(i), Cell(300 + i * 2, 240), Gait.Walk);
            }
            sim.Tick(commands);
            Assert.That(sim.Navigation!.FlowFieldCount, Is.EqualTo(1), "10 ordres d'un joueur au même tick : un groupe");
        }
    }
}
