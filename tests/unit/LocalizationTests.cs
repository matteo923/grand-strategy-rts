// T-S1-10 : tests d'acceptation de la localisation, écrits depuis la spécification du ticket : tables `fr` et `en`,
// clés hiérarchiques, repli sur l'anglais, détection des clés manquantes (y compris dans les données du dépôt).
// Les textes ci-dessous sont des jouets de test, pas des données de jeu.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Core.Data;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class LocalizationTests
    {
        private const string En = "{\n"
            + "  \"ui\": {\n"
            + "    \"menu\": {\"new_game\": \"New game\", \"quit\": \"Quit\"},\n"
            + "    \"ok\": \"OK\"\n"
            + "  },\n"
            + "  \"weapon.ger.mg_34.name\": \"MG 34\"\n"
            + "}\n";

        private const string Fr = "{\n"
            + "  \"ui\": {\n"
            + "    \"menu\": {\"new_game\": \"Nouvelle partie\"},\n"
            + "    \"ok\": \"OK\"\n"
            + "  }\n"
            + "}\n";

        private static LocalizationTable Load(string language, params string[] texts)
        {
            string[] sources = texts.Select((_, i) => $"data/loc/{language}/f{i}.json").ToArray();
            return LocalizationTable.Load(new StrictJsonReader(), language, sources, texts);
        }

        [Test]
        public void Load_ClesHierarchiques_AplatiesEnClesAPoints()
        {
            LocalizationTable en = Load("en", En);
            Assert.That(en.Language, Is.EqualTo("en"));
            Assert.That(en.Count, Is.EqualTo(4));
            Assert.That(en.TryGet("ui.menu.new_game", out string text), Is.True);
            Assert.That(text, Is.EqualTo("New game"));
            Assert.That(en.TryGet("weapon.ger.mg_34.name", out text), Is.True);
            Assert.That(text, Is.EqualTo("MG 34"));
            Assert.That(en.TryGet("ui.menu", out _), Is.False, "un nœud intermédiaire n'est pas une clé");
            Assert.That(en.TryGet("ui.absent", out _), Is.False);
        }

        [Test]
        public void Load_Cles_TrieesEnOrdreOrdinalQuelQueSoitLOrdreDesFichiers()
        {
            LocalizationTable a = Load("en", "{\"b\": \"2\", \"a\": {\"z\": \"1\"}}", "{\"_x\": \"3\"}");
            LocalizationTable b = Load("en", "{\"_x\": \"3\"}", "{\"a\": {\"z\": \"1\"}, \"b\": \"2\"}");
            string[] keysA = Enumerable.Range(0, a.Count).Select(a.KeyAt).ToArray();
            string[] keysB = Enumerable.Range(0, b.Count).Select(b.KeyAt).ToArray();
            Assert.That(keysA, Is.EqualTo(new[] { "_x", "a.z", "b" }));
            Assert.That(keysB, Is.EqualTo(keysA));
        }

        [TestCase("{\"ui\": {\"ok\": \"OK\"}, \"ui.ok\": \"OK\"}", "ui.ok", TestName = "Load_CleAPointsEtHierarchie_DoublonDetecte")]
        [TestCase("{\"ui\": {\"ok\": 3}}", "chaîne", TestName = "Load_TexteNonChaine_Refuse")]
        [TestCase("{\"ui\": {\"Ok\": \"OK\"}}", "Ok", TestName = "Load_CleMalFormee_Refusee")]
        [TestCase("[\"OK\"]", "objet", TestName = "Load_RacineNonObjet_Refusee")]
        public void Load_FichierInvalide_ErreurLocalisee(string text, string expected)
        {
            var e = Assert.Throws<JsonDataException>(() => Load("en", text));
            Assert.That(e!.Message, Does.StartWith("data/loc/en/f0.json:1:"));
            Assert.That(e.Message, Does.Contain(expected));
        }

        [Test]
        public void Load_MemeCleDansDeuxFichiers_DoublonSignaleAuSecond()
        {
            var e = Assert.Throws<JsonDataException>(() => Load("en", "{\"ui\": {\"ok\": \"OK\"}}", "{\"ui.ok\": \"OK\"}"));
            Assert.That(e!.Message, Does.StartWith("data/loc/en/f1.json:1:").And.Contain("ui.ok"));
        }

        [Test]
        public void MissingKeys_CleAbsenteDuFrancais_Detectee()
        {
            LocalizationTable en = Load("en", En);
            LocalizationTable fr = Load("fr", Fr);
            Assert.That(fr.MissingKeys(en), Is.EqualTo(new[] { "ui.menu.quit", "weapon.ger.mg_34.name" }));
            Assert.That(en.MissingKeys(en), Is.Empty);
        }

        [Test]
        public void Get_CleTraduite_TexteDeLaLangueChoisie()
        {
            var loc = new Localizer(Load("en", En), Load("fr", Fr));
            Assert.That(loc.Language, Is.EqualTo("fr"));
            Assert.That(loc.Get("ui.menu.new_game"), Is.EqualTo("Nouvelle partie"));
        }

        [Test]
        public void Get_CleAbsenteDuFrancais_RepliSurLAnglais()
        {
            var loc = new Localizer(Load("en", En), Load("fr", Fr));
            Assert.That(loc.Get("ui.menu.quit"), Is.EqualTo("Quit"));
            Assert.That(loc.Get("weapon.ger.mg_34.name"), Is.EqualTo("MG 34"));
        }

        [Test]
        public void Get_CleAbsentePartout_RendLaCleElleMeme()
        {
            var loc = new Localizer(Load("en", En), Load("fr", Fr));
            Assert.That(loc.Get("ui.menu.options"), Is.EqualTo("ui.menu.options"));
        }

        [Test]
        public void Localizer_RepliQuiNEstPasLAnglais_Refuse()
        {
            Assert.That(Localizer.FallbackLanguage, Is.EqualTo("en"));
            Assert.Throws<System.ArgumentException>(() => new Localizer(Load("fr", Fr), Load("fr", Fr)));
        }

        // Critère du ticket sur les vraies tables : data/loc/en et data/loc/fr existent et le français a toutes les clés
        // de l'anglais (le validateur fait le même contrôle pour validate-data, donc tools/check).
        [Test]
        public void DonneesDuDepot_FrancaisEtAnglais_AucuneCleManquante()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            LocalizationTable en = LoadDir(dir!.FullName, "en");
            LocalizationTable fr = LoadDir(dir.FullName, "fr");
            Assert.That(en.Count, Is.GreaterThan(0), "data/loc/en vide");
            Assert.That(fr.MissingKeys(en), Is.Empty, "clés de data/loc/en absentes de data/loc/fr");
            Assert.That(en.MissingKeys(fr), Is.Empty, "clés de data/loc/fr absentes de data/loc/en (aucun repli possible)");
        }

        private static LocalizationTable LoadDir(string root, string language)
        {
            string[] files = Directory.GetFiles(Path.Combine(root, "data", "loc", language), "*.json")
                .OrderBy(f => f, System.StringComparer.Ordinal).ToArray();
            var utf8 = new UTF8Encoding(false, true);
            string[] texts = files.Select(f => utf8.GetString(File.ReadAllBytes(f))).ToArray();
            return LocalizationTable.Load(new StrictJsonReader(), language, files, texts);
        }
    }
}
