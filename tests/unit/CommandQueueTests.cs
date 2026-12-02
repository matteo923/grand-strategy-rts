// T-S1-05 : tests d'acceptation de la file de commandes, écrits depuis la spécification du ticket :
// CommandQueue triée par (tick, joueur, séquence), quel que soit l'ordre d'arrivée.
using System;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class CommandQueueTests
    {
        private static Command C(long tick, int player, int sequence) => new Command(tick, player, sequence, 1, 0, 0, 0, 0);

        [Test]
        public void TakeTick_ArriveeEnDesordre_RendLeTickTrieParJoueurPuisSequence()
        {
            var queue = new CommandQueue();
            queue.Enqueue(C(0, 2, 0));
            queue.Enqueue(C(1, 0, 0));
            queue.Enqueue(C(0, 1, 5));
            queue.Enqueue(C(0, 1, 2));
            queue.Enqueue(C(0, 0, 9));

            var tick0 = queue.TakeTick(0).ToArray();

            Assert.That(tick0, Is.EqualTo(new[] { C(0, 0, 9), C(0, 1, 2), C(0, 1, 5), C(0, 2, 0) }));
            Assert.That(queue.Count, Is.EqualTo(1));
            Assert.That(queue.TakeTick(1).ToArray(), Is.EqualTo(new[] { C(1, 0, 0) }));
        }

        [Test]
        public void TakeTick_TickSansCommande_RendVide()
        {
            var queue = new CommandQueue();
            queue.Enqueue(C(3, 0, 0));
            Assert.That(queue.TakeTick(0).Length, Is.EqualTo(0));
            Assert.That(queue.TakeTick(1).Length, Is.EqualTo(0));
            Assert.That(queue.Count, Is.EqualTo(1));
        }

        [Test]
        public void Enqueue_MemeCle_Refuse()
        {
            var queue = new CommandQueue();
            queue.Enqueue(C(4, 1, 1));
            Assert.Throws<ArgumentException>(() => queue.Enqueue(new Command(4, 1, 1, 7, 1, 2, 3, 4)));
        }

        [Test]
        public void Enqueue_TickDejaJoue_Refuse()
        {
            var queue = new CommandQueue();
            queue.TakeTick(0);
            queue.TakeTick(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(C(1, 0, 0)));
            Assert.DoesNotThrow(() => queue.Enqueue(C(2, 0, 0)));
        }

        [Test]
        public void TakeTick_CommandeSautee_Leve()
        {
            var queue = new CommandQueue();
            queue.Enqueue(C(1, 0, 0));
            Assert.Throws<InvalidOperationException>(() => queue.TakeTick(2));
        }

        [Test]
        public void Enqueue_DixMilleCommandesInverses_ToutesRenduesDansLOrdre()
        {
            var queue = new CommandQueue(4);
            for (int i = 9_999; i >= 0; i--)
            {
                queue.Enqueue(C(i / 10, i % 10, 0));
            }
            int seen = 0;
            for (long t = 0; t < 1_000; t++)
            {
                var due = queue.TakeTick(t);
                Assert.That(due.Length, Is.EqualTo(10));
                for (int p = 0; p < due.Length; p++)
                {
                    Assert.That(due[p], Is.EqualTo(C(t, p, 0)));
                    seen++;
                }
                queue.Enqueue(C(t + 1_000, 0, 0));
            }
            Assert.That(seen, Is.EqualTo(10_000));
            Assert.That(queue.Count, Is.EqualTo(1_000));
        }
    }
}
