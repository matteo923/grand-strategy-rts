// T-S3-08 (correctif de la clôture S3) : tests d'acceptation de l'état « débloquer » (piège du sprint S3 : « unités
// coincées dans les portes : prévoir un état débloquer »), écrits depuis le constat de la clôture : un soldat poussé
// par la séparation contre une cellule infranchissable, dont le pas droit vers son point de passage entre dans le mur,
// ne bougeait plus jamais (et son chef l'attendait sans fin). Spécification :
// 1. chaque tick où le pas est refusé par le terrain compte ; le compteur repart à zéro dès qu'un pas passe ou à l'arrêt ;
// 2. un soldat qui suit un chemin (ou un champ de flux) et dont le compteur atteint `stuck_ticks` (navigation.json)
//    redemande un chemin depuis sa position, puis le suit point par point (sans valider un point à moins d'une cellule,
//    car la ligne droite vers le suivant n'est sûre que depuis lui) ;
// 3. compteur et mode strict dans le hash et le snapshot ; zéro allocation par tick.
// (Un glissement le long du mur, essayé d'abord, faisait se chevaucher les escouades formées plus d'une seconde : retiré.)
using System;
using System.IO;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class UnstickTests
    {
        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static FVec2 At(double x, double y) =>
            new FVec2(Fix.FromRaw((long)Math.Round(x * 4294967296.0)), Fix.FromRaw((long)Math.Round(y * 4294967296.0)));

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(FVec2.DistanceSquared(a, b).Raw / 4294967296.0);

        private sealed class World
        {
            public World(TacticalMap map, int capacity)
            {
                MovementRules movement = NavigationTests.Movement();
                Rules = NavigationTests.Rules();
                Soldiers = new Soldiers(capacity);
                var layers = new DerivedLayers(map, null, null);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), movement);
                var grid = new NavGrid(map, layers, Array.Empty<byte>(), movement);
                Navigator = new Navigator(Soldiers, Movement, grid, new ClusterGraph(grid, Rules.ClusterSize), Rules);
                Rifleman = movement.RoleIndexOf("role.rifleman");
            }

            public NavigationRules Rules { get; }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Navigator Navigator { get; }

            public int Rifleman { get; }

            public int Add(FVec2 at) => Soldiers.Add(1, 0, Rifleman, at, Fix.Zero, 100);

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Navigator.Step();
                    Movement.Step();
                }
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Soldiers.WriteHash(h);
                Movement.WriteHash(h);
                Navigator.WriteHash(h);
                return h.Digest();
            }
        }

        // Mur horizontal : cellules x de 10 à 30, y = 10.
        private static TacticalMap HorizontalWall()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 10, 10, 30, 10);
            return map;
        }

        [Test]
        public void Donnees_StuckTicks_LuDansNavigationJson()
        {
            Assert.That(NavigationTests.Rules().StuckTicks, Is.EqualTo(20));
            string text = NavigationTests.RepoFile("data", "base", "units", "navigation.json")
                .Replace("\"stuck_ticks\": 20", "\"stuck_ticks\": 0");
            Assert.That(() => NavigationTests.Rules(text), Throws.Exception.With.Message.Contains("stuck_ticks"));
        }

        [Test]
        public void Step_ButDroitDerriereLeMur_CompteurCroitSansBouger()
        {
            var w = new World(HorizontalWall(), 1);
            int s = w.Add(At(20.5, 9.98));
            w.Movement.SetDestination(s, At(20.5, 14.5), Gait.Walk); // plein sud, derrière le mur
            w.Run(7);
            Assert.That(w.Movement.BlockedTicksOf(s), Is.EqualTo(7));
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(At(20.5, 9.98)));
            w.Movement.Stop(s);
            Assert.That(w.Movement.BlockedTicksOf(s), Is.Zero, "remis à zéro à l'arrêt");
        }

        [Test]
        public void Navigator_SoldatPousseContreUnMurSurSonChemin_RedemandeUnCheminEtArrive()
        {
            // Mur vertical x = 100, y de 95 à 105 : le chemin de (90, 100) à (110, 100) passe par un bout du mur.
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 100, 95, 100, 105);
            var w = new World(map, 1);
            int s = w.Add(Cell(90, 100));
            FVec2 goal = Cell(110, 100);
            w.Navigator.RequestMove(s, goal, Gait.Walk);
            for (int t = 0; t < 2000 && w.Navigator.WaypointCount(s) != 1; t++)
            {
                w.Run(1);
            }
            Assert.That(w.Navigator.WaypointCount(s), Is.EqualTo(1), "dernier point de passage : le but");
            // Comme la séparation à la clôture S3 : le soldat se retrouve à l'ouest du mur, but droit à l'est derrière lui.
            w.Soldiers.SetPosition(s, At(99.98, 100.5));
            w.Run(w.Rules.StuckTicks);
            Assert.That(w.Movement.BlockedTicksOf(s), Is.EqualTo(w.Rules.StuckTicks), "seuil atteint au mouvement");
            Assert.That(w.Navigator.WaypointCount(s), Is.EqualTo(1), "pas encore débloqué");
            w.Run(1); // le navigateur, premier système du tick suivant, voit le seuil
            Assert.That(w.Movement.BlockedTicksOf(s), Is.Zero, "nouveau chemin demandé : arrêt, compteur à zéro");
            Assert.That(w.Navigator.IsStrict(s), Is.True, "chemin de déblocage suivi point par point");
            w.Run(60 * 20);
            Assert.That(w.Navigator.HasGoal(s), Is.False);
            Assert.That(Distance(w.Soldiers.PositionOf(s), goal), Is.LessThan(0.01), "arrivé par le nouveau chemin");
            w.Navigator.RequestMove(s, Cell(90, 100), Gait.Walk);
            Assert.That(w.Navigator.IsStrict(s), Is.False, "un nouvel ordre rend la validation à moins d'une cellule");
        }

        private static (World w, int s) Blocked(int ticks)
        {
            var w = new World(HorizontalWall(), 1);
            int s = w.Add(At(20.5, 9.98));
            w.Movement.SetDestination(s, At(20.5, 14.5), Gait.Walk);
            w.Run(ticks);
            return (w, s);
        }

        [Test]
        public void Hash_CompteurDeBlocage_EntreDansLeHash()
        {
            Assert.That(Blocked(3).w.Hash(), Is.Not.EqualTo(Blocked(4).w.Hash()), "même position, compteurs 3 et 4");
            var a = new World(HorizontalWall(), 1);
            var b = new World(HorizontalWall(), 1);
            a.Add(At(20.5, 9.98));
            b.Add(At(20.5, 9.98));
            a.Movement.SetDestination(0, At(20.5, 14.5), Gait.Walk);
            b.Movement.SetDestination(0, At(20.5, 14.5), Gait.Walk);
            a.Run(5);
            b.Run(5);
            Assert.That(a.Hash(), Is.EqualTo(b.Hash()));
            a.Movement.SetDestination(0, At(20.5, 14.5), Gait.Walk);
            a.Run(1);
            b.Run(1);
            Assert.That(a.Movement.BlockedTicksOf(0), Is.EqualTo(6), "une nouvelle destination ne remet pas le compteur à zéro");
            Assert.That(a.Hash(), Is.EqualTo(b.Hash()));
        }

        [Test]
        public void Snapshot_CompteurDeBlocage_ReluALIdentique()
        {
            (World w, int s) = Blocked(9);
            var ms = new MemoryStream();
            var writer = new SnapshotWriter(ms, 1);
            w.Movement.Save(writer);
            writer.Complete();
            ms.Position = 0;
            (World fresh, _) = Blocked(0);
            var reader = new SnapshotReader(ms);
            fresh.Movement.Load(reader);
            reader.ReadEnd();
            Assert.That(fresh.Movement.BlockedTicksOf(s), Is.EqualTo(9));
            w.Run(5);
            fresh.Run(5);
            Assert.That(fresh.Hash(), Is.EqualTo(w.Hash()));
        }

        [Test]
        public void Step_SoldatBloqueEtSoldatEnMarche_AucuneAllocation()
        {
            var w = new World(HorizontalWall(), 2);
            w.Add(At(20.5, 9.98));
            w.Add(At(15.5, 5.5));
            w.Movement.SetDestination(0, At(20.5, 14.5), Gait.Walk);
            w.Movement.SetDestination(1, At(15.5, 2.5), Gait.Walk);
            w.Run(3);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(50);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
