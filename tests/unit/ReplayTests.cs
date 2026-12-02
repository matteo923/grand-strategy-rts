// T-S1-05 : tests d'acceptation du replay, écrits depuis la spécification du ticket et du sprint : en-tête
// (version, hash des données, graine), commandes, points de contrôle de hash ; replay d'un million de ticks validé.
using System;
using System.IO;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class ReplayTests
    {
        private const int Version = 3;
        private const ulong DataHash = 0xDA7A_0000_0000_0001UL;

        // Enregistre une partie de la simulation jouet avec une commande tous les 37 ticks.
        private static Replay Record(ulong seed, long ticks, int interval)
        {
            var sim = new ToySimulation(seed, 16);
            var queue = new CommandQueue();
            for (long t = 5; t < ticks; t += 37)
            {
                queue.Enqueue(new Command(t, (int)(t % 3), 0, ToySimulation.MoveCommand, t % 16, t % 11 - 5, 0, 0));
            }
            var replay = new Replay(new ReplayHeader(Version, DataHash, seed, interval));
            var runner = new SimRunner(sim, queue, 20);
            runner.StartRecording(replay);
            runner.RunUntil(ticks);
            runner.StopRecording();
            return replay;
        }

        private static Replay RoundTrip(Replay replay)
        {
            var stream = new MemoryStream();
            replay.Write(stream);
            stream.Position = 0;
            return Replay.Read(stream);
        }

        [Test]
        public void Record_PointsDeControleTousLesNTicksEtEnFin()
        {
            var replay = Record(1, 250, 100);
            Assert.That(replay.EndTick, Is.EqualTo(250));
            Assert.That(replay.Checkpoints.ConvertAll(c => c.Tick), Is.EqualTo(new long[] { 100, 200, 250 }));
            Assert.That(replay.Commands.Count, Is.EqualTo(7));
        }

        [Test]
        public void WriteRead_AllerRetour_Identique()
        {
            var replay = Record(9, 1_000, 100);
            var copy = RoundTrip(replay);
            Assert.That(copy.Header, Is.EqualTo(replay.Header));
            Assert.That(copy.EndTick, Is.EqualTo(replay.EndTick));
            Assert.That(copy.Commands, Is.EqualTo(replay.Commands));
            Assert.That(copy.Checkpoints, Is.EqualTo(replay.Checkpoints));
        }

        [Test]
        public void Write_EnTete_FormatLittleEndianFige()
        {
            var stream = new MemoryStream();
            new Replay(new ReplayHeader(Version, DataHash, 0x0102030405060708UL, 100)).Write(stream);
            byte[] b = stream.ToArray();
            Assert.That(b[0..4], Is.EqualTo(new byte[] { (byte)'G', (byte)'S', (byte)'R', (byte)'P' }));
            Assert.That(BitConverter.ToInt32(b, 4), Is.EqualTo(Replay.FormatVersion));
            Assert.That(BitConverter.ToInt32(b, 8), Is.EqualTo(Version));
            Assert.That(BitConverter.ToUInt64(b, 12), Is.EqualTo(DataHash));
            Assert.That(b[20..28], Is.EqualTo(new byte[] { 8, 7, 6, 5, 4, 3, 2, 1 }));
        }

        [Test]
        public void Read_FichierAbime_Refuse()
        {
            var stream = new MemoryStream();
            Record(2, 300, 100).Write(stream);
            byte[] good = stream.ToArray();

            byte[] badMagic = (byte[])good.Clone();
            badMagic[0] = (byte)'X';
            byte[] badFormat = (byte[])good.Clone();
            badFormat[4] = 99;
            byte[] truncated = good[..^3];

            foreach (var bytes in new[] { badMagic, badFormat, truncated })
            {
                Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(bytes)));
            }
        }

        [Test]
        public void Read_CommandesNonTriees_Refuse()
        {
            var replay = new Replay(new ReplayHeader(Version, DataHash, 1, 100));
            replay.Commands.Add(new Command(5, 0, 0, 1, 0, 0, 0, 0));
            replay.Commands.Add(new Command(4, 0, 0, 1, 0, 0, 0, 0));
            replay.EndTick = 10;
            var stream = new MemoryStream();
            replay.Write(stream);
            stream.Position = 0;
            Assert.Throws<InvalidDataException>(() => Replay.Read(stream));
        }

        [Test]
        public void Verify_ReplayIntact_Ok()
        {
            var replay = RoundTrip(Record(5, 2_000, 100));
            var verdict = SimRunner.Verify(replay, new ToySimulation(replay.Header.Seed, 16), Version, DataHash);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok));
            Assert.That(verdict.Tick, Is.EqualTo(2_000));
        }

        [Test]
        public void Verify_CommandeAlteree_DivergenceAuPremierPointDeControleSuivant()
        {
            var replay = Record(5, 2_000, 100);
            int i = replay.Commands.FindIndex(c => c.Tick > 1_000);
            var c = replay.Commands[i];
            replay.Commands[i] = new Command(c.Tick, c.Player, c.Sequence, c.Type, c.A, c.B + 1, c.C, c.D);

            var verdict = SimRunner.Verify(replay, new ToySimulation(5, 16), Version, DataHash);

            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.HashMismatch));
            Assert.That(verdict.Tick, Is.EqualTo((c.Tick / 100 + 1) * 100));
            Assert.That(verdict.Actual, Is.Not.EqualTo(verdict.Expected));
        }

        [Test]
        public void Verify_AutreGraine_Divergence()
        {
            var replay = Record(5, 500, 100);
            var verdict = SimRunner.Verify(replay, new ToySimulation(6, 16), Version, DataHash);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.HashMismatch));
            Assert.That(verdict.Tick, Is.EqualTo(100));
        }

        [Test]
        public void Verify_VersionOuDonneesDifferentes_Refuse()
        {
            var replay = Record(5, 200, 100);
            Assert.That(SimRunner.Verify(replay, new ToySimulation(5, 16), Version + 1, DataHash).Status,
                Is.EqualTo(ReplayStatus.VersionMismatch));
            Assert.That(SimRunner.Verify(replay, new ToySimulation(5, 16), Version, DataHash ^ 1).Status,
                Is.EqualTo(ReplayStatus.DataHashMismatch));
        }

        [Test]
        public void Verify_UnMillionDeTicks_Valide()
        {
            var replay = RoundTrip(Record(11, 1_000_000, 100));
            Assert.That(replay.Checkpoints.Count, Is.EqualTo(10_000));
            var verdict = SimRunner.Verify(replay, new ToySimulation(11, 16), Version, DataHash);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok));
            Assert.That(verdict.Tick, Is.EqualTo(1_000_000));
        }
    }
}
