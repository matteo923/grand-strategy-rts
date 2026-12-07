// T-S2-08 : tests d'acceptation du format de carte, écrits depuis la spécification du ticket : fichier .tmap binaire
// avec en-tête JSON, hash de carte. Aller-retour sans perte (même hash, mêmes calques), octets identiques pour la même
// carte, en-tête JSON lisible par le lecteur strict, fichier abîmé ou tronqué refusé ; premier golden (tests/golden/).
using System;
using System.IO;
using System.Text;
using Core.Data;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;

namespace Tests.Unit
{
    [TestFixture]
    public class TacticalMapFileTests
    {
        private static string? _root;
        private static GeneratedMap? _hilly;

        private static string Root()
        {
            if (_root == null)
            {
                var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
                {
                    dir = dir.Parent;
                }
                Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
                _root = dir!.FullName;
            }
            return _root;
        }

        private static RegionProfile Profile(string id)
        {
            string text = File.ReadAllText(Path.Combine(Root(), "data", "base", "map", "region_profiles.json"));
            DataRegistry<RegionProfile> profiles = RegionProfile.Load(new StrictJsonReader(), text, "region_profiles.json");
            return profiles[profiles.IndexOf(id)];
        }

        private static GeneratedMap Hilly() => _hilly ??= MapGenerator.Generate(Profile("region_profile.hilly"), 5);

        private static byte[] Bytes(GeneratedMap map)
        {
            using var stream = new MemoryStream();
            TacticalMapFile.Write(map, stream);
            return stream.ToArray();
        }

        private static GeneratedMap Read(byte[] bytes) => TacticalMapFile.Read(new MemoryStream(bytes));

        private static JsonValue Header(byte[] bytes, out int payloadStart)
        {
            int length = BitConverter.ToInt32(bytes, 4);
            payloadStart = 8 + length;
            return new StrictJsonReader().Parse(new UTF8Encoding(false, true).GetString(bytes, 8, length), "en-tête");
        }

        [Test]
        public void Write_PuisRead_MemeHashMemesCalquesMemesListes()
        {
            GeneratedMap a = Hilly();
            GeneratedMap b = Read(Bytes(a));
            Assert.That(b.ComputeHash(), Is.EqualTo(a.ComputeHash()));
            Assert.That(b.ProfileId, Is.EqualTo(a.ProfileId));
            Assert.That(b.Seed, Is.EqualTo(a.Seed));
            Assert.That(b.Map.Width, Is.EqualTo(a.Map.Width));
            Assert.That(b.Map.Height, Is.EqualTo(a.Map.Height));
            Assert.That(b.Map.Heights.ToArray(), Is.EqualTo(a.Map.Heights.ToArray()));
            Assert.That(b.Map.Grounds.ToArray(), Is.EqualTo(a.Map.Grounds.ToArray()));
            Assert.That(b.Map.Wetness.ToArray(), Is.EqualTo(a.Map.Wetness.ToArray()));
            Assert.That(b.Map.Blockers.ToArray(), Is.EqualTo(a.Map.Blockers.ToArray()));
            Assert.That(b.Woods.ToArray(), Is.EqualTo(a.Woods.ToArray()));
            Assert.That(b.Trees.ToArray(), Is.EqualTo(a.Trees.ToArray()));
            Assert.That(b.Houses.ToArray(), Is.EqualTo(a.Houses.ToArray()));
            Assert.That(b.PointsOfInterest.ToArray(), Is.EqualTo(a.PointsOfInterest.ToArray()));
            Assert.That(b.Spawns.ToArray(), Is.EqualTo(a.Spawns.ToArray()));
            Assert.That(b.Fortifications.ToArray(), Is.EqualTo(a.Fortifications.ToArray()));
        }

        [Test]
        public void Write_MemeCarte_OctetsIdentiques()
        {
            GeneratedMap regenerated = MapGenerator.Generate(Profile("region_profile.hilly"), 5);
            Assert.That(Bytes(regenerated), Is.EqualTo(Bytes(Hilly())));
            Assert.That(Bytes(Read(Bytes(Hilly()))), Is.EqualTo(Bytes(Hilly())), "relu puis réécrit");
        }

        [Test]
        public void Write_EnTete_SignatureEtJsonStrictDecrivantLaCarte()
        {
            byte[] bytes = Bytes(Hilly());
            Assert.That(Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("TMAP"));
            JsonValue h = Header(bytes, out int payloadStart);
            Assert.That(h.Get("format").AsString(), Is.EqualTo("tmap"));
            Assert.That(h.Get("version").AsInt(), Is.EqualTo(TacticalMapFile.FormatVersion));
            Assert.That(h.Get("width").AsInt(), Is.EqualTo(512));
            Assert.That(h.Get("height").AsInt(), Is.EqualTo(512));
            Assert.That(h.Get("profile").AsString(), Is.EqualTo("region_profile.hilly"));
            Assert.That(h.Get("seed").AsString(), Is.EqualTo("5"));
            Assert.That(h.Get("map_hash").AsString(), Is.EqualTo(Hilly().ComputeHash().ToString("x16")));
            Assert.That(h.Get("layers").Count, Is.EqualTo(5));
            Assert.That(h.Get("lists").Count, Is.EqualTo(5));
            Assert.That(h.Get("payload_bytes").AsLong(), Is.EqualTo(bytes.Length - payloadStart));
        }

