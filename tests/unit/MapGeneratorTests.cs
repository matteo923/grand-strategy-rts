// T-S2-03 : tests d'acceptation du générateur de carte, écrits depuis la spécification du ticket et du sprint S2 :
// MapGenerator.Generate(RegionProfile, graine) ; même graine, même hash ; graines × 4 profils (plaine, vallonné,
// urbain, montagne) sans carte invalide (points d'intérêt reliés par route, aucun point d'apparition dans l'eau,
// bois à ±5 % de la densité demandée) ; 512×512 en moins de 1,5 s. Le critère complet (50 graines) tourne à la
// clôture du sprint avec MAP_SEEDS=50 ; tools/check en lance 3 pour tenir son budget de durée.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Core.Data;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;

namespace Tests.Unit
{
    [TestFixture]
    public class MapGeneratorTests
    {
        private static readonly string[] ProfileIds =
            { "region_profile.plain", "region_profile.hilly", "region_profile.urban", "region_profile.mountain" };

        private static string? _text;

        private static string RepoText()
        {
            if (_text == null)
            {
                var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
                {
                    dir = dir.Parent;
                }
                Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
                _text = File.ReadAllText(Path.Combine(dir!.FullName, "data", "base", "map", "region_profiles.json"));
            }
            return _text;
        }

        private static DataRegistry<RegionProfile> Load(string text) =>
            RegionProfile.Load(new StrictJsonReader(), text, "region_profiles.json");

        private static RegionProfile Profile(string id, string? find = null, string? replace = null)
        {
            string text = find == null ? RepoText() : RepoText().Replace(find, replace);
            DataRegistry<RegionProfile> profiles = Load(text);
            return profiles[profiles.IndexOf(id)];
        }

        private static int SeedCount()
        {
            string? value = Environment.GetEnvironmentVariable("MAP_SEEDS");
            return value != null && int.TryParse(value, out int n) && n > 0 ? n : 3;
        }

        private static IEnumerable<string> Profiles() => ProfileIds;

        private static bool IsWater(GroundType g) => g == GroundType.ShallowWater || g == GroundType.DeepWater;

        [Test]
        public void Load_Depot_QuatreProfilsLus()
        {
            DataRegistry<RegionProfile> profiles = Load(RepoText());
            Assert.That(profiles.Count, Is.EqualTo(4));
            RegionProfile mountain = profiles[profiles.IndexOf("region_profile.mountain")];
            Assert.That(mountain.NameKey, Is.EqualTo("region_profile.mountain.name"));
            Assert.That(mountain.SizeM, Is.EqualTo(512));
            Assert.That(mountain.Season, Is.EqualTo("winter"));
            Assert.That(mountain.Climate, Is.EqualTo("alpine"));
        }

        [Test]
        public void Load_PourcentageDeBoisHorsBornes_ErreurAvecPosition()
        {
            string text = RepoText().Replace("\"percent\": 15", "\"percent\": 150");
            JsonDataException? e = Assert.Throws<JsonDataException>(() => Load(text));
            Assert.That(e!.Message, Does.Contain("percent"));
        }

        [TestCaseSource(nameof(Profiles))]
        public void Generate_MemeGraine_MemeHash(string id)
        {
            RegionProfile profile = Profile(id);
            GeneratedMap a = MapGenerator.Generate(profile, 42);
            GeneratedMap b = MapGenerator.Generate(profile, 42);
            Assert.That(a.ComputeHash(), Is.EqualTo(b.ComputeHash()));
            Assert.That(a.Map.Width, Is.EqualTo(512));
            Assert.That(a.Seed, Is.EqualTo(42UL));
            Assert.That(a.ProfileId, Is.EqualTo(id));
        }

        [Test]
        public void Generate_AutreGraine_AutreHash()
        {
            RegionProfile profile = Profile("region_profile.hilly");
            Assert.That(MapGenerator.Generate(profile, 1).ComputeHash(), Is.Not.EqualTo(MapGenerator.Generate(profile, 2).ComputeHash()));
        }

        [TestCaseSource(nameof(Profiles))]
        public void Generate_GrainesSuccessives_AucuneCarteInvalide(string id)
        {
            RegionProfile profile = Profile(id);
            int seeds = SeedCount();
            for (int seed = 1; seed <= seeds; seed++)
            {
                GeneratedMap generated = MapGenerator.Generate(profile, (ulong)seed);
                string? problem = Invalid(profile, generated);
                Assert.That(problem, Is.Null, $"{id}, graine {seed}");
            }
        }

        [Test]
        public void Generate_Relief_HauteursDansLAmplitudeEtVariees()
        {
            RegionProfile profile = Profile("region_profile.hilly");
            TacticalMap map = MapGenerator.Generate(profile, 7).Map;
            int min = int.MaxValue, max = int.MinValue;
            foreach (int h in map.Heights)
            {
                min = Math.Min(min, h);
                max = Math.Max(max, h);
            }
            Assert.That(min, Is.GreaterThanOrEqualTo(profile.ReliefBaseCm - profile.ReliefAmplitudeCm));
            Assert.That(max, Is.LessThanOrEqualTo(profile.ReliefBaseCm + profile.ReliefAmplitudeCm));
            Assert.That(max - min, Is.GreaterThan(profile.ReliefAmplitudeCm / 4), "relief trop plat");
        }

        [Test]
        public void Generate_SansRiviere_AucuneEau_AvecSeuilBas_EauPresente()
        {
            const string find = "\"threshold_cells\": 6000";
            int dry = CountWater(Profile("region_profile.plain", find, "\"threshold_cells\": 0"));
            int wet = CountWater(Profile("region_profile.plain", find, "\"threshold_cells\": 300"));
            Assert.That(dry, Is.Zero);
            Assert.That(wet, Is.GreaterThan(0));
        }

