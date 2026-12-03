// T-S1-09 : tests d'acceptation des couches de mods, écrits depuis la spécification du ticket : fusion
// `replace`, `merge`, `remove` par identifiant entre `data/base/` et un mod, identifiants triés au chargement
// (chaîne stable -> entier = rang ordinal). Les valeurs ci-dessous sont des jouets de test, pas des données de jeu.
using System.Linq;
using System.Text;
using Core.Data;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class DataLayersTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();

        private const string Base = "{\n"
            + "  \"version\": 1,\n"
            + "  \"entries\": [\n"
            + "    {\"id\": \"t.d\", \"rounds\": 5, \"stats\": {\"a\": 1, \"b\": 2}, \"tags\": [1, 2]},\n"
            + "    {\"id\": \"t.b\", \"rounds\": 7}\n"
            + "  ]\n"
            + "}\n";

        private static JsonValue Parse(string text, string source) => Reader.Parse(text, source);

        private static JsonValue Mod(string entries) => Parse("{\"entries\": [\n" + entries + "\n]}\n", "mods/m/x/t.json");

        private static JsonValue Apply(string modEntries) => DataLayers.Apply(Parse(Base, "base/x/t.json"), Mod(modEntries));

        /// <summary>Écriture compacte d'une valeur, membres dans l'ordre du document.</summary>
        private static string Dump(JsonValue v)
        {
            var sb = new StringBuilder();
            Write(v, sb);
            return sb.ToString();
        }

        private static void Write(JsonValue v, StringBuilder sb)
        {
            switch (v.Kind)
            {
                case JsonKind.Object:
                    sb.Append('{');
                    for (int i = 0; i < v.Count; i++)
                    {
                        sb.Append(i > 0 ? "," : "").Append('"').Append(v.NameAt(i)).Append("\":");
                        Write(v.ValueAt(i), sb);
                    }
                    sb.Append('}');
                    break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < v.Count; i++)
                    {
                        sb.Append(i > 0 ? "," : "");
                        Write(v[i], sb);
                    }
                    sb.Append(']');
                    break;
                case JsonKind.String: sb.Append('"').Append(v.AsString()).Append('"'); break;
                case JsonKind.Number: sb.Append(v.NumberText); break;
                case JsonKind.Boolean: sb.Append(v.AsBool() ? "true" : "false"); break;
                default: sb.Append("null"); break;
            }
        }

        private static string[] Ids(JsonValue doc)
        {
            JsonValue list = doc.Get("entries");
            return Enumerable.Range(0, list.Count).Select(i => list[i].Get("id").AsString()).ToArray();
        }

        private static string? Entry(JsonValue doc, string id)
        {
            JsonValue list = doc.Get("entries");
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Get("id").AsString() == id)
                {
                    return Dump(list[i]);
                }
            }
            return null;
        }

        [Test]
        public void Apply_ModVide_BaseTrieeParIdentifiant()
        {
            JsonValue result = Apply("");
            Assert.That(Ids(result), Is.EqualTo(new[] { "t.b", "t.d" }));
            Assert.That(Entry(result, "t.d"), Is.EqualTo("{\"id\":\"t.d\",\"rounds\":5,\"stats\":{\"a\":1,\"b\":2},\"tags\":[1,2]}"));
        }

        [Test]
        public void Apply_EntreeSansOperation_AjouteeEtTriee()
        {
            JsonValue result = Apply("{\"id\": \"t.c\", \"rounds\": 3}, {\"id\": \"t.a\", \"rounds\": 1}");
            Assert.That(Ids(result), Is.EqualTo(new[] { "t.a", "t.b", "t.c", "t.d" }));
            Assert.That(Entry(result, "t.c"), Is.EqualTo("{\"id\":\"t.c\",\"rounds\":3}"));
        }

        [Test]
        public void Apply_Replace_RemplaceLEntreeEntiere()
        {
            JsonValue result = Apply("{\"id\": \"t.d\", \"$op\": \"replace\", \"rounds\": 9}");
            Assert.That(Entry(result, "t.d"), Is.EqualTo("{\"id\":\"t.d\",\"rounds\":9}"));
            Assert.That(Entry(result, "t.b"), Is.EqualTo("{\"id\":\"t.b\",\"rounds\":7}"));
        }

        [Test]
        public void Apply_Merge_FusionProfondeDesObjetsTableauxRemplaces()
        {
            JsonValue result = Apply("{\"$op\": \"merge\", \"id\": \"t.d\", \"stats\": {\"b\": 3, \"c\": 4}, \"tags\": [9], \"name\": \"n\"}");
            Assert.That(Entry(result, "t.d"),
                Is.EqualTo("{\"id\":\"t.d\",\"rounds\":5,\"stats\":{\"a\":1,\"b\":3,\"c\":4},\"tags\":[9],\"name\":\"n\"}"));
        }

        [Test]
        public void Apply_Merge_ObjetRemplaceParUnScalaire()
        {
            JsonValue result = Apply("{\"id\": \"t.d\", \"$op\": \"merge\", \"stats\": null}");
            Assert.That(Entry(result, "t.d"), Is.EqualTo("{\"id\":\"t.d\",\"rounds\":5,\"stats\":null,\"tags\":[1,2]}"));
        }

        [Test]
        public void Apply_Remove_SupprimeLEntree()
        {
            JsonValue result = Apply("{\"id\": \"t.b\", \"$op\": \"remove\"}");
            Assert.That(Ids(result), Is.EqualTo(new[] { "t.d" }));
        }

        [Test]
        public void Apply_AutresClesRacineDeLaBase_Conservees()
        {
            JsonValue result = Apply("{\"id\": \"t.b\", \"$op\": \"remove\"}");
            Assert.That(result.Get("version").AsInt(), Is.EqualTo(1));
            Assert.That(result.NameAt(0), Is.EqualTo("version"));
        }

        [Test]
        public void Apply_BaseAbsente_ModSeulTrie()
        {
            JsonValue result = DataLayers.Apply(null, Mod("{\"id\": \"t.z\"}, {\"id\": \"t.y\"}"));
            Assert.That(Ids(result), Is.EqualTo(new[] { "t.y", "t.z" }));
        }

        [Test]
        public void Apply_DeuxModsEnChaine_LeSecondVoitLeResultatDuPremier()
        {
            JsonValue first = Apply("{\"id\": \"t.b\", \"$op\": \"remove\"}");
            JsonValue second = DataLayers.Apply(first, Mod("{\"id\": \"t.b\", \"rounds\": 8}"));
            Assert.That(Entry(second, "t.b"), Is.EqualTo("{\"id\":\"t.b\",\"rounds\":8}"));
        }

        [Test]
        public void Apply_ValeursFusionnees_GardentLeurEmplacementDOrigine()
        {
            JsonValue result = Apply("{\"id\": \"t.d\", \"$op\": \"merge\",\n \"rounds\": 6}");
            JsonValue entry = result.Get("entries")[1];
            Assert.That(entry.Get("rounds").Source, Is.EqualTo("mods/m/x/t.json"));
            Assert.That(entry.Get("rounds").Line, Is.EqualTo(3));
            Assert.That(entry.Get("stats").Source, Is.EqualTo("base/x/t.json"));
        }

        [TestCase("{\"id\": \"t.q\", \"$op\": \"replace\"}", 2, "t.q")]
        [TestCase("{\"id\": \"t.q\", \"$op\": \"merge\"}", 2, "t.q")]
        [TestCase("{\"id\": \"t.q\", \"$op\": \"remove\"}", 2, "t.q")]
        [TestCase("{\"id\": \"t.b\", \"rounds\": 1}", 2, "replace")]
        [TestCase("{\"id\": \"t.b\", \"$op\": \"patch\"}", 2, "patch")]
        [TestCase("{\"id\": \"t.b\", \"$op\": 1}", 2, "$op")]
        [TestCase("{\"id\": \"t.b\", \"$op\": \"remove\", \"rounds\": 1}", 2, "remove")]
        [TestCase("{\"id\": \"t.a\"},\n{\"id\": \"t.a\", \"$op\": \"merge\"}", 3, "t.a")]
        [TestCase("{\"id\": \"T.A\"}", 2, "T.A")]
        [TestCase("{\"rounds\": 1}", 2, "id")]
        [TestCase("{\"id\": \"t.d\", \"$op\": \"merge\", \"stats\": {\"$op\": \"remove\"}}", 2, "$op")]
        public void Apply_ModInvalide_ErreurLocaliseeDansLeMod(string entries, int line, string expected)
        {
            var e = Assert.Throws<JsonDataException>(() => Apply(entries));
            Assert.That(e!.Message, Does.StartWith($"mods/m/x/t.json:{line}:"));
            Assert.That(e.Message, Does.Contain(expected));
        }

        [TestCase("{\"entries\": {}}")]
        [TestCase("{\"entries\": [], \"version\": 2}")]
        [TestCase("[]")]
        public void Apply_RacineDuModInvalide_Erreur(string mod)
        {
            var e = Assert.Throws<JsonDataException>(() => DataLayers.Apply(Parse(Base, "base/x/t.json"), Parse(mod, "mods/m/x/t.json")));
            Assert.That(e!.Message, Does.StartWith("mods/m/x/t.json:1:"));
        }

        [Test]
        public void Apply_PuisRegistre_IndiceEgalAuRangOrdinalQuelQueSoitLOrdre()
        {
            const string mod1 = "{\"id\": \"t.c\", \"rounds\": 3}, {\"id\": \"t.a\", \"rounds\": 1}, {\"id\": \"t.d\", \"$op\": \"merge\", \"rounds\": 4}";
            const string mod2 = "{\"id\": \"t.d\", \"$op\": \"merge\", \"rounds\": 4}, {\"id\": \"t.a\", \"rounds\": 1}, {\"id\": \"t.c\", \"rounds\": 3}";
            string base2 = "{\"version\": 1, \"entries\": [{\"id\": \"t.b\", \"rounds\": 7}, "
                + "{\"id\": \"t.d\", \"rounds\": 5, \"stats\": {\"a\": 1, \"b\": 2}, \"tags\": [1, 2]}]}";
            DataRegistry<int> r1 = DataRegistry<int>.FromDocuments(new[] { Apply(mod1) }, e => e.Get("rounds").AsInt());
            DataRegistry<int> r2 = DataRegistry<int>.FromDocuments(
                new[] { DataLayers.Apply(Parse(base2, "base/x/t.json"), Mod(mod2)) }, e => e.Get("rounds").AsInt());
            string[] expected = { "t.a", "t.b", "t.c", "t.d" };
            foreach (DataRegistry<int> r in new[] { r1, r2 })
            {
                Assert.That(Enumerable.Range(0, r.Count).Select(r.IdAt), Is.EqualTo(expected));
                Assert.That(Enumerable.Range(0, r.Count).Select(i => r[i]), Is.EqualTo(new[] { 1, 7, 3, 4 }));
                Assert.That(r.IndexOf("t.c"), Is.EqualTo(2));
            }
        }
    }
}
