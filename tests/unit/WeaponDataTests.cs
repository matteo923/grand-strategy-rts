// T-S4-01 : tests d'acceptation des données d'armes, écrits depuis la spécification du ticket et la roadmap (S4) :
// data/base/weapons/ décrit, par arme, identifiant, type, calibre, cadence, chargeur, rechargement, courbe de précision
// (distances 0, 25, 50, 100, 200 et 400 m, interpolée), dispersion, suppression et létalité (tué, blessure grave,
// blessure légère). Une douzaine d'armes de l'ère 1 couvrant les neuf types. Valeurs de la roadmap : courbe et létalité
// du fusil, suppression du fusil (0,8), de la mitrailleuse légère (1,5) et lourde (2,2).
// Les documents jouets ci-dessous ne sont pas des données de jeu.
using System;
using System.IO;
using System.Linq;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Combat;

namespace Tests.Unit
{
    [TestFixture]
    public class WeaponDataTests
    {
        private const double Tolerance = 1e-6;
        private static readonly int[] RoadmapRanges = { 0, 25, 50, 100, 200, 400 };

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

        private static DataRegistry<WeaponDefinition> Shipped() =>
            WeaponDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "weapons.json"), "weapons.json");

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static WeaponDefinition[] All(DataRegistry<WeaponDefinition> r) =>
            Enumerable.Range(0, r.Count).Select(i => r[i]).ToArray();

        private static string Toy(string type = "bolt_action_rifle", string accuracy = Curve, string lethality = "0.3, \"severe\": 0.3, \"light\": 0.4") =>
            "{\"entries\": [{\"id\": \"weapon.test.rifle\", \"name\": \"weapon.test.rifle.name\", \"type\": \"" + type + "\","
            + " \"caliber\": \"7.92x57mm\", \"rate_rpm\": 15, \"magazine\": 5, \"reload_s\": 4, \"accuracy\": " + accuracy + ","
            + " \"dispersion_mrad\": 3, \"suppression\": 0.8, \"lethality\": {\"kill\": " + lethality + "},"
            + " \"certainty\": \"incertain\", \"sources\": []}]}";

        private const string Curve = "[{\"range_m\": 0, \"p_hit\": 0.75}, {\"range_m\": 100, \"p_hit\": 0.25}, {\"range_m\": 200, \"p_hit\": 0.05}]";

        private static WeaponDefinition LoadToy(string text) =>
            WeaponDefinition.Load(new StrictJsonReader(), text, "toy.json")[0];

        [Test]
        public void Shipped_UneDouzaineDArmes_LesNeufTypesCouverts()
        {
            WeaponDefinition[] weapons = All(Shipped());
            Assert.That(weapons.Length, Is.InRange(10, 14));
            foreach (WeaponType t in Enum.GetValues(typeof(WeaponType)))
            {
                Assert.That(weapons.Any(w => w.Type == t), $"aucune arme de type {t}");
            }
            Assert.That(Enum.GetValues(typeof(WeaponType)).Length, Is.EqualTo(9));
        }

        [Test]
        public void Shipped_ChaqueArme_ChampsRenseignesEtCoherents()
        {
            foreach (WeaponDefinition w in All(Shipped()))
            {
                Assert.That(w.Id, Does.Match(@"^weapon\.[a-z]{3}\.[a-z0-9_]+$"), w.Id);
                Assert.That(w.NameKey, Is.EqualTo(w.Id + ".name"));
                Assert.That(w.Caliber, Is.Not.Empty, w.Id);
                Assert.That(w.RateRpm, Is.GreaterThan(0), w.Id);
                Assert.That(w.Magazine, Is.GreaterThanOrEqualTo(1), w.Id);
                Assert.That(D(w.ReloadSeconds), Is.GreaterThan(0), w.Id);
                Assert.That(D(w.DispersionMrad), Is.GreaterThan(0), w.Id);
                Assert.That(D(w.Suppression), Is.GreaterThan(0).And.LessThanOrEqualTo(100), w.Id);
                Assert.That(D(w.Kill + w.Severe + w.Light), Is.EqualTo(1).Within(Tolerance), w.Id);
            }
        }

        [Test]
        public void Shipped_CourbesAuxDistancesDeLaRoadmap_DecroissantesEtBornees()
        {
            foreach (WeaponDefinition w in All(Shipped()))
            {
                Assert.That(Enumerable.Range(0, w.AccuracyPointCount).Select(i => (int)w.AccuracyRange(i)), Is.EqualTo(RoadmapRanges), w.Id);
                for (int i = 0; i < w.AccuracyPointCount; i++)
                {
                    Assert.That(D(w.AccuracyAt(i)), Is.InRange(0, 1), w.Id);
                    if (i > 0)
                    {
                        Assert.That(w.AccuracyAt(i), Is.LessThanOrEqualTo(w.AccuracyAt(i - 1)), $"{w.Id} : précision qui remonte");
                    }
                }
            }
        }

        [Test]
        public void Shipped_Precision400m_RealistePourToutSaufLeFusilDePrecision()
        {
            // Piège du sprint : « précision irréaliste à 400 m ». Plafond de conception : celui du fusil de la roadmap.
            foreach (WeaponDefinition w in All(Shipped()).Where(x => x.Type != WeaponType.SniperRifle))
            {
                Assert.That(D(w.BaseHitChance((Fix)400)), Is.LessThanOrEqualTo(0.04), w.Id);
            }
        }

        [Test]
        public void Shipped_FusilAVerrou_CourbeEtLetaliteDeLaRoadmap()
        {
            WeaponDefinition rifle = All(Shipped()).First(w => w.Type == WeaponType.BoltActionRifle);
            double[] expected = { 0.75, 0.55, 0.40, 0.22, 0.09, 0.03 };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(D(rifle.AccuracyAt(i)), Is.EqualTo(expected[i]).Within(Tolerance));
            }
            Assert.That(D(rifle.Kill), Is.EqualTo(0.30).Within(Tolerance));
            Assert.That(D(rifle.Severe), Is.EqualTo(0.30).Within(Tolerance));
            Assert.That(D(rifle.Light), Is.EqualTo(0.40).Within(Tolerance));
        }

        [TestCase(WeaponType.BoltActionRifle, 0.8)]
        [TestCase(WeaponType.LightMachineGun, 1.5)]
        [TestCase(WeaponType.HeavyMachineGun, 2.2)]
        public void Shipped_SuppressionParType_ValeursDeLaRoadmap(WeaponType type, double expected)
        {
            WeaponDefinition[] ofType = All(Shipped()).Where(w => w.Type == type).ToArray();
            Assert.That(ofType, Is.Not.Empty);
            foreach (WeaponDefinition w in ofType)
            {
                Assert.That(D(w.Suppression), Is.EqualTo(expected).Within(Tolerance), w.Id);
            }
        }

        [TestCase(0, 0.75)]
        [TestCase(50, 0.50)]
        [TestCase(150, 0.15)]
        [TestCase(200, 0.05)]
        [TestCase(1000, 0.05)]
        public void BaseHitChance_EntreDeuxPoints_InterpolationLineaireEtDernierPointAuDela(int metres, double expected)
        {
            Assert.That(D(LoadToy(Toy()).BaseHitChance((Fix)metres)), Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void BaseHitChance_DistanceNegative_PremierPoint()
        {
            Assert.That(D(LoadToy(Toy()).BaseHitChance(-(Fix)5)), Is.EqualTo(0.75).Within(Tolerance));
        }

        [Test]
        public void Load_ChampsLus_ValeursExactes()
        {
            WeaponDefinition w = LoadToy(Toy());
            Assert.That(w.Id, Is.EqualTo("weapon.test.rifle"));
            Assert.That(w.Type, Is.EqualTo(WeaponType.BoltActionRifle));
            Assert.That(w.Caliber, Is.EqualTo("7.92x57mm"));
            Assert.That(w.RateRpm, Is.EqualTo(15));
            Assert.That(w.Magazine, Is.EqualTo(5));
            Assert.That(D(w.ReloadSeconds), Is.EqualTo(4).Within(Tolerance));
            Assert.That(D(w.DispersionMrad), Is.EqualTo(3).Within(Tolerance));
            Assert.That(D(w.Suppression), Is.EqualTo(0.8).Within(Tolerance));
        }

        [TestCase("smg")]
        [TestCase("rifle")]
        public void Load_TypeInconnu_Erreur(string type)
        {
            Assert.Throws<JsonDataException>(() => LoadToy(Toy(type: type)));
        }

        [TestCase("0.5, \"severe\": 0.3, \"light\": 0.4")]
        [TestCase("0.3, \"severe\": 0.3, \"light\": 0.3")]
        [TestCase("-0.1, \"severe\": 0.7, \"light\": 0.4")]
        public void Load_LetaliteDontLaSommeNeFaitPasUn_Erreur(string lethality)
        {
            Assert.Throws<JsonDataException>(() => LoadToy(Toy(lethality: lethality)));
        }

        [TestCase("[]")]
        [TestCase("[{\"range_m\": 10, \"p_hit\": 0.5}]")]
        [TestCase("[{\"range_m\": 0, \"p_hit\": 0.5}, {\"range_m\": 0, \"p_hit\": 0.4}]")]
        [TestCase("[{\"range_m\": 0, \"p_hit\": 0.5}, {\"range_m\": 50, \"p_hit\": 1.2}]")]
        public void Load_CourbeInvalide_Erreur(string accuracy)
        {
            Assert.Throws<JsonDataException>(() => LoadToy(Toy(accuracy: accuracy)));
        }
    }
}
