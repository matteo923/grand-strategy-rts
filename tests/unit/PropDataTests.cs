// T-S2-02 : tests d'acceptation des définitions de décors et de bâtiments, écrits depuis la spécification du ticket :
// un décor a des points de vie, un niveau de couverture (0 aucune, 1 légère, 2 lourde), une hauteur et deux drapeaux
// (bloque la vue, bloque le passage) ; un bâtiment est un ensemble de segments (murs, toit, étage) avec points de vie
// et emplacements de fenêtres pour la garnison ; données dans data/base/props/.
// Les valeurs des documents ci-dessous sont des jouets de test, pas des données de jeu.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Core.Data;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Props;

namespace Tests.Unit
{
    [TestFixture]
    public class PropDataTests
    {
        internal const string Props = "{\"entries\": [\n"
            + "  {\"id\": \"prop.wall\", \"name\": \"prop.wall.name\", \"hit_points\": 400, \"cover\": 2, \"height_cm\": 120,\n"
            + "   \"blocks_vision\": false, \"blocks_movement\": true, \"certainty\": \"incertain\", \"sources\": []},\n"
            + "  {\"id\": \"prop.bush\", \"name\": \"prop.bush.name\", \"hit_points\": 20, \"cover\": 1, \"height_cm\": 150,\n"
            + "   \"blocks_vision\": true, \"blocks_movement\": false, \"certainty\": \"incertain\", \"sources\": []},\n"
            + "  {\"id\": \"prop.post\", \"name\": \"prop.post.name\", \"hit_points\": 5, \"cover\": 0, \"height_cm\": 90,\n"
            + "   \"blocks_vision\": false, \"blocks_movement\": false, \"certainty\": \"incertain\", \"sources\": []}\n"
            + "]}\n";

        internal const string Buildings = "{\"entries\": [\n"
            + "  {\"id\": \"building.house\", \"name\": \"building.house.name\", \"width_cm\": 800, \"depth_cm\": 600,\n"
            + "   \"certainty\": \"incertain\", \"sources\": [], \"segments\": [\n"
            + "    {\"kind\": \"wall\", \"level\": 0, \"hit_points\": 900, \"windows\": [{\"x_cm\": 200, \"y_cm\": 0}, {\"x_cm\": 600, \"y_cm\": 0}]},\n"
            + "    {\"kind\": \"wall\", \"level\": 1, \"hit_points\": 700, \"windows\": [{\"x_cm\": 400, \"y_cm\": 600}]},\n"
            + "    {\"kind\": \"floor\", \"level\": 1, \"hit_points\": 300, \"windows\": []},\n"
            + "    {\"kind\": \"roof\", \"level\": 2, \"hit_points\": 200, \"windows\": []}\n"
            + "  ]}\n"
            + "]}\n";

        private static DataRegistry<PropDefinition> LoadProps(string text) =>
            PropDefinition.Load(new StrictJsonReader(), text, "props.json");

        private static DataRegistry<BuildingDefinition> LoadBuildings(string text) =>
            BuildingDefinition.Load(new StrictJsonReader(), text, "buildings.json");

        [Test]
        public void Load_DecorsValides_ChampsLusEtTriesParIdentifiant()
        {
            DataRegistry<PropDefinition> props = LoadProps(Props);
            Assert.That(props.Count, Is.EqualTo(3));
            PropDefinition wall = props[props.IndexOf("prop.wall")];
            Assert.That(wall.Id, Is.EqualTo("prop.wall"));
            Assert.That(wall.NameKey, Is.EqualTo("prop.wall.name"));
            Assert.That(wall.HitPoints, Is.EqualTo(400));
            Assert.That(wall.Cover, Is.EqualTo(CoverLevel.Heavy));
            Assert.That(wall.HeightCm, Is.EqualTo(120));
            Assert.That(wall.Blockers, Is.EqualTo(BlockerFlags.Movement));
            Assert.That(props.IdAt(0), Is.EqualTo("prop.bush"));
        }

        [Test]
        public void Load_TroisNiveauxDeCouverture_ValeursZeroUnDeux()
        {
            DataRegistry<PropDefinition> props = LoadProps(Props);
            Assert.That(props[props.IndexOf("prop.post")].Cover, Is.EqualTo(CoverLevel.None));
            Assert.That(props[props.IndexOf("prop.bush")].Cover, Is.EqualTo(CoverLevel.Light));
            Assert.That(props[props.IndexOf("prop.wall")].Cover, Is.EqualTo(CoverLevel.Heavy));
            Assert.That((byte)CoverLevel.None, Is.EqualTo(0));
            Assert.That((byte)CoverLevel.Light, Is.EqualTo(1));
            Assert.That((byte)CoverLevel.Heavy, Is.EqualTo(2));
        }

        [Test]
        public void Load_DeuxDrapeaux_DevenusMasqueDObstacles()
        {
            DataRegistry<PropDefinition> props = LoadProps(Props);
            Assert.That(props[props.IndexOf("prop.bush")].Blockers, Is.EqualTo(BlockerFlags.Vision));
            Assert.That(props[props.IndexOf("prop.post")].Blockers, Is.EqualTo(BlockerFlags.None));
            string both = Props.Replace("\"blocks_vision\": false, \"blocks_movement\": true", "\"blocks_vision\": true, \"blocks_movement\": true");
            DataRegistry<PropDefinition> again = LoadProps(both);
            Assert.That(again[again.IndexOf("prop.wall")].Blockers, Is.EqualTo(BlockerFlags.Movement | BlockerFlags.Vision));
        }

