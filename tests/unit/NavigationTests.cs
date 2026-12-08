// T-S3-03 : tests d'acceptation de la recherche de chemin, écrits depuis la spécification du ticket : A* avec heuristique
// octile sur la grille, graphe de clusters 32×32 pour les longues distances, lissage de chemin, travail découpé en
// tranches (budget par tick). Critère du sprint repris ici : 100 % des chemins trouvés sur 1 000 paires aléatoires
// (NAV_PAIRS règle le nombre de paires ; 1 000 par défaut). Coût d'une cellule = inverse du multiplicateur de vitesse
// de T-S3-02 ; pas droit × 10, pas diagonal × 14, jamais de coin coupé.
using System;
using System.Collections.Generic;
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
        internal static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return File.ReadAllText(Path.Combine(dir!.FullName, Path.Combine(parts)));
        }

        internal static MovementRules Movement() => MovementRules.Load(new StrictJsonReader(),
            RepoFile("data", "base", "units", "movement.json"), "movement.json",
            RepoFile("data", "base", "units", "roles.json"), "roles.json");

        internal static NavigationRules Rules(string? text = null) => NavigationRules.Load(new StrictJsonReader(),
            text ?? RepoFile("data", "base", "units", "navigation.json"), "navigation.json");

        internal static FVec2 Cell(int x, int y) => new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2));

        internal static TacticalMap Grass()
        {
            var map = new TacticalMap(512, 512);
            map.Grounds.Fill(GroundType.Grass);
            return map;
        }

        internal static void Wall(TacticalMap map, int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    map.Grounds[y * map.Width + x] = GroundType.DeepWater;
                }
            }
        }

        internal static NavGrid Grid(TacticalMap map, DerivedLayers? layers = null, byte[]? woods = null) =>
            new NavGrid(map, layers ?? new DerivedLayers(map, null, null), woods ?? Array.Empty<byte>(), Movement());

        private static PathFinder Finder(NavGrid grid) => new PathFinder(grid, new ClusterGraph(grid, Rules().ClusterSize));

        private static void RunToEnd(PathFinder finder)
        {
            for (int guard = 0; finder.Status == SearchStatus.Running; guard++)
            {
                Assert.That(guard, Is.LessThan(1_000_000), "recherche sans fin");
                finder.Advance(1000);
            }
        }

        private static List<FVec2> Waypoints(PathFinder finder)
        {
            var list = new List<FVec2>();
            for (int k = 0; k < finder.WaypointCount; k++)
            {
                list.Add(finder.Waypoint(k));
            }
            return list;
        }

        // Chaque segment du chemin lissé ne traverse que des cellules franchissables.
        internal static void AssertWalkable(NavGrid grid, FVec2 start, IReadOnlyList<FVec2> waypoints)
        {
            FVec2 from = start;
            foreach (FVec2 to in waypoints)
            {
                var walk = new GridTraversal(from, to, Fix.One);
                while (walk.MoveNext())
                {
                    Assert.That(grid.IsPassable(walk.X, walk.Y), Is.True, $"segment {from} → {to} : cellule ({walk.X}, {walk.Y}) bloquée");
                }
                from = to;
            }
        }

        [Test]
        public void Rules_DonneesDuTicket_Clusters32SeuilDeFlux8()
        {
            NavigationRules rules = Rules();
            Assert.That(rules.ClusterSize, Is.EqualTo(32));
            Assert.That(rules.FlowFieldGroupThreshold, Is.EqualTo(8));
            Assert.That(rules.WorkUnitsPerTick, Is.GreaterThan(0));
            Assert.That(rules.FlowFieldMargin, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void Rules_CleInconnue_Refusee()
        {
            string text = RepoFile("data", "base", "units", "navigation.json").Replace("\"certainty\"", "\"inconnue\": 1, \"certainty\"");
            Assert.Throws<JsonDataException>(() => Rules(text));
        }

        [Test]
        public void Grid_CoutInverseDuMultiplicateurDeVitesse()
        {
            TacticalMap map = Grass();
            map.Grounds[10 * 512 + 10] = GroundType.Road;
            map.Grounds[10 * 512 + 11] = GroundType.Mud;
            map.Grounds[10 * 512 + 12] = GroundType.DeepWater;
            NavGrid grid = Grid(map);
            int road = grid.Cost(10, 10), mud = grid.Cost(11, 10), grass = grid.Cost(0, 0);
            Assert.That(road, Is.GreaterThan(0));
            Assert.That(grass, Is.GreaterThan(road), "herbe 0,95 plus chère que route 1,0");
            Assert.That(mud * 6, Is.InRange(road * 10 - 6, road * 10 + 6), "boue 0,6 : coût route / 0,6");
            Assert.That(grid.IsPassable(12, 10), Is.False, "eau profonde infranchissable");
            Assert.That(grid.Cost(12, 10), Is.Zero);
            Assert.That(grid.MinCost, Is.EqualTo(road));
        }

        [Test]
        public void Grid_PenteForte_RalentitSansBloquer()
        {
            TacticalMap map = Grass();
            for (int x = 0; x < 512; x++)
            {
                map.Heights[20 * 512 + x] = 10000; // marche de 100 m : pente très forte autour de y = 20
            }
            var layers = new DerivedLayers(map, null, null);
            layers.RecomputeAll();
            NavGrid grid = Grid(map, layers);
            Assert.That(layers.SlopeAt(5, 19), Is.GreaterThan(100));
            Assert.That(grid.IsPassable(5, 19), Is.True, "la pente ralentit (T-S3-02), elle ne bloque pas");
            Assert.That(grid.Cost(5, 19), Is.GreaterThan(grid.Cost(5, 100)));
        }

        [Test]
        public void GridSearch_TerrainUniforme_CoutOctileExact()
        {
            NavGrid grid = Grid(Grass());
            var search = new GridSearch(grid);
            search.Begin(10, 10, 40, 22, 0, 0, 511, 511);
            while (search.Status == SearchStatus.Running)
            {
                search.Advance(int.MaxValue);
            }
            Assert.That(search.Status, Is.EqualTo(SearchStatus.Found));
            int c = grid.Cost(0, 0);
            Assert.That(search.PathCost, Is.EqualTo(c * (NavGrid.StraightStep * 18 + NavGrid.DiagonalStep * 12)));
            Assert.That(search.PathLength, Is.EqualTo(31), "30 pas : une cellule par pas, départ compris");
        }

        [Test]
        public void GridSearch_HeuristiqueOctile_MoinsDeCellulesQueDijkstra()
        {
            NavGrid grid = Grid(Grass());
            var search = new GridSearch(grid);
            search.Begin(10, 10, 200, 150, 0, 0, 511, 511);
            int used = search.Advance(int.MaxValue);
            Assert.That(search.Status, Is.EqualTo(SearchStatus.Found));
            Assert.That(used, Is.LessThan(2000), "terrain uniforme : l'heuristique guide droit vers le but");
        }

        [Test]
        public void GridSearch_JamaisDeCoinCoupe()
        {
            TacticalMap map = Grass();
            Wall(map, 11, 10, 11, 10); // (11,10) et (10,11) bloquées : la diagonale (10,10) → (11,11) est interdite
            Wall(map, 10, 11, 10, 11);
            NavGrid grid = Grid(map);
            var search = new GridSearch(grid);
            search.Begin(10, 10, 11, 11, 0, 0, 511, 511);
            search.Advance(int.MaxValue);
            Assert.That(search.Status, Is.EqualTo(SearchStatus.Found));
            var path = new int[search.PathLength];
            search.CopyPath(path);
            for (int k = 1; k < path.Length; k++)
            {
                int dx = path[k] % 512 - path[k - 1] % 512, dy = path[k] / 512 - path[k - 1] / 512;
                Assert.That(Math.Max(Math.Abs(dx), Math.Abs(dy)), Is.EqualTo(1));
                if (dx != 0 && dy != 0)
                {
                    Assert.That(grid.IsPassable(path[k - 1] % 512 + dx, path[k - 1] / 512) && grid.IsPassable(path[k - 1] % 512, path[k - 1] / 512 + dy),
                        Is.True, "coin coupé");
                }
            }
            Assert.That(path.Length, Is.GreaterThan(2), "le chemin contourne le coin");
        }

        [Test]
        public void GridSearch_ButEnferme_Introuvable()
        {
            TacticalMap map = Grass();
            Wall(map, 100, 100, 110, 100);
            Wall(map, 100, 110, 110, 110);
            Wall(map, 100, 100, 100, 110);
            Wall(map, 110, 100, 110, 110);
            NavGrid grid = Grid(map);
            var search = new GridSearch(grid);
            search.Begin(10, 10, 105, 105, 0, 0, 511, 511);
            search.Advance(int.MaxValue);
            Assert.That(search.Status, Is.EqualTo(SearchStatus.NotFound));
        }

        [Test]
        public void GridSearch_BorneeAUnRectangle_NenSortPas()
        {
            TacticalMap map = Grass();
            Wall(map, 20, 0, 20, 40); // mur qui ne se contourne que par y > 40
            NavGrid grid = Grid(map);
            var search = new GridSearch(grid);
            search.Begin(10, 10, 30, 10, 0, 0, 31, 31);
            search.Advance(int.MaxValue);
            Assert.That(search.Status, Is.EqualTo(SearchStatus.NotFound), "le détour sort du rectangle");
        }

        [Test]
        public void ClusterGraph_Carte512_SeizeClustersSurSeize()
        {
            NavGrid grid = Grid(Grass());
            var graph = new ClusterGraph(grid, 32);
            Assert.That(graph.ClustersX, Is.EqualTo(16));
            Assert.That(graph.ClustersY, Is.EqualTo(16));
            Assert.That(graph.NodeCount, Is.GreaterThanOrEqualTo(2 * 16 * 15 * 2), "au moins une entrée par frontière, deux nœuds chacune");
        }

        [Test]
        public void PathFinder_TerrainDegage_UnSeulPointDroitAuBut()
        {
            NavGrid grid = Grid(Grass());
            PathFinder finder = Finder(grid);
            FVec2 goal = new FVec2((Fix)300 + Fix.FromRatio(1, 4), (Fix)17 + Fix.FromRatio(3, 4));
            finder.Begin(Cell(12, 400), goal);
            RunToEnd(finder);
            Assert.That(finder.Status, Is.EqualTo(SearchStatus.Found));
            Assert.That(Waypoints(finder), Is.EqualTo(new[] { goal }), "lissé : ligne droite, but exact");
        }

        [Test]
        public void PathFinder_Mur_ContourneEtLisse()
        {
            TacticalMap map = Grass();
            Wall(map, 250, 50, 260, 450);
            NavGrid grid = Grid(map);
            PathFinder finder = Finder(grid);
            FVec2 start = Cell(100, 250), goal = Cell(400, 250);
            finder.Begin(start, goal);
            RunToEnd(finder);
            Assert.That(finder.Status, Is.EqualTo(SearchStatus.Found));
            List<FVec2> points = Waypoints(finder);
            Assert.That(points[points.Count - 1], Is.EqualTo(goal));
            Assert.That(points.Count, Is.InRange(2, 4), "lissage : quelques points autour d'un coin du mur");
            AssertWalkable(grid, start, points);
        }

        [Test]
        public void PathFinder_LongueDistance_GrapheDeClustersMoinsDeTravailQueAStarSeul()
        {
            TacticalMap map = Grass();
            for (int i = 0; i < 7; i++)
            {
                int x = 60 + i * 60;
                if (i % 2 == 0)
                {
                    Wall(map, x, 0, x + 2, 470);
                }
                else
                {
                    Wall(map, x, 40, x + 2, 511);
                }
            }
            NavGrid grid = Grid(map);
            PathFinder finder = Finder(grid);
            finder.Begin(Cell(5, 500), Cell(505, 5));
            RunToEnd(finder);
            Assert.That(finder.Status, Is.EqualTo(SearchStatus.Found));
            AssertWalkable(grid, Cell(5, 500), Waypoints(finder));
            var plain = new GridSearch(grid);
            plain.Begin(5, 500, 505, 5, 0, 0, 511, 511);
            int plainWork = plain.Advance(int.MaxValue);
            Assert.That(plain.Status, Is.EqualTo(SearchStatus.Found));
            TestContext.WriteLine($"serpentin : clusters {finder.WorkDone} unités, A* seul {plainWork}");
            Assert.That(finder.WorkDone, Is.LessThan(plainWork));
        }

        [Test]
        public void PathFinder_Tranches_MemeResultatQuelQueSoitLeBudget()
        {
            TacticalMap map = Grass();
            Wall(map, 250, 50, 260, 450);
            Wall(map, 100, 300, 400, 305);
            NavGrid grid = Grid(map);
            PathFinder whole = Finder(grid), sliced = Finder(grid);
            whole.Begin(Cell(100, 450), Cell(400, 100));
            whole.Advance(int.MaxValue);
            sliced.Begin(Cell(100, 450), Cell(400, 100));
            int ticks = 0;
            while (sliced.Status == SearchStatus.Running)
            {
                int used = sliced.Advance(7);
                Assert.That(used, Is.InRange(0, 7), "jamais plus que le budget");
                ticks++;
            }
            Assert.That(ticks, Is.GreaterThan(10));
            Assert.That(sliced.Status, Is.EqualTo(whole.Status));
            Assert.That(sliced.WorkDone, Is.EqualTo(whole.WorkDone));
            Assert.That(Waypoints(sliced), Is.EqualTo(Waypoints(whole)));
        }

        [Test]
        public void PathFinder_ButEnferme_Introuvable()
        {
            TacticalMap map = Grass();
            Wall(map, 300, 300, 340, 300);
            Wall(map, 300, 340, 340, 340);
            Wall(map, 300, 300, 300, 340);
            Wall(map, 340, 300, 340, 340);
            NavGrid grid = Grid(map);
            PathFinder finder = Finder(grid);
            finder.Begin(Cell(10, 10), Cell(320, 320));
            RunToEnd(finder);
            Assert.That(finder.Status, Is.EqualTo(SearchStatus.NotFound));
            Assert.That(finder.WaypointCount, Is.Zero);
        }

        internal static NavGrid GeneratedGrid(string profile, ulong seed)
        {
            DataRegistry<RegionProfile> profiles =
                RegionProfile.Load(new StrictJsonReader(), RepoFile("data", "base", "map", "region_profiles.json"), "p.json");
            DataRegistry<PropDefinition> props =
                PropDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "props", "props.json"), "props.json");
            DebugOverlayStyle style = DebugOverlayStyle.Load(new StrictJsonReader(),
                RepoFile("data", "base", "render", "debug_overlays.json"), "debug_overlays.json");
            GeneratedMap generated = MapGenerator.Generate(profiles[profiles.IndexOf(profile)], seed);
            var scene = new OverlayScene(generated, props, style);
            return new NavGrid(scene.Map, scene.Layers, generated.Woods, Movement());
        }

        // Composantes 8-connexes (sans coin coupé) par remplissage : la vérité de terrain des paires.
        internal static int[] Components(NavGrid grid, out int largest)
        {
            int w = grid.Width, h = grid.Height;
            var label = new int[w * h];
            var sizes = new List<int> { 0 };
            var stack = new Stack<int>();
            for (int c = 0; c < label.Length; c++)
            {
                if (label[c] != 0 || !grid.IsPassable(c % w, c / w))
                {
                    continue;
                }
                int id = sizes.Count, size = 0;
                label[c] = id;
                stack.Push(c);
                while (stack.Count > 0)
                {
                    int cell = stack.Pop();
                    size++;
                    int x = cell % w, y = cell / w;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= w || ny >= h || label[ny * w + nx] != 0
                                || !grid.IsPassable(nx, ny) || (dx != 0 && dy != 0 && (!grid.IsPassable(nx, y) || !grid.IsPassable(x, ny))))
                            {
                                continue;
                            }
                            label[ny * w + nx] = id;
                            stack.Push(ny * w + nx);
                        }
                    }
                }
                sizes.Add(size);
            }
            largest = 0;
            for (int i = 1; i < sizes.Count; i++)
            {
                if (sizes[i] > sizes[largest])
                {
                    largest = i;
                }
            }
            return label;
        }

        private static int PairCount()
        {
            string? env = Environment.GetEnvironmentVariable("NAV_PAIRS");
            return env != null && int.TryParse(env, out int n) && n > 0 ? n : 1000;
        }

        [TestCase("region_profile.plain", 1UL)]
        [TestCase("region_profile.hilly", 2UL)]
        [TestCase("region_profile.urban", 3UL)]
        [TestCase("region_profile.mountain", 1UL)]
        public void PathFinder_PairesAleatoires_CentPourCentDesCheminsTrouves(string profile, ulong seed)
        {
            NavGrid grid = GeneratedGrid(profile, seed);
            int[] label = Components(grid, out int largest);
            var cells = new List<int>();
            int passable = 0;
            for (int c = 0; c < label.Length; c++)
            {
                passable += label[c] != 0 ? 1 : 0;
                if (label[c] == largest)
                {
                    cells.Add(c);
                }
            }
            TestContext.WriteLine($"{profile} : plus grande zone {cells.Count * 100 / passable} % du franchissable");
            Assert.That(cells.Count * 100 / passable, Is.GreaterThanOrEqualTo(90), "carte d'un seul tenant (dette « carte montagne »)");
            PathFinder finder = new PathFinder(grid, new ClusterGraph(grid, Rules().ClusterSize));
            var random = new Pcg32(seed, 3);
            int pairs = PairCount(), found = 0;
            for (int p = 0; p < pairs; p++)
            {
                int a = cells[(int)random.NextUInt((uint)cells.Count)], b = cells[(int)random.NextUInt((uint)cells.Count)];
                FVec2 start = Cell(a % grid.Width, a / grid.Width);
                finder.Begin(start, Cell(b % grid.Width, b / grid.Width));
                finder.Advance(int.MaxValue);
                if (finder.Status == SearchStatus.Found)
                {
                    found++;
                    if (p < 50)
                    {
                        AssertWalkable(grid, start, Waypoints(finder));
                    }
                }
            }
            Assert.That(found, Is.EqualTo(pairs), "100 % des chemins trouvés");
        }

        [Test]
        public void PathFinder_DeuxZonesSeparees_Introuvable()
        {
            TacticalMap map = Grass();
            Wall(map, 255, 0, 256, 511); // rivière sur toute la hauteur
            NavGrid grid = Grid(map);
            PathFinder finder = Finder(grid);
            finder.Begin(Cell(100, 100), Cell(400, 400));
            RunToEnd(finder);
            Assert.That(finder.Status, Is.EqualTo(SearchStatus.NotFound));
        }
    }
}
