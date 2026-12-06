// T-S2-07 : tests d'acceptation des calques de debug, écrits depuis la spécification du ticket : huit calques (grille,
// hauteur, pente, coût de navigation, couverture, obstacles, vue depuis un point, zones sales), rendus en RVB sans Unity,
// réglages dans data/base/render/debug_overlays.json. La rangée y de la carte est la rangée y de l'image (y = 0 d'abord).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Debug;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;

namespace Tests.Unit
{
    [TestFixture]
    public class DebugOverlayTests
    {
        private static readonly DataRegistry<PropDefinition> PropTypes =
            PropDefinition.Load(new StrictJsonReader(), PropDataTests.Props, "props.json");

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

        private static DebugOverlayStyle Style() =>
            DebugOverlayStyle.Load(new StrictJsonReader(), RepoFile("data", "base", "render", "debug_overlays.json"), "debug_overlays.json");

        private static int Pixel(byte[] rgb, TacticalMap map, int x, int y)
        {
            int i = 3 * map.Index(x, y);
            return (rgb[i] << 16) | (rgb[i + 1] << 8) | rgb[i + 2];
        }

        private static byte[] Render(OverlayKind kind, TacticalMap map, DerivedLayers layers, int ox = 0, int oy = 0)
        {
            var rgb = new byte[3 * map.CellCount];
            OverlayRasterizer.Render(kind, map, layers, Style(), ox, oy, rgb);
            return rgb;
        }

        private static bool[] View(TacticalMap map, int ox, int oy, int eyeCm, int radius)
        {
            var visible = new bool[map.CellCount];
            Viewshed.Compute(map, new DerivedLayers(map, null, null).Blockers, ox, oy, eyeCm, radius, visible);
            return visible;
        }

        [Test]
        public void Noms_HuitCalques_AllerRetour()
        {
            string[] expected = { "grid", "height", "slope", "navigation", "cover", "blockers", "view", "dirty" };
            Assert.That(Enum.GetValues(typeof(OverlayKind)).Length, Is.EqualTo(8));
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(OverlayRasterizer.Name((OverlayKind)i), Is.EqualTo(expected[i]));
                Assert.That(OverlayRasterizer.TryParse(expected[i], out OverlayKind k), Is.True);
                Assert.That(k, Is.EqualTo((OverlayKind)i));
            }
            Assert.That(OverlayRasterizer.TryParse("Grid", out _), Is.False);
            Assert.That(OverlayRasterizer.TryParse("fog", out _), Is.False);
        }

        [Test]
        public void Style_SolManquant_ErreurAvecPosition()
        {
            string text = RepoFile("data", "base", "render", "debug_overlays.json")
                .Replace("{\"ground\": \"mud\", \"passable\": true, \"cost_percent\": 250},", "");
            JsonDataException? e = Assert.Throws<JsonDataException>(() => DebugOverlayStyle.Load(new StrictJsonReader(), text, "x.json"));
            Assert.That(e!.Message, Does.Contain("x.json:"));
        }

        [Test]
        public void Navigation_EauProfondePenteForteObstacle_Infranchissable()
        {
            DebugOverlayStyle s = Style();
            Assert.That(s.NavigationCostPercent(GroundType.DeepWater, 0, BlockerFlags.None), Is.EqualTo(-1));
            Assert.That(s.NavigationCostPercent(GroundType.Grass, s.MaxSlopePercent + 1, BlockerFlags.None), Is.EqualTo(-1));
            Assert.That(s.NavigationCostPercent(GroundType.Grass, 0, BlockerFlags.Movement), Is.EqualTo(-1));
            Assert.That(s.NavigationCostPercent(GroundType.Grass, 0, BlockerFlags.Vision), Is.GreaterThan(0));
            Assert.That(s.NavigationCostPercent(GroundType.Road, 0, BlockerFlags.None),
                Is.LessThan(s.NavigationCostPercent(GroundType.Mud, 0, BlockerFlags.None)));
            Assert.That(s.NavigationCostPercent(GroundType.Grass, 20, BlockerFlags.None),
                Is.GreaterThan(s.NavigationCostPercent(GroundType.Grass, 0, BlockerFlags.None)));
        }

        [Test]
        public void Vue_CartePlate_ToutLeDisqueVisibleRienAuDela()
        {
            var map = new TacticalMap(512, 512);
            bool[] v = View(map, 100, 100, 170, 50);
            Assert.That(v[map.Index(100, 100)], Is.True, "observateur");
            Assert.That(v[map.Index(150, 100)], Is.True, "bord du disque");
            Assert.That(v[map.Index(135, 135)], Is.True, "diagonale dans le disque (49,5 m)");
            Assert.That(v[map.Index(140, 140)], Is.False, "diagonale hors du disque (56,6 m)");
            Assert.That(v[map.Index(151, 100)], Is.False, "au-delà de la portée");
            int count = 0;
            for (int y = 50; y <= 150; y++)
            {
                for (int x = 50; x <= 150; x++)
                {
                    int dx = x - 100, dy = y - 100;
                    if (dx * dx + dy * dy <= 2500)
                    {
                        count += v[map.Index(x, y)] ? 0 : 1;
                    }
                }
            }
            Assert.That(count, Is.EqualTo(0), "cellules du disque non vues");
        }