        [TestCase("\"cover\": 2", "\"cover\": 3", 2)]
        [TestCase("\"cover\": 2", "\"cover\": -1", 2)]
        [TestCase("\"hit_points\": 400", "\"hit_points\": 0", 2)]
        [TestCase("\"height_cm\": 120", "\"height_cm\": -1", 2)]
        [TestCase("\"blocks_movement\": true", "\"blocks_movement\": 1", 3)]
        [TestCase("\"hit_points\": 400, ", "", 2)]
        public void Load_DecorInvalide_RefuseAvecLaLigne(string from, string to, int line)
        {
            var e = Assert.Throws<JsonDataException>(() => LoadProps(Props.Replace(from, to)));
            Assert.That(e!.Message, Does.StartWith($"props.json:{line}:"));
        }

        [Test]
        public void Load_BatimentValide_SegmentsMursToitEtageAvecPointsDeVie()
        {
            DataRegistry<BuildingDefinition> buildings = LoadBuildings(Buildings);
            BuildingDefinition house = buildings[buildings.IndexOf("building.house")];
            Assert.That(house.NameKey, Is.EqualTo("building.house.name"));
            Assert.That(house.WidthCm, Is.EqualTo(800));
            Assert.That(house.DepthCm, Is.EqualTo(600));
            Assert.That(house.Segments.Select(s => s.Kind),
                Is.EqualTo(new[] { SegmentKind.Wall, SegmentKind.Wall, SegmentKind.Floor, SegmentKind.Roof }));
            Assert.That(house.Segments.Select(s => s.HitPoints), Is.EqualTo(new[] { 900, 700, 300, 200 }));
            Assert.That(house.Segments.Select(s => s.Level), Is.EqualTo(new[] { 0, 1, 1, 2 }));
        }

        [Test]
        public void Load_BatimentValide_FenetresDeGarnisonParSegment()
        {
            BuildingDefinition house = LoadBuildings(Buildings)[0];
            Assert.That(house.Segments[0].Windows, Has.Count.EqualTo(2));
            Assert.That(house.Segments[0].Windows[1], Is.EqualTo(new WindowSlot(600, 0)));
            Assert.That(house.Segments[1].Windows[0].XCm, Is.EqualTo(400));
            Assert.That(house.Segments[1].Windows[0].YCm, Is.EqualTo(600));
            Assert.That(house.WindowCount, Is.EqualTo(3));
        }

        [TestCase("\"kind\": \"roof\"", "\"kind\": \"cellar\"")]
        [TestCase("\"hit_points\": 200", "\"hit_points\": 0")]
        [TestCase("\"level\": 2", "\"level\": -1")]
        [TestCase("\"x_cm\": 600", "\"x_cm\": 801")]
        [TestCase("\"y_cm\": 600", "\"y_cm\": -1")]
        [TestCase("{\"kind\": \"floor\", \"level\": 1, \"hit_points\": 300, \"windows\": []}",
            "{\"kind\": \"floor\", \"level\": 1, \"hit_points\": 300, \"windows\": [{\"x_cm\": 1, \"y_cm\": 1}]}")]
        [TestCase("\"segments\": [", "\"segments\": [], \"unused\": [")]
        public void Load_BatimentInvalide_Refuse(string from, string to)
        {
            Assert.That(Buildings.Contains(from), Is.True, from);
            Assert.Throws<JsonDataException>(() => LoadBuildings(Buildings.Replace(from, to)));
        }

        /// <summary>Dossier <c>data/</c> du dépôt, trouvé en remontant depuis le dossier des tests.</summary>
        internal static string DataRoot()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return Path.Combine(dir!.FullName, "data");
        }

        [Test]
        public void DonneesDuDepot_DecorsEtBatimentsDansDataBaseProps_ChargesSansErreur()
        {
            string root = DataRoot();
            string props = File.ReadAllText(Path.Combine(root, "base", "props", "props.json"));
            string buildings = File.ReadAllText(Path.Combine(root, "base", "props", "buildings.json"));
            DataRegistry<PropDefinition> p = PropDefinition.Load(new StrictJsonReader(), props, "props.json");
            DataRegistry<BuildingDefinition> b = BuildingDefinition.Load(new StrictJsonReader(), buildings, "buildings.json");
            Assert.That(p.Count, Is.GreaterThan(0));
            Assert.That(b.Count, Is.GreaterThan(0));
            var covers = new HashSet<CoverLevel>();
            for (int i = 0; i < p.Count; i++)
            {
                covers.Add(p[i].Cover);
            }
            Assert.That(covers, Is.EquivalentTo(new[] { CoverLevel.None, CoverLevel.Light, CoverLevel.Heavy }));
            for (int i = 0; i < b.Count; i++)
            {
                Assert.That(b[i].Segments.Select(s => s.Kind), Does.Contain(SegmentKind.Wall).And.Contain(SegmentKind.Roof), b.IdAt(i));
                Assert.That(b[i].WindowCount, Is.GreaterThan(0), b.IdAt(i));
            }
        }

        [Test]
        public void DonneesDuDepot_ValidateurDeDonnees_AucuneErreur()
        {
            string root = DataRoot();
            string[] files = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal).ToArray();
            Assert.That(files, Does.Contain("base/props/props.json").And.Contain("base/props/buildings.json"));
            Assert.That(files, Does.Contain("schemas/props.schema.json").And.Contain("schemas/buildings.schema.json"));
            string[] texts = files.Select(f => File.ReadAllText(Path.Combine(root, f))).ToArray();
            IReadOnlyList<JsonDataException> errors = DataValidator.Validate(new StrictJsonReader(), "data", files, texts);
            Assert.That(errors.Select(e => e.Message), Is.Empty);
        }
    }
}
