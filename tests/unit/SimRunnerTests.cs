// T-S1-05 : tests d'acceptation de SimRunner, écrits depuis la spécification du ticket : pas fixe pour Unity
// (temps écoulé en microsecondes, entier), mode le plus rapide possible pour la ligne de commande, et contrat
// d'ISimulation (même graine et mêmes commandes => même hash ; Save puis Load => même hash ensuite).
using System;
using System.IO;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class SimRunnerTests
    {
        private static ulong RunToy(ulong seed, long ticks)
        {
            var sim = new ToySimulation(seed, 64);
            var queue = new CommandQueue();
            queue.Enqueue(new Command(10, 0, 0, ToySimulation.MoveCommand, 3, 100, 0, 0));
            queue.Enqueue(new Command(10, 1, 0, ToySimulation.MoveCommand, 4, -7, 0, 0));
            new SimRunner(sim, queue, 20).RunUntil(ticks);
            return sim.Hash();
        }

        [Test]
        public void RunUntil_CentExecutions_MemeHash()
        {
            ulong reference = RunToy(42, 1_000);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(RunToy(42, 1_000), Is.EqualTo(reference));
            }
            Assert.That(RunToy(43, 1_000), Is.Not.EqualTo(reference));
        }

        [Test]
        public void Step_JoueLesCommandesDuTickCourantSeulement()
        {
            var sim = new ToySimulation(1, 8);
            var witness = new ToySimulation(1, 8);
            var queue = new CommandQueue();
            queue.Enqueue(new Command(1, 0, 0, ToySimulation.MoveCommand, 2, 1_000, 0, 0));
            var runner = new SimRunner(sim, queue, 20);

            runner.Step();
            witness.Tick(ReadOnlySpan<Command>.Empty);
            Assert.That(sim.Hash(), Is.EqualTo(witness.Hash()), "tick 0 : aucune commande");
            runner.Step();
            witness.Tick(ReadOnlySpan<Command>.Empty);
            Assert.That(sim.CurrentTick, Is.EqualTo(2));
            Assert.That(sim.Hash(), Is.Not.EqualTo(witness.Hash()), "tick 1 : commande jouée");
        }

        [Test]
        public void Advance_VingtTicksParSeconde_PasFixe()
        {
            var runner = new SimRunner(new ToySimulation(1, 1), new CommandQueue(), 20);
            Assert.That(runner.Advance(49_999, 100), Is.EqualTo(0));
            Assert.That(runner.Advance(1, 100), Is.EqualTo(1));
            Assert.That(runner.Advance(1_000_000, 100), Is.EqualTo(20));
            Assert.That(runner.Simulation.CurrentTick, Is.EqualTo(21));
        }

        [Test]
        public void Advance_CadenceNonDivisible_AucunTempsPerdu()
        {
            var runner = new SimRunner(new ToySimulation(1, 1), new CommandQueue(), 3);
            int ticks = 0;
            for (int i = 0; i < 1_000; i++)
            {
                ticks += runner.Advance(1_000, 100);
            }
            Assert.That(ticks, Is.EqualTo(3));
        }

        [Test]
        public void Advance_RetardAuDelaDuPlafond_RetardAbandonne()
        {
            var runner = new SimRunner(new ToySimulation(1, 1), new CommandQueue(), 20);
            Assert.That(runner.Advance(10_000_000, 5), Is.EqualTo(5));
            Assert.That(runner.Advance(0, 5), Is.EqualTo(0));
            Assert.That(runner.Advance(50_000, 5), Is.EqualTo(1));
        }

        [Test]
        public void Advance_TempsNegatif_Refuse()
        {
            var runner = new SimRunner(new ToySimulation(1, 1), new CommandQueue(), 20);
            Assert.Throws<ArgumentOutOfRangeException>(() => runner.Advance(-1, 5));
        }

        [Test]
        public void SaveLoad_ATickQuelconque_MemeHashEnsuite()
        {
            ulong straight = RunToy(7, 500);
            foreach (long cut in new long[] { 0, 9, 10, 11, 250, 499 })
            {
                var first = new ToySimulation(7, 64);
                var queue = new CommandQueue();
                queue.Enqueue(new Command(10, 0, 0, ToySimulation.MoveCommand, 3, 100, 0, 0));
                queue.Enqueue(new Command(10, 1, 0, ToySimulation.MoveCommand, 4, -7, 0, 0));
                new SimRunner(first, queue, 20).RunUntil(cut);
                var snapshot = new MemoryStream();
                first.Save(snapshot);
                snapshot.Position = 0;

                var second = new ToySimulation(999, 64);
                second.Load(snapshot);
                new SimRunner(second, queue, 20).RunUntil(500);
                Assert.That(second.Hash(), Is.EqualTo(straight), $"coupure au tick {cut}");
            }
        }

        [Test]
        public void Step_SimulationQuiNAvancePas_Leve()
        {
            var runner = new SimRunner(new StuckSimulation(), new CommandQueue(), 20);
            Assert.Throws<InvalidOperationException>(() => runner.Step());
        }

        private sealed class StuckSimulation : ISimulation
        {
            public long CurrentTick => 0;
            public void Tick(ReadOnlySpan<Command> commands) { }
            public ulong Hash() => 0;
            public void Save(Stream output) { }
            public void Load(Stream input) { }
        }
    }
}