        [Test]
        public void Vue_Crete_CacheLeVersantArriere()
        {
            var map = new TacticalMap(512, 512);
            for (int y = 0; y < 512; y++)
            {
                map.SetHeight(120, y, 1000); // mur de terre de 10 m, une cellule d'épaisseur
            }
            bool[] v = View(map, 100, 100, 170, 100);
            Assert.That(v[map.Index(120, 100)], Is.True, "la crête elle-même est vue");
            Assert.That(v[map.Index(121, 100)], Is.False, "juste derrière");
            Assert.That(v[map.Index(180, 100)], Is.False, "loin derrière");
            Assert.That(v[map.Index(80, 100)], Is.True, "de l'autre côté de l'observateur");
            map.SetHeight(180, 100, 100_000); // sommet de 1 km derrière la crête : vu au-dessus d'elle
            v = View(map, 100, 100, 170, 100);
            Assert.That(v[map.Index(180, 100)], Is.True);
        }

        [Test]
        public void Vue_ObstacleALaVue_VuMaisCacheLaSuite()
        {
            var map = new TacticalMap(512, 512);
            for (int y = 0; y < 512; y++)
            {
                map.SetBlockers(110, y, BlockerFlags.Vision);
            }
            bool[] v = View(map, 100, 100, 170, 50);
            Assert.That(v[map.Index(110, 100)], Is.True);
            Assert.That(v[map.Index(111, 100)], Is.False);
            map.SetBlockers(110, 100, BlockerFlags.Movement); // ne gêne que le passage
            for (int y = 0; y < 512; y++)
            {
                map.SetBlockers(110, y, BlockerFlags.Movement);
            }
            v = View(map, 100, 100, 170, 50);
            Assert.That(v[map.Index(111, 100)], Is.True);
        }

        [Test]
        public void Vue_ObservateurHorsCarte_Erreur()
        {
            var map = new TacticalMap(512, 512);
            Assert.Throws<ArgumentOutOfRangeException>(() => View(map, 512, 0, 170, 10));
            Assert.Throws<ArgumentException>(() =>
                Viewshed.Compute(map, new DerivedLayers(map, null, null).Blockers, 0, 0, 170, 10, new bool[10]));
        }

        [Test]
        public void Hauteur_PointsExtremes_CouleursExtremes()
        {
            var map = new TacticalMap(512, 512);
            map.SetHeight(3, 4, -500);
            map.SetHeight(7, 8, 9000);
            byte[] rgb = Render(OverlayKind.Height, map, new DerivedLayers(map, null, null));
            DebugOverlayStyle s = Style();
            Assert.That(Pixel(rgb, map, 3, 4), Is.EqualTo(s.HeightLowColor));
            Assert.That(Pixel(rgb, map, 7, 8), Is.EqualTo(s.HeightHighColor));
            Assert.That(Pixel(rgb, map, 0, 0), Is.Not.EqualTo(s.HeightLowColor).And.Not.EqualTo(s.HeightHighColor));
        }

        [Test]
        public void Grille_LignesFortesEtFines_AuxBonsPas()
        {
            var map = new TacticalMap(512, 512);
            byte[] rgb = Render(OverlayKind.Grid, map, new DerivedLayers(map, null, null));
            DebugOverlayStyle s = Style();
            Assert.That(Pixel(rgb, map, 0, 37), Is.EqualTo(s.GridMajorColor));
            Assert.That(Pixel(rgb, map, 37, s.GridMajorSpacingM), Is.EqualTo(s.GridMajorColor));
            Assert.That(Pixel(rgb, map, s.GridSpacingM, 37), Is.EqualTo(s.GridColor));
            int inside = Pixel(rgb, map, 5, 5);
            Assert.That(inside, Is.Not.EqualTo(s.GridColor).And.Not.EqualTo(s.GridMajorColor));
        }

        [Test]
        public void Navigation_EauProfonde_CouleurBloquee()
        {
            var map = new TacticalMap(512, 512);
            map.SetGround(10, 10, GroundType.DeepWater);
            map.SetGround(20, 10, GroundType.Road);
            map.SetGround(30, 10, GroundType.Mud);
            byte[] rgb = Render(OverlayKind.Navigation, map, new DerivedLayers(map, null, null));
            Assert.That(Pixel(rgb, map, 10, 10), Is.EqualTo(Style().NavigationBlockedColor));
            Assert.That(Pixel(rgb, map, 20, 10), Is.Not.EqualTo(Pixel(rgb, map, 30, 10)));
        }