        [Test]
        public void Write_GraineSur64Bits_RelueSansPerte()
        {
            GeneratedMap big = MapGenerator.Generate(Profile("region_profile.plain"), ulong.MaxValue);
            byte[] bytes = Bytes(big);
            Assert.That(Header(bytes, out _).Get("seed").AsString(), Is.EqualTo("18446744073709551615"));
            Assert.That(Read(bytes).Seed, Is.EqualTo(ulong.MaxValue));
        }

        [Test]
        public void Read_OctetDuBlocModifie_RefuseHashDifferent()
        {
            byte[] bytes = Bytes(Hilly());
            Header(bytes, out int payloadStart);
            bytes[payloadStart + 1000] ^= 0x01; // une hauteur change
            var e = Assert.Throws<InvalidDataException>(() => Read(bytes));
            Assert.That(e!.Message, Does.Contain("hash"));
        }

        [Test]
        public void Read_SolInconnu_Refuse()
        {
            byte[] bytes = Bytes(Hilly());
            Header(bytes, out int payloadStart);
            bytes[payloadStart + 4 * 512 * 512 + 7] = 200; // calque des sols, juste après les hauteurs
            Assert.Throws<InvalidDataException>(() => Read(bytes));
        }

        [Test]
        public void Read_Tronque_Refuse()
        {
            byte[] bytes = Bytes(Hilly());
            foreach (int keep in new[] { 0, 3, 6, 20, bytes.Length / 2, bytes.Length - 1 })
            {
                Assert.Throws<InvalidDataException>(() => Read(bytes.AsSpan(0, keep).ToArray()), $"{keep} octets gardés");
            }
        }

        [Test]
        public void Read_OctetEnTrop_Refuse()
        {
            byte[] bytes = Bytes(Hilly());
            Array.Resize(ref bytes, bytes.Length + 1);
            Assert.Throws<InvalidDataException>(() => Read(bytes));
        }

        [Test]
        public void Read_SignatureOuVersionInconnue_Refuse()
        {
            byte[] bytes = Bytes(Hilly());
            byte[] magic = (byte[])bytes.Clone();
            magic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => Read(magic));

            string header = Encoding.UTF8.GetString(bytes, 8, BitConverter.ToInt32(bytes, 4));
            string other = header.Replace($"\"version\": {TacticalMapFile.FormatVersion},", "\"version\": 99,");
            Assert.That(other, Is.Not.EqualTo(header), "champ version introuvable dans l'en-tête");
            var e = Assert.Throws<InvalidDataException>(() => Read(WithHeader(bytes, other)));
            Assert.That(e!.Message, Does.Contain("version"));
        }

        [Test]
        public void Read_EnTeteJsonInvalide_Refuse()
        {
            byte[] bytes = Bytes(Hilly());
            Assert.Throws<InvalidDataException>(() => Read(WithHeader(bytes, "{\"format\": \"tmap\",")));
        }

        private static byte[] WithHeader(byte[] bytes, string header)
        {
            int length = BitConverter.ToInt32(bytes, 4);
            byte[] json = Encoding.UTF8.GetBytes(header);
            using var stream = new MemoryStream();
            stream.Write(bytes, 0, 4);
            stream.Write(BitConverter.GetBytes(json.Length), 0, 4);
            stream.Write(json, 0, json.Length);
            stream.Write(bytes, 8 + length, bytes.Length - 8 - length);
            return stream.ToArray();
        }

        /// <summary>
        /// Premier golden (T-S2-08) : hash de carte des 4 profils pour les graines 0 et 1. Un écart veut dire que le
        /// générateur, ses données ou le hash ont changé : à expliquer dans la PR avant de régénérer (tests/golden/README.md).
        /// </summary>
        [Test]
        public void ComputeHash_ProfilsEtGrainesDuGolden_HashesInchanges()
        {
            string path = Path.Combine(Root(), "tests", "golden", "map_hashes.json");
            JsonValue golden = new StrictJsonReader().Parse(File.ReadAllText(path), "map_hashes.json").Get("maps");
            Assert.That(golden.Count, Is.EqualTo(8));
            for (int i = 0; i < golden.Count; i++)
            {
                JsonValue entry = golden[i];
                string id = entry.Get("profile").AsString();
                ulong seed = ulong.Parse(entry.Get("seed").AsString(), System.Globalization.CultureInfo.InvariantCulture);
                string actual = MapGenerator.Generate(Profile(id), seed).ComputeHash().ToString("x16");
                Assert.That(actual, Is.EqualTo(entry.Get("map_hash").AsString()), $"{id}, graine {seed}");
            }
        }
    }
}
