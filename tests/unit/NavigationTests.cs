// T-S3-03 : tests d'acceptation de la navigation, écrits depuis la spécification du ticket : A* avec heuristique octile
// sur la grille, graphe de clusters 32×32 pour les longues distances, lissage de chemin, champ de flux pour les groupes de
// plus de 8 destinations, file de requêtes tranchée dans le temps (budget : 0,5 ms par tick, quelle que soit la charge).
// Critères du sprint repris ici : 100 % des chemins trouvés sur 1 000 paires aléatoires (NAV_PAIRS, 200 par défaut dans
// tools/check), hash identique sur deux exécutions ; piège : cinquante demandes au même tick, unités coincées (débloquer).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Debug;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class NavigationTests
    {
        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return File.ReadAllText(Path.Combine(dir!.FullName, Path.Combine(parts)));
        }

        private static readonly IJsonReader Reader = new StrictJsonReader();

        private static MovementRules Movement() => MovementRules.Load(Reader, RepoFile("data", "base", "units", "movement.json"),
            "movement.json", RepoFile("data", "base", "units", "roles.json"), "roles.json");

        private static NavigationRules NavRules() =>
            NavigationRules.Load(Reader, RepoFile("data", "base", "units", "navigation.json"), "navigation.json");

        private static FVec2 Centre(int x, int y) => new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2));

        private static TacticalMap Open()
        {
            var map = new TacticalMap(512, 512);
            map.Grounds.Fill(GroundType.Grass);
            return map;
        }

        /// <summary>Mur vertical en x de y0 à y1 inclus (obstacle au passage).</summary>
        private static void Wall(TacticalMap map, int x, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                map.SetBlockers(x, y, BlockerFlags.Movement);
            }
        }

        private sealed class World
        {
            public World(TacticalMap map, int capacity, byte[]? woods = null)
            {
                Map = map;
                Woods = woods ?? Array.Empty<byte>();
                Rules = Movement();
                Soldiers = new Soldiers(capacity);
                Layers = new DerivedLayers(map, null, null);
                Movement = new SoldierMovement(Soldiers, map, Layers, Woods, Rules);
                Grid = new NavGrid(map, Layers, Woods, Rules);
                Nav = new Navigator(Soldiers, Movement, Grid, NavRules());
            }

            public TacticalMap Map { get; }

            public byte[] Woods { get; }

            public MovementRules Rules { get; }

            public Soldiers Soldiers { get; }

            public DerivedLayers Layers { get; }

            public SoldierMovement Movement { get; }

            public NavGrid Grid { get; }

            public Navigator Nav { get; }

            public int Add(FVec2 p) => Soldiers.Add(1, 0, Rules.RoleIndexOf("role.rifleman"), p, Fix.Zero, 100);

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Nav.Step();
                    Movement.Step();
                }
            }

            /// <summary>Planifie sans faire bouger personne, jusqu'à la fin de la demande (au plus 10 000 ticks).</summary>
            public PathStatus Plan(int soldier, FVec2 goal)
            {
                Nav.RequestPath(soldier, goal, Gait.Walk);
                for (int t = 0; t < 10000 && Nav.StatusOf(soldier) == PathStatus.Pending; t++)
                {
                    Nav.Step();
                }
                return Nav.StatusOf(soldier);
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Soldiers.WriteHash(h);
                Movement.WriteHash(h);
                Nav.WriteHash(h);
                return h.Digest();
            }
        }

        /// <summary>Scène générée (relief vallonné, maisons bloquantes, arbres) : la carte du jeu, pas un cas d'école.</summary>
        private static World Generated(ulong seed, int capacity)
        {
            DataRegistry<RegionProfile> profiles =
                RegionProfile.Load(Reader, RepoFile("data", "base", "map", "region_profiles.json"), "p.json");
            DataRegistry<PropDefinition> props = PropDefinition.Load(Reader, RepoFile("data", "base", "props", "props.json"), "props.json");
            DebugOverlayStyle style =
                DebugOverlayStyle.Load(Reader, RepoFile("data", "base", "render", "debug_overlays.json"), "debug_overlays.json");
            GeneratedMap generated = MapGenerator.Generate(profiles[profiles.IndexOf("region_profile.hilly")], seed);
            var scene = new OverlayScene(generated, props, style);
            return new World(scene.Map, capacity, generated.Woods.ToArray());
        }

        /// <summary>Vrai si aucun segment du chemin (depuis le départ) ne traverse une cellule bloquée.</summary>
        private static bool SegmentsPassables(World w, int soldier, FVec2 start, Func<int, bool>? forbidden = null)
        {
            FVec2 from = start;
            for (int k = 0; k < w.Nav.WaypointCount(soldier); k++)
            {
                FVec2 to = w.Nav.Waypoint(soldier, k);
                var walk = new GridTraversal(from, to, Fix.One);
                while (walk.MoveNext())
                {
                    int cell = (walk.Y * w.Map.Width) + walk.X;
                    if (w.Grid.WeightAt(cell) == 0 || (forbidden != null && forbidden(cell)))
                    {
                        return false;
                    }
                }
                from = to;
            }
            return true;
        }

        /// <summary>Composantes connexes de référence, par parcours en largeur indépendant (8 voisins, sans couper les coins).</summary>
        private static int[] Components(World w)
        {
            int width = w.Map.Width, n = w.Map.CellCount;
            var label = new int[n];
            label.AsSpan().Fill(-1);
            var queue = new Queue<int>();
            int next = 0;
            for (int s = 0; s < n; s++)
            {
                if (label[s] >= 0 || w.Grid.WeightAt(s) == 0)
                {
                    continue;
                }
                label[s] = next;
                queue.Enqueue(s);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), x = c % width, y = c / width;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx == 0 && dy == 0) || !w.Map.InBounds(nx, ny) || label[(ny * width) + nx] >= 0
                                || w.Grid.WeightAt((ny * width) + nx) == 0)
                            {
                                continue;
                            }
                            if (dx != 0 && dy != 0 && (w.Grid.WeightAt((y * width) + nx) == 0 || w.Grid.WeightAt((ny * width) + x) == 0))
                            {
                                continue;
                            }
                            label[(ny * width) + nx] = next;
                            queue.Enqueue((ny * width) + nx);
                        }
                    }
                }
                next++;
            }
            return label;
        }

        [Test]
        public void Donnees_FichierDuDepot_ValeursLues()
        {
            NavigationRules r = NavRules();
            Assert.That(r.ExpansionsPerTick, Is.GreaterThan(0));
            Assert.That(r.FlowFieldAboveMembers, Is.EqualTo(8), "champ de flux au-delà de 8 destinations (ticket)");
            Assert.That(r.StuckTicks, Is.GreaterThan(0));
            Assert.That(r.WaypointReach, Is.GreaterThan(Fix.Zero));
            Assert.Throws<JsonDataException>(() => NavigationRules.Load(Reader,
                RepoFile("data", "base", "units", "navigation.json").Replace("\"expansions_per_tick\"", "\"x\""), "n.json"));
        }

        [Test]
        public void Grille_Poids_SuiventLeTerrainEtLesObstacles()
        {
            TacticalMap map = Open();
            map.SetGround(10, 10, GroundType.Road);
            map.SetGround(11, 10, GroundType.Mud);
            map.SetGround(12, 10, GroundType.DeepWater);
            map.SetBlockers(13, 10, BlockerFlags.Movement);
            var woods = new byte[map.CellCount];
            woods[map.Index(14, 10)] = 1;
            var w = new World(map, 1, woods);
            int Weight(int x) => w.Grid.WeightAt(map.Index(x, 10));
            Assert.That(Weight(10), Is.LessThan(Weight(9)), "route moins chère que l'herbe");
            Assert.That(Weight(9), Is.LessThan(Weight(11)), "herbe moins chère que la boue");
            Assert.That(Weight(14), Is.GreaterThan(Weight(9)), "bois dense plus cher que l'herbe");
            Assert.That(Weight(12), Is.Zero, "eau profonde infranchissable");
            Assert.That(Weight(13), Is.Zero, "obstacle infranchissable");
        }

        [Test]
        public void Grille_Regions_UnMurCoupeLeClusterEtLesCoinsNeSeCoupentPas()
        {
            TacticalMap map = Open();
            Wall(map, 40, 32, 63); // coupe le cluster (1, 1) en deux, de bord à bord
            map.SetBlockers(100, 100, BlockerFlags.Movement); // deux cases en diagonale : passage interdit entre elles
            map.SetBlockers(101, 101, BlockerFlags.Movement);
            var w = new World(map, 1);
            Assert.That(NavGrid.ClusterSize, Is.EqualTo(32));
            Assert.That(w.Grid.RegionOf(map.Index(35, 40)), Is.Not.EqualTo(w.Grid.RegionOf(map.Index(45, 40))));
            Assert.That(w.Grid.RegionOf(map.Index(40, 40)), Is.EqualTo(-1));
            Assert.That(w.Grid.RegionOf(map.Index(5, 5)), Is.EqualTo(w.Grid.RegionOf(map.Index(30, 30))));
            Assert.That(w.Grid.CanStep(map.Index(100, 101), 1, -1), Is.False, "coin coupé");
            Assert.That(w.Grid.CanStep(map.Index(102, 101), 1, -1), Is.True);
        }

        [Test]
        public void Chemin_TerrainDegage_LisseEnLigneDroite()
        {
            var w = new World(Open(), 1);
            int s = w.Add(Centre(20, 20));
            Assert.That(w.Plan(s, Centre(300, 140)), Is.EqualTo(PathStatus.Found));
            Assert.That(w.Nav.WaypointCount(s), Is.EqualTo(1), "lissage : un seul segment");
            Assert.That(w.Nav.Waypoint(s, 0), Is.EqualTo(Centre(300, 140)), "dernier point = but exact");
        }

        [Test]
        public void Chemin_MurAvecBreche_ContourneParLaBreche()
        {
            TacticalMap map = Open();
            Wall(map, 200, 0, 299);
            Wall(map, 200, 301, 511); // brèche en y = 300, loin des deux extrémités
            var w = new World(map, 1);
            int s = w.Add(Centre(100, 100));
            Assert.That(w.Plan(s, Centre(300, 100)), Is.EqualTo(PathStatus.Found));
            Assert.That(SegmentsPassables(w, s, Centre(100, 100)), Is.True);
            Assert.That(w.Nav.WaypointCount(s), Is.InRange(2, 6), "lissage : quelques segments, pas une case par case");
        }

        [Test]
        public void Chemin_RouteAutourDeLaBoue_PrefereLeDetourMoinsCher()
        {
            TacticalMap map = Open();
            for (int y = 50; y <= 250; y++)
            {
                for (int x = 100; x <= 300; x++)
                {
                    map.SetGround(x, y, GroundType.Mud);
                }
            }
            for (int x = 90; x <= 310; x++)
            {
                map.SetGround(x, 49, GroundType.Road); // route au nord du bourbier : 220 m sur route contre 200 m dans la boue
            }
            var w = new World(map, 1);
            int s = w.Add(Centre(90, 51));
            Assert.That(w.Plan(s, Centre(310, 51)), Is.EqualTo(PathStatus.Found));
            Assert.That(SegmentsPassables(w, s, Centre(90, 51), c => map.Grounds[c] == GroundType.Mud), Is.True,
                "le lissage ne coupe pas par la boue");
        }

        [Test]
        public void Chemin_ButEnfermeOuBloque_Introuvable()
        {
            TacticalMap map = Open();
            for (int i = 200; i <= 220; i++)
            {
                map.SetGround(i, 200, GroundType.DeepWater);
                map.SetGround(i, 220, GroundType.DeepWater);
                map.SetGround(200, i, GroundType.DeepWater);
                map.SetGround(220, i, GroundType.DeepWater);
            }
            var w = new World(map, 2);
            int a = w.Add(Centre(20, 20));
            int b = w.Add(Centre(21, 20));
            Assert.That(w.Plan(a, Centre(210, 210)), Is.EqualTo(PathStatus.NotFound), "île fermée");
            Assert.That(w.Plan(b, Centre(200, 205)), Is.EqualTo(PathStatus.NotFound), "but dans l'eau");
            Assert.That(w.Nav.WaypointCount(a), Is.Zero);
        }

        [Test]
        public void Paires_CarteGeneree_TousLesCheminsAccessiblesTrouves()
        {
            int pairs = int.TryParse(Environment.GetEnvironmentVariable("NAV_PAIRS"), out int p) ? p : 200;
            World w = Generated(11, 1);
            w.Add(Centre(0, 0));
            int[] component = Components(w);
            var rng = Pcg32.ForStream(5, "tests");
            int found = 0, reachable = 0, width = w.Map.Width;
            for (int i = 0; i < pairs; i++)
            {
                int a, b;
                do
                {
                    a = (int)rng.NextUInt((uint)w.Map.CellCount);
                }
                while (component[a] < 0);
                do
                {
                    b = (int)rng.NextUInt((uint)w.Map.CellCount);
                }
                while (component[b] < 0);
                FVec2 start = Centre(a % width, a / width);
                w.Soldiers.SetPosition(0, start);
                PathStatus status = w.Plan(0, Centre(b % width, b / width));
                bool expected = component[a] == component[b];
                reachable += expected ? 1 : 0;
                Assert.That(status, Is.EqualTo(expected ? PathStatus.Found : PathStatus.NotFound), $"paire {i} : {a} -> {b}");
                if (status == PathStatus.Found)
                {
                    found++;
                    Assert.That(SegmentsPassables(w, 0, start), Is.True, $"paire {i} : segment bloqué");
                }
            }
            TestContext.WriteLine($"{found} chemins trouvés sur {reachable} paires accessibles ({pairs} paires)");
            Assert.That(found, Is.EqualTo(reachable));
            Assert.That(reachable, Is.GreaterThan(pairs / 2), "carte surtout connexe");
        }

        private static World FiftyRequests(out int count)
        {
            World w = Generated(3, 50);
            int[] component = Components(w);
            var rng = Pcg32.ForStream(9, "tests");
            int width = w.Map.Width, main = component[w.Map.Index(256, 256)];
            Assert.That(main, Is.GreaterThanOrEqualTo(0));
            count = 50;
            for (int i = 0; i < count; i++)
            {
                int a, b;
                do
                {
                    a = (int)rng.NextUInt((uint)w.Map.CellCount);
                    b = (int)rng.NextUInt((uint)w.Map.CellCount);
                }
                while (component[a] != main || component[b] != main);
                w.Soldiers.SetPosition(w.Add(Centre(a % width, a / width)), Centre(a % width, a / width));
                w.Nav.RequestPath(i, Centre(b % width, b / width), Gait.Run);
            }
            return w;
        }

        [Test]
        public void File_CinquanteDemandesAuMemeTick_BudgetParTickTenu()
        {
            World w = FiftyRequests(out int count);
            NavigationRules rules = NavRules();
            var times = new List<double>();
            int ticks = 0;
            int Pending()
            {
                int n = 0;
                for (int i = 0; i < count; i++)
                {
                    n += w.Nav.StatusOf(i) == PathStatus.Pending ? 1 : 0;
                }
                return n;
            }
            w.Nav.Step(); // première passe : chauffe du JIT
            while (Pending() > 0 && ticks < 20000)
            {
                long t0 = Stopwatch.GetTimestamp();
                w.Nav.Step();
                times.Add((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
                w.Movement.Step(); // les soldats servis avancent (sans quoi « débloquer » les remettrait en file)
                Assert.That(w.Nav.LastTickExpansions, Is.LessThanOrEqualTo(rules.ExpansionsPerTick + w.Grid.RegionCount + (8 * 2 * w.Map.Width)),
                    "budget par tick, plus une recherche abstraite et un point de lissage (8 segments) au plus");
                ticks++;
            }
            Assert.That(Pending(), Is.Zero, "toutes les demandes servies");
            times.Sort();
            double p95 = times[(int)(times.Count * 0.95)];
            TestContext.WriteLine($"{ticks} ticks, médiane {times[times.Count / 2]:F3} ms, p95 {p95:F3} ms, max {times[^1]:F3} ms");
            Assert.That(p95, Is.LessThan(0.5), "budget de 0,5 ms par tick");
            Assert.That(w.Nav.StatusOf(0), Is.EqualTo(PathStatus.Found));
        }

        [Test]
        public void File_PremierArrivePremierServi()
        {
            var w = new World(Open(), 3);
            for (int i = 0; i < 3; i++)
            {
                w.Add(Centre(10 + i, 10));
            }
            w.Nav.RequestPath(2, Centre(400, 400), Gait.Walk);
            w.Nav.RequestPath(0, Centre(400, 410), Gait.Walk);
            w.Nav.RequestPath(1, Centre(400, 420), Gait.Walk);
            while (w.Nav.StatusOf(2) == PathStatus.Pending)
            {
                Assert.That(w.Nav.StatusOf(0), Is.EqualTo(PathStatus.Pending));
                w.Nav.Step();
            }
            Assert.That(w.Nav.StatusOf(1), Is.EqualTo(PathStatus.Pending).Or.EqualTo(PathStatus.Found));
        }

        [Test]
        public void Groupe_PlusDeHuit_UnChampDeFluxEtTousArrivent()
        {
            TacticalMap map = Open();
            Wall(map, 150, 0, 399);
            var w = new World(map, 20);
            var squad = new int[12];
            var pair = new int[8];
            for (int i = 0; i < squad.Length; i++)
            {
                squad[i] = w.Add(Centre(50 + (i % 4 * 2), 50 + (i / 4 * 2)));
            }
            for (int i = 0; i < pair.Length; i++)
            {
                pair[i] = w.Add(Centre(60 + (i * 2), 100));
            }
            w.Nav.RequestGroup(squad, Centre(250, 50), Gait.Run);
            w.Nav.RequestGroup(pair, Centre(250, 100), Gait.Run);
            w.Run(SoldierMovement.TicksPerSecond * 300);
            foreach (int s in squad)
            {
                Assert.That(w.Nav.UsesFlowField(s), Is.True, "12 > 8 : champ de flux");
                Assert.That((w.Soldiers.PositionOf(s) - Centre(250, 50)).Length, Is.LessThan((Fix)3), $"soldat {s} arrivé");
            }
            foreach (int s in pair)
            {
                Assert.That(w.Nav.UsesFlowField(s), Is.False, "8 : chemins individuels");
                Assert.That((w.Soldiers.PositionOf(s) - Centre(250, 100)).Length, Is.LessThan((Fix)3), $"soldat {s} arrivé");
            }
        }

        [Test]
        public void Suivi_ObstacleApparuEnRoute_DebloqueEtArrive()
        {
            TacticalMap map = Open();
            var w = new World(map, 1);
            int s = w.Add(Centre(50, 100));
            w.Nav.RequestPath(s, Centre(250, 100), Gait.Run);
            w.Run(40);
            Wall(map, 150, 50, 150); // posé sur la ligne droite déjà planifiée
            w.Layers.MarkAllDirty();
            w.Layers.RecomputeDirty();
            w.Grid.Rebuild();
            w.Run(SoldierMovement.TicksPerSecond * 200);
            Assert.That((w.Soldiers.PositionOf(s) - Centre(250, 100)).Length, Is.LessThan(Fix.One), "débloqué puis arrivé");
            Assert.That(w.Nav.StatusOf(s), Is.EqualTo(PathStatus.Found));
        }

        [Test]
        public void Determinisme_DeuxExecutions_HashIdentique()
        {
            ulong Once()
            {
                World w = FiftyRequests(out _);
                int[] group = new int[10];
                for (int i = 0; i < group.Length; i++)
                {
                    group[i] = 40 + i;
                }
                w.Nav.RequestGroup(group, w.Soldiers.PositionOf(0), Gait.Walk);
                w.Run(400);
                return w.Hash();
            }
            Assert.That(Once(), Is.EqualTo(Once()));
        }

        [Test]
        public void Step_ApresChauffe_AucuneAllocation()
        {
            World w = FiftyRequests(out _);
            w.Run(600);
            w.Nav.RequestPath(0, w.Soldiers.PositionOf(1), Gait.Walk);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(100);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
