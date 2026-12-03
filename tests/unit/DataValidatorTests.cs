// T-S1-08 : tests d'acceptation de DataValidator, écrits depuis la spécification du ticket : schéma, unicité des
// identifiants, références croisées, bornes de valeurs et clés de localisation, messages « fichier:ligne ».
// Les valeurs ci-dessous sont des jouets de test, pas des données de jeu.
using System.Collections.Generic;
using System.Linq;
using Core.Data;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class DataValidatorTests
    {
        private const string Root = "data";

        private const string WeaponSchema = "{\n"
            + "  \"$schema\": \"https://json-schema.org/draft/2020-12/schema\",\n"
            + "  \"type\": \"object\", \"required\": [\"entries\"], \"additionalProperties\": false,\n"
            + "  \"properties\": {\"entries\": {\"type\": \"array\", \"minItems\": 1, \"items\": {\n"
            + "    \"type\": \"object\", \"required\": [\"id\", \"name\", \"rounds\"], \"additionalProperties\": false,\n"
            + "    \"properties\": {\n"
            + "      \"id\": {\"type\": \"string\"},\n"
            + "      \"name\": {\"type\": \"string\", \"x-loc\": true},\n"
            + "      \"rounds\": {\"type\": \"integer\", \"minimum\": 1, \"maximum\": 200},\n"
            + "      \"spread\": {\"type\": \"number\", \"minimum\": 0, \"maximum\": 1.25},\n"
            + "      \"kind\": {\"enum\": [\"mg\", \"rifle\"]}\n"
            + "    }}}}\n"
            + "}\n";

        private const string UnitSchema = "{\n"
            + "  \"$schema\": \"https://json-schema.org/draft/2020-12/schema\",\n"
            + "  \"type\": \"object\", \"required\": [\"entries\"],\n"
            + "  \"properties\": {\"entries\": {\"type\": \"array\", \"items\": {\n"
            + "    \"type\": \"object\", \"required\": [\"id\", \"weapon\"],\n"
            + "    \"properties\": {\"id\": {\"type\": \"string\"}, \"weapon\": {\"type\": \"string\", \"x-ref\": \"weapon\"}}\n"
            + "  }}}\n"
            + "}\n";

        private const string Weapons = "{\n"
            + "  \"entries\": [\n"
            + "    {\"id\": \"weapon.ger.mg_34\", \"name\": \"weapon.ger.mg_34.name\", \"rounds\": 50, \"spread\": 0.5, \"kind\": \"mg\"},\n"
            + "    {\"id\": \"weapon.ger.kar_98k\", \"name\": \"weapon.ger.kar_98k.name\", \"rounds\": 5}\n"
            + "  ]\n"
            + "}\n";

        private const string Units = "{\n"
            + "  \"entries\": [\n"
            + "    {\"id\": \"unit.ger.rifle_squad\",\n"
            + "     \"weapon\": \"weapon.ger.kar_98k\"}\n"
            + "  ]\n"
            + "}\n";

        private const string LocFr = "{\"weapon.ger.mg_34.name\": \"MG 34\", \"weapon.ger.kar_98k.name\": \"Kar 98k\"}\n";
        private const string LocEn = "{\"weapon.ger.mg_34.name\": \"MG 34\", \"weapon.ger.kar_98k.name\": \"Kar 98k\"}\n";

        private static SortedDictionary<string, string> ValidTree() => new SortedDictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["schemas/weapons.schema.json"] = WeaponSchema,
            ["schemas/units.schema.json"] = UnitSchema,
            ["base/armes/weapons.json"] = Weapons,
            ["base/unites/units.json"] = Units,
            ["loc/fr/weapons.json"] = LocFr,
            ["loc/en/weapons.json"] = LocEn,
        };

        private static string[] Validate(IDictionary<string, string> files)
        {
            IReadOnlyList<JsonDataException> errors =
                DataValidator.Validate(new StrictJsonReader(), Root, files.Keys.ToArray(), files.Values.ToArray());
            return errors.Select(e => e.Message).ToArray();
        }

        private static string[] ValidateWith(string path, string text)
        {
            SortedDictionary<string, string> files = ValidTree();
            files[path] = text;
            return Validate(files);
        }

        [Test]
        public void Validate_ArbreValide_AucuneErreur()
        {
            Assert.That(Validate(ValidTree()), Is.Empty);
        }

        [Test]
        public void Validate_ArbreVide_AucuneErreur()
        {
            Assert.That(Validate(new Dictionary<string, string>()), Is.Empty);
        }

        [Test]
        public void Validate_ReferenceCassee_SignaleeAuFichierEtALaLigne()
        {
            string[] errors = ValidateWith("base/unites/units.json", Units.Replace("weapon.ger.kar_98k", "weapon.ger.kar_99"));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/unites/units.json:4:"));
            Assert.That(errors[0], Does.Contain("weapon.ger.kar_99"));
        }

        [Test]
        public void Validate_ReferenceVersUnAutreType_Refusee()
        {
            string[] errors = ValidateWith("base/unites/units.json", Units.Replace("weapon.ger.kar_98k", "unit.ger.rifle_squad"));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/unites/units.json:4:"));
        }

        [Test]
        public void Validate_IdentifiantEnDoubleDansDeuxFichiers_SignaleAuSecond()
        {
            SortedDictionary<string, string> files = ValidTree();
            files["base/armes_bis/weapons.json"] = Weapons.Replace("weapon.ger.kar_98k\", \"name", "weapon.ger.kar_99\", \"name");
            string[] errors = Validate(files);
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/base/armes_bis/weapons.json:3:"));
            Assert.That(errors[0], Does.Contain("weapon.ger.mg_34").And.Contain("data/base/armes/weapons.json:3:"));
        }

        [Test]
        public void Validate_IdentifiantMalForme_Refuse()
        {
            string[] errors = ValidateWith("base/unites/units.json", Units.Replace("unit.ger.rifle_squad", "Unit.Ger.Rifle"));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/unites/units.json:3:"));
        }

        [TestCase("\"rounds\": 50", "\"rounds\": \"50\"", "integer")]
        [TestCase("\"rounds\": 50", "\"rounds\": 50.5", "integer")]
        [TestCase("\"rounds\": 50", "\"rounds\": 0", "minimum")]
        [TestCase("\"rounds\": 50", "\"rounds\": 201", "maximum")]
        [TestCase("\"spread\": 0.5", "\"spread\": 1.250001", "maximum")]
        [TestCase("\"kind\": \"mg\"", "\"kind\": \"smg\"", "enum")]
        [TestCase("\"kind\": \"mg\"", "\"kind\": \"mg\", \"weight\": 12", "weight")]
        [TestCase("\"rounds\": 50, ", "", "rounds")]
        public void Validate_ValeurHorsSchema_SignaleeAvecLaLigne(string from, string to, string expected)
        {
            string[] errors = ValidateWith("base/armes/weapons.json", Weapons.Replace(from, to));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/armes/weapons.json:3:"));
            Assert.That(errors[0], Does.Contain(expected));
        }

        [Test]
        public void Validate_BorneDecimaleExacte_Acceptee()
        {
            Assert.That(ValidateWith("base/armes/weapons.json", Weapons.Replace("\"spread\": 0.5", "\"spread\": 1.25")), Is.Empty);
        }

        [Test]
        public void Validate_CleDeLocalisationAbsenteDUneLangue_Signalee()
        {
            string[] errors = ValidateWith("loc/en/weapons.json", "{\"weapon.ger.mg_34.name\": \"MG 34\"}\n");
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/armes/weapons.json:4:"));
            Assert.That(errors[0], Does.Contain("weapon.ger.kar_98k.name").And.Contain("en"));
        }

        [Test]
        public void Validate_FichierSansSchema_Signale()
        {
            string[] errors = ValidateWith("base/armes/mortars.json", "{\"entries\": []}\n");
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/armes/mortars.json:1:1:").And.Contain("mortars.schema.json"));
        }

        [Test]
        public void Validate_MotCleDeSchemaInconnu_SignaleDansLeSchema()
        {
            string[] errors = ValidateWith("schemas/units.schema.json", UnitSchema.Replace("\"x-ref\"", "\"pattern\": \"^w\", \"x-ref\""));
            Assert.That(errors, Has.Some.Matches<string>(e => e.StartsWith("data/schemas/units.schema.json:6:") && e.Contains("pattern")));
        }

        [Test]
        public void Validate_JsonMalForme_SignaleAvecLaLigne()
        {
            string[] errors = ValidateWith("base/unites/units.json", Units.Replace("\"}\n", "\",}\n"));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/unites/units.json:4:"));
        }

        [Test]
        public void Validate_FichierHorsArborescence_Signale()
        {
            string[] errors = ValidateWith("base/casse.json", "{}\n");
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0], Does.StartWith("data/base/casse.json:1:1:"));
        }

        [Test]
        public void Validate_ErreursMultiples_TrieesQuelQueSoitLOrdreDesFichiers()
        {
            SortedDictionary<string, string> files = ValidTree();
            files["base/unites/units.json"] = Units.Replace("weapon.ger.kar_98k", "weapon.ger.nope");
            files["base/armes/weapons.json"] = Weapons.Replace("\"rounds\": 5}", "\"rounds\": 500}");
            string[] expected = Validate(files);
            Assert.That(expected, Has.Length.EqualTo(2));
            Assert.That(expected[0], Does.StartWith("data/base/armes/weapons.json:4:"));
            var reversed = files.Reverse().ToArray();
            string[] actual = DataValidator.Validate(new StrictJsonReader(), Root,
                reversed.Select(p => p.Key).ToArray(), reversed.Select(p => p.Value).ToArray()).Select(e => e.Message).ToArray();
            Assert.That(actual, Is.EqualTo(expected));
        }

        // T-S1-09 : couches de mods. `mods/<id>/<domaine>/<nom>.json` est superposé à `base/<domaine>/<nom>.json`
        // (mods dans l'ordre ordinal de leur identifiant), puis le résultat est validé comme la base.
        private const string ModMerge = "{\"entries\": [\n"
            + "  {\"id\": \"weapon.ger.mg_34\", \"$op\": \"merge\",\n"
            + "   \"rounds\": 75}\n"
            + "]}\n";

        [Test]
        public void Validate_ModValide_FusionneSansErreur()
        {
            Assert.That(ValidateWith("mods/m1/armes/weapons.json", ModMerge), Is.Empty);
        }

        [Test]
        public void Validate_ModHorsSchema_SignaleDansLeFichierDuMod()
        {
            string[] errors = ValidateWith("mods/m1/armes/weapons.json", ModMerge.Replace("75", "500"));
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/mods/m1/armes/weapons.json:3:").And.Contain("maximum"));
        }

        [Test]
        public void Validate_ModCibleInconnue_Signalee()
        {
            string[] errors = ValidateWith("mods/m1/armes/weapons.json", ModMerge.Replace("mg_34", "mg_42"));
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/mods/m1/armes/weapons.json:2:").And.Contain("weapon.ger.mg_42"));
        }

        [Test]
        public void Validate_ModSupprimeUneArmeReferencee_ReferenceCasseeSignalee()
        {
            string[] errors = ValidateWith("mods/m1/armes/weapons.json", "{\"entries\": [{\"id\": \"weapon.ger.kar_98k\", \"$op\": \"remove\"}]}\n");
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/base/unites/units.json:4:").And.Contain("weapon.ger.kar_98k"));
        }

        [Test]
        public void Validate_ModSansFichierDeBase_ValideParLeSchemaDeMemeNom()
        {
            string added = "{\"entries\": [{\"id\": \"weapon.ita.m91\", \"name\": \"weapon.ger.mg_34.name\", \"rounds\": 0}]}\n";
            string[] errors = ValidateWith("mods/m1/armes_ita/weapons.json", added);
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/mods/m1/armes_ita/weapons.json:1:").And.Contain("minimum"));
        }

        [Test]
        public void Validate_DeuxMods_AppliquesDansLOrdreOrdinalDeLeurIdentifiant()
        {
            SortedDictionary<string, string> files = ValidTree();
            files["mods/b_readd/armes/weapons.json"] =
                "{\"entries\": [{\"id\": \"weapon.ger.kar_98k\", \"name\": \"weapon.ger.kar_98k.name\", \"rounds\": 10}]}\n";
            files["mods/a_remove/armes/weapons.json"] = "{\"entries\": [{\"id\": \"weapon.ger.kar_98k\", \"$op\": \"remove\"}]}\n";
            Assert.That(Validate(files), Is.Empty);
            files["mods/c_remove/armes/weapons.json"] = files["mods/a_remove/armes/weapons.json"];
            files.Remove("mods/a_remove/armes/weapons.json");
            string[] errors = Validate(files);
            Assert.That(errors, Has.Some.StartsWith("data/mods/b_readd/armes/weapons.json:1:"));
        }
        // T-S1-10 : clés hiérarchiques, langue de repli « en », clés de l'anglais manquantes dans une autre langue.
        [Test]
        public void Validate_LocalisationHierarchique_Acceptee()
        {
            SortedDictionary<string, string> files = ValidTree();
            files["loc/fr/weapons.json"] = "{\"weapon\": {\"ger\": {\"mg_34\": {\"name\": \"MG 34\"},\n"
                + "  \"kar_98k.name\": \"Kar 98k\"}}}\n";
            Assert.That(Validate(files), Is.Empty);
        }

        [Test]
        public void Validate_CleDeLAnglaisAbsenteDuFrancais_SignaleeDansLeFichierAnglais()
        {
            SortedDictionary<string, string> files = ValidTree();
            files["loc/en/ui.json"] = "{\n  \"ui\": {\n    \"menu\": {\"quit\": \"Quit\"}}}\n";
            string[] errors = Validate(files);
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/loc/en/ui.json:3:"));
            Assert.That(errors[0], Does.Contain("ui.menu.quit").And.Contain("« fr »"));
        }

        [Test]
        public void Validate_LangueDeRepliAbsente_Signalee()
        {
            SortedDictionary<string, string> files = ValidTree();
            files.Remove("loc/en/weapons.json");
            files["loc/de/weapons.json"] = LocFr;
            string[] errors = Validate(files);
            Assert.That(errors, Has.Length.EqualTo(1), string.Join("\n", errors));
            Assert.That(errors[0], Does.StartWith("data/loc/de/weapons.json:1:1:").And.Contain("« en »"));
        }

        [Test]
        public void Validate_TexteDeLocalisationNonChaineDansUnObjet_Signale()
        {
            string[] errors = ValidateWith("loc/fr/weapons.json", "{\"weapon.ger.mg_34.name\": \"MG 34\", \"weapon.ger.kar_98k\": {\"name\": 98}}\n");
            Assert.That(errors, Has.Some.StartsWith("data/loc/fr/weapons.json:1:").And.Contain("chaîne"));
        }
    }
}
