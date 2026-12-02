// T-S1-06 : tests d'acceptation des snapshots, écrits depuis la spécification du ticket
// (lecteur et écrivain binaires versionnés, chaîne de migrations, écriture explicite champ par champ).
using System;
using System.IO;
using Core.Math;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class SnapshotTests
    {
        [Test]
        public void WriteRead_TousLesTypes_AllerRetourExact()
        {
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 3);
            w.WriteByte(200);
            w.WriteBool(true);
            w.WriteBool(false);
            w.WriteInt32(int.MinValue);
            w.WriteUInt32(uint.MaxValue);
            w.WriteInt64(long.MinValue + 1);
            w.WriteUInt64(0xFEDCBA9876543210UL);
            w.WriteFix(Fix.FromRaw(-123456789012L));
            w.WriteString("");
            w.WriteString("Été 1944 : « Overlord » 中");
            w.WritePcg32(new Pcg32State(42, 55));
            w.WriteCount(3);
            w.WriteByte(1);
            w.WriteByte(2);
            w.WriteByte(3);
            w.Complete();

            stream.Position = 0;
            var r = new SnapshotReader(stream);
            Assert.That(r.Version, Is.EqualTo(3));
            Assert.That(r.ReadByte(), Is.EqualTo(200));
            Assert.That(r.ReadBool(), Is.True);
            Assert.That(r.ReadBool(), Is.False);
            Assert.That(r.ReadInt32(), Is.EqualTo(int.MinValue));
            Assert.That(r.ReadUInt32(), Is.EqualTo(uint.MaxValue));
            Assert.That(r.ReadInt64(), Is.EqualTo(long.MinValue + 1));
            Assert.That(r.ReadUInt64(), Is.EqualTo(0xFEDCBA9876543210UL));
            Assert.That(r.ReadFix(), Is.EqualTo(Fix.FromRaw(-123456789012L)));
            Assert.That(r.ReadString(), Is.EqualTo(""));
            Assert.That(r.ReadString(), Is.EqualTo("Été 1944 : « Overlord » 中"));
            Assert.That(r.ReadPcg32(), Is.EqualTo(new Pcg32State(42, 55)));
            Assert.That(r.ReadCount(1), Is.EqualTo(3));
            Assert.That(new[] { r.ReadByte(), r.ReadByte(), r.ReadByte() }, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.DoesNotThrow(() => r.ReadEnd());
        }

        [Test]
        public void Format_OctetsFiges_LittleEndianEtSommeXxHash64()
        {
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 7);
            w.WriteInt32(0x01020304);
            w.WriteBool(true);
            w.Complete();
            byte[] bytes = stream.ToArray();

            byte[] body =
            {
                (byte)'G', (byte)'S', (byte)'R', (byte)'S', // signature
                1, 0, 0, 0,                                 // format du conteneur
                7, 0, 0, 0,                                 // version de la simulation
                4, 3, 2, 1,                                 // int little-endian
                1,                                          // bool
            };
            Assert.That(bytes.Length, Is.EqualTo(body.Length + 8));
            Assert.That(new ArraySegment<byte>(bytes, 0, body.Length), Is.EqualTo(body));
            ulong checksum = BitConverter.ToUInt64(bytes, body.Length);
            Assert.That(BitConverter.IsLittleEndian, Is.True);
            Assert.That(checksum, Is.EqualTo(XxHash64.Hash(body, 0)));
            Assert.That(SnapshotWriter.FormatVersion, Is.EqualTo(1));
        }

        [Test]
        public void Read_FichiersAbimes_InvalidDataException()
        {
            byte[] good = Sample();
            Assert.That(() => Open(good), Throws.Nothing);

            byte[] magic = (byte[])good.Clone();
            magic[0] = (byte)'X';
            Assert.That(() => Open(magic), Throws.TypeOf<InvalidDataException>(), "signature");

            byte[] format = (byte[])good.Clone();
            format[4] = 2;
            Assert.That(() => Open(format), Throws.TypeOf<InvalidDataException>(), "format du conteneur");

            for (int cut = 0; cut < good.Length; cut++)
            {
                byte[] shortened = new byte[cut];
                Array.Copy(good, shortened, cut);
                Assert.That(() => ReadSample(shortened), Throws.TypeOf<InvalidDataException>(), $"tronqué à {cut}");
            }

            for (int i = 12; i < good.Length; i++)
            {
                byte[] flipped = (byte[])good.Clone();
                flipped[i] ^= 0x10;
                Assert.That(() => ReadSample(flipped), Throws.TypeOf<InvalidDataException>(), $"octet {i} altéré");
            }

            byte[] longer = new byte[good.Length + 1];
            Array.Copy(good, longer, good.Length);
            Assert.That(() => ReadSample(longer), Throws.TypeOf<InvalidDataException>(), "octets en trop");
        }

        [Test]
        public void ReadEnd_ChampsNonLus_InvalidDataException()
        {
            var stream = new MemoryStream(Sample());
            var r = new SnapshotReader(stream);
            r.ReadInt64();
            Assert.That(() => r.ReadEnd(), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void ReadBool_OctetAutreQueZeroOuUn_InvalidDataException()
        {
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 1);
            w.WriteByte(2);
            w.Complete();
            stream.Position = 0;
            Assert.That(() => new SnapshotReader(stream).ReadBool(), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void ReadCount_NegatifOuPlusGrandQueLeFichier_InvalidDataException()
        {
            foreach (int count in new[] { -1, int.MaxValue, 100 })
            {
                var stream = new MemoryStream();
                var w = new SnapshotWriter(stream, 1);
                w.WriteInt32(count);
                w.Complete();
                stream.Position = 0;
                var r = new SnapshotReader(stream);
                Assert.That(() => r.ReadCount(8), Throws.TypeOf<InvalidDataException>(), $"nombre {count}");
            }
            var s = new MemoryStream();
            var sw = new SnapshotWriter(s, 1);
            sw.WriteInt32(int.MaxValue);
            sw.Complete();
            s.Position = 0;
            Assert.That(() => new SnapshotReader(s).ReadString(), Throws.TypeOf<InvalidDataException>(), "chaîne géante");
        }

        [Test]
        public void Writer_ApresComplete_Refuse()
        {
            var w = new SnapshotWriter(new MemoryStream(), 1);
            w.Complete();
            Assert.Throws<InvalidOperationException>(() => w.WriteInt32(1));
            Assert.Throws<InvalidOperationException>(() => w.Complete());
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnapshotWriter(new MemoryStream(), 0));
            Assert.Throws<ArgumentNullException>(() => new SnapshotWriter(new MemoryStream(), 1).WriteString(null));
        }

        // Chaîne de migrations : v1 (x int) → v2 (x long, nom) → v3 (nom, x long, drapeau).
        [Test]
        public void Migrator_VersionAncienne_MigrationsEnchaineesDansLOrdre()
        {
            var migrator = new SnapshotMigrator(3, new V2To3(), new V1To2());
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 1);
            w.WriteInt32(-17);
            w.Complete();
            stream.Position = 0;

            SnapshotReader r = migrator.Open(stream);
            Assert.That(r.Version, Is.EqualTo(3));
            Assert.That(r.ReadString(), Is.EqualTo("sans_nom"));
            Assert.That(r.ReadInt64(), Is.EqualTo(-17L));
            Assert.That(r.ReadBool(), Is.False);
            Assert.DoesNotThrow(() => r.ReadEnd());
        }

        [Test]
        public void Migrator_VersionCourante_AucuneMigration()
        {
            var migrator = new SnapshotMigrator(2, new V1To2());
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 2);
            w.WriteInt64(5);
            w.WriteString("a");
            w.Complete();
            stream.Position = 0;
            SnapshotReader r = migrator.Open(stream);
            Assert.That(r.Version, Is.EqualTo(2));
            Assert.That(r.ReadInt64(), Is.EqualTo(5));
            Assert.That(r.ReadString(), Is.EqualTo("a"));
            r.ReadEnd();
        }

        [Test]
        public void Migrator_VersionFutureOuMigrationManquante_InvalidDataException()
        {
            Assert.That(() => new SnapshotMigrator(2, new V1To2()).Open(Versioned(3)),
                Throws.TypeOf<InvalidDataException>(), "version future");
            Assert.That(() => new SnapshotMigrator(3, new V2To3()).Open(Versioned(1)),
                Throws.TypeOf<InvalidDataException>(), "pas de migration 1 → 2");
        }

        [Test]
        public void Migrator_ChaineMalFormee_ArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new SnapshotMigrator(3, new V1To2(), new V1To2()), "doublon");
            Assert.Throws<ArgumentException>(() => new SnapshotMigrator(2, new V2To3()), "au-delà de la version courante");
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnapshotMigrator(0));
        }

        [Test]
        public void Migrator_MigrationQuiOublieUnChamp_InvalidDataException()
        {
            var migrator = new SnapshotMigrator(2, new Lazy1To2());
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 1);
            w.WriteInt32(1);
            w.WriteInt32(2);
            w.Complete();
            stream.Position = 0;
            Assert.That(() => migrator.Open(stream), Throws.TypeOf<InvalidDataException>());
        }

        [Test]
        public void ToySimulation_SaveLoad_SnapshotVersionneEtMemeHash()
        {
            var first = new ToySimulation(11, 32);
            new SimRunner(first, new CommandQueue(), 20).RunUntil(37);
            var snapshot = new MemoryStream();
            first.Save(snapshot);
            byte[] bytes = snapshot.ToArray();
            Assert.That(new ArraySegment<byte>(bytes, 0, 4), Is.EqualTo(new[] { (byte)'G', (byte)'S', (byte)'R', (byte)'S' }));

            var second = new ToySimulation(0, 32);
            second.Load(new MemoryStream(bytes));
            Assert.That(second.CurrentTick, Is.EqualTo(37));
            Assert.That(second.Hash(), Is.EqualTo(first.Hash()));

            bytes[20] ^= 1;
            Assert.That(() => new ToySimulation(0, 32).Load(new MemoryStream(bytes)), Throws.TypeOf<InvalidDataException>());
        }

        private static byte[] Sample()
        {
            var stream = new MemoryStream();
            var w = new SnapshotWriter(stream, 4);
            w.WriteInt64(123456789);
            w.WriteString("unit.ger.panzer_iv_f2");
            w.WriteFix(Fix.One);
            w.Complete();
            return stream.ToArray();
        }

        private static void Open(byte[] bytes) => new SnapshotReader(new MemoryStream(bytes));

        private static void ReadSample(byte[] bytes)
        {
            var r = new SnapshotReader(new MemoryStream(bytes));
            r.ReadInt64();
            r.ReadString();
            r.ReadFix();
            r.ReadEnd();
        }

        private static Stream Versioned(int version)
        {
            var stream = new MemoryStream();
            new SnapshotWriter(stream, version).Complete();
            stream.Position = 0;
            return stream;
        }

        private sealed class V1To2 : ISnapshotMigration
        {
            public int FromVersion => 1;

            public void Migrate(SnapshotReader source, SnapshotWriter target)
            {
                target.WriteInt64(source.ReadInt32());
                target.WriteString("sans_nom");
            }
        }

        private sealed class V2To3 : ISnapshotMigration
        {
            public int FromVersion => 2;

            public void Migrate(SnapshotReader source, SnapshotWriter target)
            {
                long x = source.ReadInt64();
                target.WriteString(source.ReadString());
                target.WriteInt64(x);
                target.WriteBool(false);
            }
        }

        private sealed class Lazy1To2 : ISnapshotMigration
        {
            public int FromVersion => 1;

            public void Migrate(SnapshotReader source, SnapshotWriter target) => target.WriteInt32(source.ReadInt32());
        }
    }
}