        private static int CountWater(RegionProfile profile)
        {
            int n = 0;
            foreach (GroundType g in MapGenerator.Generate(profile, 5).Map.Grounds)
            {
                n += IsWater(g) ? 1 : 0;
            }
            return n;
        }

        [Test]
        public void Generate_Hiver_NeigeAuDessusDeLaLigne()
        {
            RegionProfile profile = Profile("region_profile.mountain");
            TacticalMap map = MapGenerator.Generate(profile, 3).Map;
            for (int i = 0; i < map.CellCount; i++)
            {
                if (map.Heights[i] >= profile.SnowLineCm && map.Grounds[i] == GroundType.Grass)
                {
                    Assert.Fail($"herbe au-dessus de la ligne de neige, cellule {i}");
                }
            }
        }

        [Test]
        public void Generate_Arbres_DansLesBoisEtEspacesDuMinimum()
        {
            RegionProfile profile = Profile("region_profile.hilly");
            GeneratedMap g = MapGenerator.Generate(profile, 9);
            ReadOnlySpan<int> trees = g.Trees;
            Assert.That(trees.Length, Is.GreaterThan(0));
            int w = g.Map.Width, r2 = profile.TreeSpacingM * profile.TreeSpacingM;
            var grid = new HashSet<int>();
            foreach (int t in trees)
            {
                Assert.That(g.Woods[t], Is.EqualTo(1), "arbre hors des bois");
                grid.Add(t);
            }
            foreach (int t in trees)
            {
                int tx = t % w, ty = t / w, r = profile.TreeSpacingM;
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = tx + dx, y = ty + dy;
                        bool close = (dx != 0 || dy != 0) && dx * dx + dy * dy < r2;
                        if (close && x >= 0 && y >= 0 && x < w && y < w && grid.Contains(y * w + x))
                        {
                            Assert.Fail($"deux arbres à moins de {r} m : {t} et {y * w + x}");
                        }
                    }
                }
            }
        }

        [Test]
        public void Generate_Village_MaisonsHorsEauEtRoutes()
        {
            RegionProfile profile = Profile("region_profile.urban");
            GeneratedMap g = MapGenerator.Generate(profile, 11);
            ReadOnlySpan<int> houses = g.Houses;
            Assert.That(houses.Length, Is.GreaterThanOrEqualTo(4 * profile.TownCount), "pas une maison par village");
            Assert.That(houses.Length % 4, Is.Zero);
            for (int h = 0; h < houses.Length; h += 4)
            {
                for (int y = houses[h + 1]; y < houses[h + 1] + houses[h + 3]; y++)
                {
                    for (int x = houses[h]; x < houses[h] + houses[h + 2]; x++)
                    {
                        GroundType ground = g.Map.GetGround(x, y);
                        Assert.That(IsWater(ground) || ground == GroundType.Road, Is.False, $"maison sur {ground} en ({x}, {y})");
                    }
                }
            }
            Assert.That(g.PointsOfInterest.Length, Is.EqualTo(profile.TownCount + profile.RoadEntries));
            Assert.That(g.Fortifications.Length, Is.EqualTo(profile.FortificationCount));
        }

        [Test]
        public void Generate_512_SousUneSecondeEtDemie()
        {
            foreach (string id in ProfileIds)
            {
                RegionProfile profile = Profile(id);
                MapGenerator.Generate(profile, 100); // préchauffage du JIT
                var watch = Stopwatch.StartNew();
                MapGenerator.Generate(profile, 101);
                Assert.That(watch.ElapsedMilliseconds, Is.LessThan(1500), id);
            }
        }

        /// <summary>Critères de validité du sprint S2 ; null si la carte est valide, sinon la raison.</summary>
        private static string? Invalid(RegionProfile profile, GeneratedMap g)
        {
            TacticalMap map = g.Map;
            foreach (int s in g.Spawns)
            {
                if (IsWater(map.Grounds[s]))
                {
                    return $"point d'apparition {s} dans l'eau";
                }
            }
            if (g.Spawns.Length != 2)
            {
                return $"{g.Spawns.Length} points d'apparition au lieu de 2";
            }
            int woods = 0;
            foreach (byte b in g.Woods)
            {
                woods += b;
            }
            long target = (long)profile.WoodsPercent * map.CellCount;
            if (Math.Abs(woods * 100L - target) * 100 > target * 5)
            {
                return $"bois : {woods * 100.0 / map.CellCount:F2} % pour {profile.WoodsPercent} % demandés";
            }
            ReadOnlySpan<int> pois = g.PointsOfInterest;
            if (pois.Length == 0)
            {
                return null;
            }
            var seen = new bool[map.CellCount];
            var queue = new Queue<int>();
            if (map.Grounds[pois[0]] != GroundType.Road)
            {
                return $"point d'intérêt {pois[0]} hors route";
            }
            seen[pois[0]] = true;
            queue.Enqueue(pois[0]);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), cx = c % map.Width, cy = c / map.Width;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (map.InBounds(x, y) && !seen[y * map.Width + x] && map.Grounds[y * map.Width + x] == GroundType.Road)
                        {
                            seen[y * map.Width + x] = true;
                            queue.Enqueue(y * map.Width + x);
                        }
                    }
                }
            }
            foreach (int p in pois)
            {
                if (!seen[p])
                {
                    return $"point d'intérêt {p} non relié par route à {pois[0]}";
                }
            }
            return null;
        }
    }
}
