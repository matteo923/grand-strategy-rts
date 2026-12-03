// T-S1-07 : tests d'acceptation du lecteur JSON, écrits depuis la spécification du ticket et de l'ADR-007
// (un seul lecteur derrière IJsonReader ; JSON strict, clés uniques, nombres convertis en Fix sans flottant,
// erreurs localisées « fichier:ligne:colonne »).
using System;
using System.Linq;
using Core.Data;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class JsonReaderTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();

        private static JsonValue Parse(string text) => Reader.Parse(text, "test.json");

        private static JsonDataException Fails(string text)
            => Assert.Throws<JsonDataException>(() => Parse(text))!;

        [Test]
        public void Parse_TousLesTypes_ArbreFidele()
        {
            JsonValue v = Parse("{\"a\": [1, -2.5, true, false, null, \"x\"], \"b\": {}, \"c\": []}");
            Assert.That(v.Kind, Is.EqualTo(JsonKind.Object));
            Assert.That(v.Count, Is.EqualTo(3));
            Assert.That(v.NameAt(0), Is.EqualTo("a"));
            Assert.That(v.NameAt(2), Is.EqualTo("c"));
            JsonValue a = v.Get("a");
            Assert.That(a.Kind, Is.EqualTo(JsonKind.Array));
            Assert.That(a.Count, Is.EqualTo(6));
            Assert.That(a[0].AsInt(), Is.EqualTo(1));
            Assert.That(a[1].AsFix(), Is.EqualTo(Fix.FromRatio(-5, 2)));
            Assert.That(a[1].NumberText, Is.EqualTo("-2.5"));
            Assert.That(a[2].AsBool(), Is.True);
            Assert.That(a[3].AsBool(), Is.False);
            Assert.That(a[4].Kind, Is.EqualTo(JsonKind.Null));
            Assert.That(a[5].AsString(), Is.EqualTo("x"));
            Assert.That(v.Get("b").Count, Is.EqualTo(0));
            Assert.That(v.ValueAt(2).Kind, Is.EqualTo(JsonKind.Array));
            Assert.That(v.TryGet("absent", out _), Is.False);
        }

        [Test]
        public void Parse_MembresDansLOrdreDuFichier()
        {
            JsonValue v = Parse("{\"z\": 1, \"a\": 2, \"m\": 3}");
            Assert.That(Enumerable.Range(0, v.Count).Select(v.NameAt), Is.EqualTo(new[] { "z", "a", "m" }));
            Assert.That(v.Get("m").AsInt(), Is.EqualTo(3));
        }

        [Test]
        public void Parse_Echappements_Decodes()
        {
            JsonValue v = Parse("\"\\\"\\\\\\/\\b\\f\\n\\r\\t\\u00e9\\ud83d\\ude00 Été\"");
            Assert.That(v.AsString(), Is.EqualTo("\"\\/\b\f\n\r\t\u00e9\ud83d\ude00 Été"));
        }

        [Test]
        public void Parse_ValeurImbriquee_LigneEtColonne()
        {
            JsonValue v = Parse("{\n  \"a\": {\n    \"b\":   42\n  }\n}");
            JsonValue b = v.Get("a").Get("b");
            Assert.That(b.Source, Is.EqualTo("test.json"));
            Assert.That(b.Line, Is.EqualTo(3));
            Assert.That(b.Column, Is.EqualTo(12));
            Assert.That(v.Line, Is.EqualTo(1));
            Assert.That(v.Column, Is.EqualTo(1));
        }

        [TestCase("", 1, 1)]
        [TestCase("   ", 1, 4)]
        [TestCase("[1, 2,]", 1, 7)]
        [TestCase("{\"a\": 1,}", 1, 9)]
        [TestCase("{\"a\": 1 // commentaire\n}", 1, 9)]
        [TestCase("/* c */ 1", 1, 1)]
        [TestCase("{'a': 1}", 1, 2)]
        [TestCase("{a: 1}", 1, 2)]
        [TestCase("NaN", 1, 1)]
        [TestCase("Infinity", 1, 1)]
        [TestCase("-", 1, 1)]
        [TestCase("01", 1, 1)]
        [TestCase("1.", 1, 1)]
        [TestCase(".5", 1, 1)]
        [TestCase("+1", 1, 1)]
        [TestCase("1e", 1, 1)]
        [TestCase("0x10", 1, 2)]
        [TestCase("tru", 1, 1)]
        [TestCase("\"abc", 1, 1)]
        [TestCase("\"a\tb\"", 1, 3)]
        [TestCase("\"\\x\"", 1, 2)]
        [TestCase("\"\\u12G4\"", 1, 2)]
        [TestCase("[1]\n[2]", 2, 1)]
        [TestCase("{\"a\" 1}", 1, 6)]
        [TestCase("[1 2]", 1, 4)]
        [TestCase("\uFEFF{}", 1, 1)]
        public void Parse_JsonNonStrict_ErreurLocalisee(string text, int line, int column)
        {
            JsonDataException e = Fails(text);
            Assert.That(e.Source, Is.EqualTo("test.json"));
            Assert.That((e.Line, e.Column), Is.EqualTo((line, column)), e.Message);
            Assert.That(e.Message, Does.StartWith($"test.json:{line}:{column}: "));
        }

        [Test]
        public void Parse_CleDupliquee_RefuseeALaSecondeOccurrence()
        {
            JsonDataException e = Fails("{\n \"a\": 1,\n \"b\": 2,\n \"a\": 3\n}");
            Assert.That((e.Line, e.Column), Is.EqualTo((4, 2)));
            Assert.That(e.Message, Does.Contain("« a »"));
        }

        [Test]
        public void Parse_ImbricationProfonde_ErreurSansDebordementDePile()
        {
            string text = new string('[', 100000) + new string(']', 100000);
            Assert.That(Fails(text).Message, Does.Contain("imbrication"));
        }

        [Test]
        public void Parse_ImbricationRaisonnable_Acceptee()
        {
            string text = new string('[', 64) + new string(']', 64);
            Assert.That(Parse(text).Kind, Is.EqualTo(JsonKind.Array));
        }

        [Test]
        public void Accesseurs_MauvaisType_ErreurALEmplacementDeLaValeur()
        {
            JsonValue v = Parse("{\n  \"a\": \"texte\"\n}");
            JsonDataException e = Assert.Throws<JsonDataException>(() => v.Get("a").AsInt())!;
            Assert.That((e.Line, e.Column), Is.EqualTo((2, 8)));
            Assert.Throws<JsonDataException>(() => v.AsString());
            Assert.Throws<JsonDataException>(() => v.Get("a").AsBool());
            Assert.Throws<JsonDataException>(() => v.Get("a").Get("x"));
            Assert.Throws<JsonDataException>(() => _ = v[0]);
        }

        [Test]
        public void Get_CleAbsente_ErreurALEmplacementDeLObjet()
        {
            JsonValue v = Parse("[\n {\"a\": 1}\n]");
            JsonDataException e = Assert.Throws<JsonDataException>(() => v[0].Get("b"))!;
            Assert.That((e.Line, e.Column), Is.EqualTo((2, 2)));
            Assert.That(e.Message, Does.Contain("« b »"));
        }

        [TestCase("2147483647", 2147483647)]
        [TestCase("-2147483648", -2147483648)]
        [TestCase("0", 0)]
        [TestCase("-0", 0)]
        public void AsInt_EntierValide_Valeur(string text, int expected)
        {
            Assert.That(Parse(text).AsInt(), Is.EqualTo(expected));
        }

        [TestCase("2147483648")]
        [TestCase("-2147483649")]
        [TestCase("1.0")]
        [TestCase("1e3")]
        public void AsInt_HorsBornesOuNonEntier_Erreur(string text)
        {
            Assert.Throws<JsonDataException>(() => Parse(text).AsInt());
        }

        [Test]
        public void AsLong_Bornes()
        {
            Assert.That(Parse("-9223372036854775808").AsLong(), Is.EqualTo(long.MinValue));
            Assert.That(Parse("9223372036854775807").AsLong(), Is.EqualTo(long.MaxValue));
            Assert.Throws<JsonDataException>(() => Parse("9223372036854775808").AsLong());
            Assert.Throws<JsonDataException>(() => Parse("-9223372036854775809").AsLong());
        }

        // Valeur attendue : Raw = round(valeur x 2^32), moitié loin de zéro (comme Fix * et /).
        [TestCase("1.5", 6442450944L)]
        [TestCase("-0.25", -1073741824L)]
        [TestCase("0.1", 429496730L)]
        [TestCase("-0.1", -429496730L)]
        [TestCase("1e2", 429496729600L)]
        [TestCase("2.5E-1", 1073741824L)]
        [TestCase("12345e-3", 53021371269L)]
        [TestCase("0.00000000011641532182693481445312", 0L)]
        [TestCase("0.000000000116415321826934814453125", 1L)]
        [TestCase("-0.000000000116415321826934814453125", -1L)]
        [TestCase("1e-400", 0L)]
        [TestCase("0e999999999999", 0L)]
        [TestCase("-2147483648", long.MinValue)]
        [TestCase("2147483647.99999999976716935634613037109375", long.MaxValue)]
        [TestCase("0.5e0", 2147483648L)]
        [TestCase("-0", 0L)]
        public void AsFix_Decimal_ArrondiExactSansFlottant(string text, long raw)
        {
            Assert.That(Parse(text).AsFix().Raw, Is.EqualTo(raw));
        }

        [TestCase("2147483648")]
        [TestCase("-2147483648.0000000002")]
        [TestCase("2147483647.9999999999")]
        [TestCase("1e10")]
        [TestCase("1e99999999999999999999")]
        public void AsFix_HorsPlage_Erreur(string text)
        {
            Assert.Throws<JsonDataException>(() => Parse(text).AsFix());
        }

        [Test]
        public void IJsonReader_UneSeuleImplementationDansLaSimulation()
        {
            var implementations = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name is string n && (n.StartsWith("Core.") || n.StartsWith("Sim.")
                    || n.StartsWith("AI.") || n == "Net" || n == "Mod.API"))
                .SelectMany(a => a.GetTypes())
                .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IJsonReader).IsAssignableFrom(t))
                .ToArray();
            Assert.That(implementations, Is.EqualTo(new[] { typeof(StrictJsonReader) }));
        }
    }
}