        [Test]
        public void CouvertureEtObstacles_DecorPose_CelluleMarquee()
        {
            var map = new TacticalMap(512, 512);
            var props = new PropLayer(PropTypes, 4);
            props.Add(PropTypes.IndexOf("prop.wall"), new FVec2((Fix)40, (Fix)50), Fix.Zero);
            var layers = new DerivedLayers(map, props, null);
            byte[] cover = Render(OverlayKind.Cover, map, layers);
            byte[] blockers = Render(OverlayKind.Blockers, map, layers);
            Assert.That(Pixel(cover, map, 40, 50), Is.Not.EqualTo(Pixel(cover, map, 41, 50)));
            Assert.That(Pixel(blockers, map, 40, 50), Is.Not.EqualTo(Pixel(blockers, map, 41, 50)));
            Assert.That(Pixel(cover, map, 41, 50), Is.EqualTo(Pixel(blockers, map, 41, 50)), "fond identique hors obstacle");
        }

        [Test]
        public void Vue_Rendu_ObservateurEtCellulesCachees()
        {
            var map = new TacticalMap(512, 512);
            byte[] rgb = Render(OverlayKind.View, map, new DerivedLayers(map, null, null), 200, 200);
            DebugOverlayStyle s = Style();
            Assert.That(Pixel(rgb, map, 200, 200), Is.EqualTo(s.ViewObserverColor));
            Assert.That(Pixel(rgb, map, 210, 200), Is.Not.EqualTo(Pixel(rgb, map, 200 + s.ViewRadiusM + 5, 200)));
        }

        [Test]
        public void ZonesSales_CelluleMarquee_SaZoneTeinteeLesAutresNon()
        {
            var map = new TacticalMap(512, 512);
            var layers = new DerivedLayers(map, null, null);
            byte[] clean = Render(OverlayKind.Dirty, map, layers);
            layers.MarkCellDirty(70, 70); // zone (2, 2) seule
            byte[] dirty = Render(OverlayKind.Dirty, map, layers);
            Assert.That(Pixel(dirty, map, 80, 80), Is.Not.EqualTo(Pixel(clean, map, 80, 80)));
            Assert.That(Pixel(dirty, map, 200, 200), Is.EqualTo(Pixel(clean, map, 200, 200)));
            Assert.That(Pixel(clean, map, 32, 40), Is.EqualTo(Style().DirtyBorderColor), "bord de zone");
        }

        [Test]
        public void Rendu_TamponDeMauvaiseTaille_Erreur()
        {
            var map = new TacticalMap(512, 512);
            Assert.Throws<ArgumentException>(() =>
                OverlayRasterizer.Render(OverlayKind.Height, map, new DerivedLayers(map, null, null), Style(), 0, 0, new byte[10]));
        }

        [Test]
        public void Scene_CarteGeneree_DeterministeArbresPosesCarteSourceIntacte()
        {
            DataRegistry<RegionProfile> profiles =
                RegionProfile.Load(new StrictJsonReader(), RepoFile("data", "base", "map", "region_profiles.json"), "p.json");
            DataRegistry<PropDefinition> props =
                PropDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "props", "props.json"), "props.json");
            GeneratedMap generated = MapGenerator.Generate(profiles[profiles.IndexOf("region_profile.hilly")], 7);
            ulong before = generated.ComputeHash();
            var a = new OverlayScene(generated, props, Style());
            var b = new OverlayScene(generated, props, Style());
            Assert.That(generated.ComputeHash(), Is.EqualTo(before), "la carte générée n'est pas modifiée");
            Assert.That(a.Props.Count, Is.EqualTo(generated.Trees.Length));
            int covered = 0;
            foreach (CoverLevel c in a.Layers.Cover)
            {
                covered += c == CoverLevel.None ? 0 : 1;
            }
            Assert.That(covered, Is.GreaterThan(0), "les arbres couvrent");
            int side = a.Map.Width;
            foreach (OverlayKind kind in Enum.GetValues(typeof(OverlayKind)))
            {
                var ra = new byte[3 * a.Map.CellCount];
                var rb = new byte[3 * b.Map.CellCount];
                OverlayRasterizer.Render(kind, a.Map, a.Layers, Style(), side / 2, side / 2, ra);
                OverlayRasterizer.Render(kind, b.Map, b.Layers, Style(), side / 2, side / 2, rb);
                Assert.That(ra, Is.EqualTo(rb), kind.ToString());
            }
        }
    }
}
