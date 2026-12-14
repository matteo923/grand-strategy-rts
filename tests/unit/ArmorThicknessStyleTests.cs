// T-S5-09 : tests d'acceptation du mode d'affichage des épaisseurs de blindage, écrits depuis la spécification du ticket :
// chaque face d'un véhicule prend la couleur de sa bande d'épaisseur (face ouverte à part, bandes croissantes, au-delà de
// la dernière : couleur la plus épaisse) ; la jauge passe de la couleur basse à la haute avec la chance de percer ; tout
// vient de data/base/render/armor_view.json, et la disposition de la démo ne nomme que des véhicules existants.
using System.IO;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Debug;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class ArmorThicknessStyleTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static string Text => File.ReadAllText(Path.Combine(Root(), "data", "base", "render", "armor_view.json"));

        private static ArmorThicknessStyle Load(string text) => ArmorThicknessStyle.Load(new StrictJsonReader(), text, "armor_view.json");

        private static int Rgb(JsonValue color) => (color[0].AsInt() << 16) | (color[1].AsInt() << 8) | color[2].AsInt();

        [Test]
        public void Couleurs_ParBandeDEpaisseur()
        {
            ArmorThicknessStyle style = Load(Text);
            JsonValue doc = new StrictJsonReader().Parse(Text, "armor_view.json");
            JsonValue bands = doc.Get("bands");
            Assert.That(style.BandCount, Is.EqualTo(bands.Count));
            Assert.That(style.ColorOf(Fix.Zero), Is.EqualTo(Rgb(doc.Get("open_color"))), "face ouverte");
            Fix previous = Fix.Zero;
            for (int i = 0; i < bands.Count; i++)
            {
                Fix below = bands[i].Get("below_mm").AsFix();
                int color = Rgb(bands[i].Get("color"));
                Assert.That(style.BandBelowMm(i), Is.EqualTo(below));
                Assert.That(style.ColorOf(below - Fix.Epsilon), Is.EqualTo(color), $"juste sous {below} mm");
                Assert.That(style.ColorOf((previous + below) / (Fix)2), Is.EqualTo(color), $"bande {i}");
                Assert.That(style.ColorOf(below), Is.Not.EqualTo(color), $"{below} mm : bande suivante");
                previous = below;
            }
            Assert.That(style.ColorOf(previous), Is.EqualTo(Rgb(doc.Get("thickest_color"))));
            Assert.That(style.ColorOf((Fix)500), Is.EqualTo(Rgb(doc.Get("thickest_color"))));
        }

        [Test]
        public void Jauge_DeLaCouleurBasseALaHaute()
        {
            ArmorThicknessStyle style = Load(Text);
            JsonValue gauge = new StrictJsonReader().Parse(Text, "armor_view.json").Get("gauge");
            int low = Rgb(gauge.Get("low_color")), high = Rgb(gauge.Get("high_color"));
            Assert.That(style.GaugeColor(Fix.Zero), Is.EqualTo(low));
            Assert.That(style.GaugeColor(Fix.One), Is.EqualTo(high));
            Assert.That(style.GaugeColor(-Fix.One), Is.EqualTo(low), "bornée");
            Assert.That(style.GaugeColor((Fix)3), Is.EqualTo(high), "bornée");
            int mid = style.GaugeColor(Fix.FromRatio(1, 2));
            for (int shift = 0; shift <= 16; shift += 8)
            {
                int a = (low >> shift) & 255, b = (high >> shift) & 255, m = (mid >> shift) & 255;
                Assert.That(m, Is.InRange(System.Math.Min(a, b), System.Math.Max(a, b)), "composante entre les deux bornes");
                Assert.That(System.Math.Abs((2 * m) - (a + b)), Is.LessThanOrEqualTo(2), "milieu");
            }
            Assert.That(style.GaugeEmptyColor, Is.EqualTo(Rgb(gauge.Get("empty_color"))));
            Assert.That(style.GaugeLengthM, Is.GreaterThan(Fix.Zero));
            Assert.That(style.GaugeHeightM, Is.GreaterThan(Fix.Zero));
        }

        [Test]
        public void Demo_VehiculesExistants_DeuxCamps()
        {
            ArmorThicknessStyle style = Load(Text);
            DataRegistry<VehicleDefinition> vehicles = VehicleDefinition.Load(new StrictJsonReader(),
                File.ReadAllText(Path.Combine(Root(), "data", "base", "vehicles", "vehicles.json")), "vehicles.json");
            Assert.That(style.DemoCount, Is.GreaterThanOrEqualTo(2));
            bool side0 = false, side1 = false;
            for (int i = 0; i < style.DemoCount; i++)
            {
                Assert.That(vehicles.IndexOf(style.DemoVehicle(i)), Is.GreaterThanOrEqualTo(0), style.DemoVehicle(i));
                side0 |= style.DemoSide(i) == 0;
                side1 |= style.DemoSide(i) == 1;
            }
            Assert.That(side0 && side1, Is.True, "les deux camps sont présents");
            Assert.That(style.SideColor(0), Is.Not.EqualTo(style.SideColor(1)));
        }

        [TestCase("\"below_mm\": 16", "\"below_mm\": 70", "bandes non croissantes")]
        [TestCase("\"open_color\": [", "\"open_color\": [300, ", "composante hors de 0 à 255")]
        [TestCase("\"side\": 1", "\"side\": 2", "camp hors de 0 et 1")]
        [TestCase("\"certainty\"", "\"inconnu\": 1, \"certainty\"", "clé inattendue")]
        public void Refus_DonneesIncoherentes(string from, string to, string why)
        {
            string text = Text;
            Assert.That(text, Does.Contain(from), "cas de test à revoir");
            int at = text.IndexOf(from, System.StringComparison.Ordinal);
            string broken = text.Substring(0, at) + to + text.Substring(at + from.Length);
            Assert.Throws<JsonDataException>(() => Load(broken), why);
        }
    }
}
