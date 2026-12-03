// T-S1-07 : tests d'acceptation de DataRegistry<T>, écrits depuis la spécification du ticket et de l'ADR-004
// (identifiants stables en snake_case à points, triés au chargement ; erreurs localisées « fichier:ligne »).
using System.Collections.Generic;
using System.Linq;
using Core.Data;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class DataRegistryTests
    {
        private sealed class Weapon
        {
            public string Id = "";
            public int Rounds;
            public Fix Caliber;
        }

        private static readonly IJsonReader Reader = new StrictJsonReader();

        private static Weapon ParseWeapon(JsonValue e) => new Weapon
        {
            Id = e.Get("id").AsString(),
            Rounds = e.Get("rounds").AsInt(),
            Caliber = e.Get("caliber").AsFix(),
        };

        private const string Weapons = "{\n"
            + "  \"entries\": [\n"
            + "    {\"id\": \"weapon.ger.mg_34\", \"rounds\": 50, \"caliber\": 7.92},\n"
            + "    {\"id\": \"weapon.fra.fm_24_29\", \"rounds\": 25, \"caliber\": 7.5},\n"
            + "    {\"id\": \"weapon.ger.kar_98k\", \"rounds\": 5, \"caliber\": 7.92}\n"
            + "  ]\n"
            + "}";

        private static DataRegistry<Weapon> Load(string text, string source = "weapons.json")
            => DataRegistry<Weapon>.Load(Reader, text, source, ParseWeapon);

        [Test]
        public void Load_EntreesDansLeDesordre_TrieesParIdentifiant()
        {
            DataRegistry<Weapon> r = Load(Weapons);
            Assert.That(r.Count, Is.EqualTo(3));
            Assert.That(Enumerable.Range(0, r.Count).Select(r.IdAt),
                Is.EqualTo(new[] { "weapon.fra.fm_24_29", "weapon.ger.kar_98k", "weapon.ger.mg_34" }));
            Assert.That(r[0].Rounds, Is.EqualTo(25));
            Assert.That(r[2].Id, Is.EqualTo("weapon.ger.mg_34"));
            Assert.That(r[2].Caliber, Is.EqualTo(Fix.FromRaw(34016140984L)));
        }

        [Test]
        public void TryGetIndex_IdentifiantConnuOuNon()
        {
            DataRegistry<Weapon> r = Load(Weapons);
            Assert.That(r.TryGetIndex("weapon.ger.kar_98k", out int i), Is.True);
            Assert.That(i, Is.EqualTo(1));
            Assert.That(r.IndexOf("weapon.ger.mg_34"), Is.EqualTo(2));
            Assert.That(r.TryGetIndex("weapon.ger.mg_42", out _), Is.False);
            Assert.That(r.TryGetIndex("weapon.ger", out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => r.IndexOf("weapon.ger.mg_42"));
        }

        [Test]
        public void Load_OrdreDesFichiersSansEffet_MemesIndices()
        {
            JsonValue a = Reader.Parse("{\"entries\": [{\"id\": \"b.x\", \"rounds\": 1, \"caliber\": 1}]}", "a.json");
            JsonValue b = Reader.Parse("{\"entries\": [{\"id\": \"a.x\", \"rounds\": 2, \"caliber\": 1},"
                + " {\"id\": \"a_b.x\", \"rounds\": 3, \"caliber\": 1}, {\"id\": \"a.x_y\", \"rounds\": 4, \"caliber\": 1}]}", "b.json");
            DataRegistry<Weapon> r1 = DataRegistry<Weapon>.FromDocuments(new[] { a, b }, ParseWeapon);
            DataRegistry<Weapon> r2 = DataRegistry<Weapon>.FromDocuments(new[] { b, a }, ParseWeapon);
            string[] expected = { "a.x", "a.x_y", "a_b.x", "b.x" }; // ordre ordinal : '.' < '_'
            Assert.That(Enumerable.Range(0, r1.Count).Select(r1.IdAt), Is.EqualTo(expected));
            Assert.That(Enumerable.Range(0, r2.Count).Select(r2.IdAt), Is.EqualTo(expected));
            Assert.That(Enumerable.Range(0, r2.Count).Select(k => r2[k].Rounds), Is.EqualTo(new[] { 2, 4, 3, 1 }));
        }

        [Test]
        public void Load_ListeVide_RegistreVide()
        {
            Assert.That(Load("{\"entries\": []}").Count, Is.EqualTo(0));
        }

        [Test]
        public void Load_IdentifiantDuplique_ErreurALaSecondeOccurrence()
        {
            string text = "{\"entries\": [\n"
                + " {\"id\": \"weapon.ger.mg_34\", \"rounds\": 50, \"caliber\": 7.92},\n"
                + " {\"id\": \"weapon.ger.mg_34\", \"rounds\": 75, \"caliber\": 7.92}\n]}";
            JsonDataException e = Assert.Throws<JsonDataException>(() => Load(text))!;
            Assert.That(e.Message, Does.StartWith("weapons.json:3:"));
            Assert.That(e.Message, Does.Contain("weapon.ger.mg_34"));
        }

        [Test]
        public void FromDocuments_DoublonEntreFichiers_ErreurDansLeSecond()
        {
            JsonValue a = Reader.Parse("{\"entries\": [{\"id\": \"a.x\", \"rounds\": 1, \"caliber\": 1}]}", "a.json");
            JsonValue b = Reader.Parse("{\"entries\": [\n{\"id\": \"a.x\", \"rounds\": 2, \"caliber\": 1}]}", "b.json");
            JsonDataException e = Assert.Throws<JsonDataException>(
                () => DataRegistry<Weapon>.FromDocuments(new[] { a, b }, ParseWeapon))!;
            Assert.That(e.Source, Is.EqualTo("b.json"));
            Assert.That(e.Line, Is.EqualTo(2));
            Assert.That(e.Message, Does.Contain("a.json:1:"), "le message cite la première définition");
        }

        [TestCase("\"Weapon.ger.mg_34\"")]
        [TestCase("\"weapon.ger.mg-34\"")]
        [TestCase("\"weapon..mg_34\"")]
        [TestCase("\".weapon\"")]
        [TestCase("\"weapon.\"")]
        [TestCase("\"\"")]
        [TestCase("\"arme.fra.mitrailleuse_é\"")]
        [TestCase("34")]
        public void Load_IdentifiantInvalide_ErreurLocalisee(string id)
        {
            string text = "{\"entries\": [\n  {\"id\": " + id + ", \"rounds\": 1, \"caliber\": 1}\n]}";
            JsonDataException e = Assert.Throws<JsonDataException>(() => Load(text))!;
            Assert.That((e.Line, e.Column), Is.EqualTo((2, 10)), e.Message);
        }

        [TestCase("[]")]
        [TestCase("{}")]
        [TestCase("{\"entries\": {}}")]
        [TestCase("{\"entries\": [42]}")]
        [TestCase("{\"entries\": [{\"rounds\": 1, \"caliber\": 1}]}")]
        public void Load_StructureInvalide_Erreur(string text)
        {
            JsonDataException e = Assert.Throws<JsonDataException>(() => Load(text))!;
            Assert.That(e.Source, Is.EqualTo("weapons.json"));
        }

        [Test]
        public void Load_ErreurDuLecteurDEntree_PropageeAvecSonEmplacement()
        {
            string text = "{\"entries\": [\n  {\"id\": \"a.x\", \"rounds\": \"cinq\", \"caliber\": 1}\n]}";
            JsonDataException e = Assert.Throws<JsonDataException>(() => Load(text))!;
            Assert.That((e.Line, e.Column), Is.EqualTo((2, 27)));
        }
    }
}
