// T-S1-05 : propriétés de la boucle : l'ordre de la file ne dépend pas de l'ordre d'arrivée, et le nombre de
// ticks joués à pas fixe ne dépend pas du découpage du temps écoulé (sans plafond atteint).
using System;
using System.IO;
using Core.Sim;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class SimRunnerPropertyTests
    {
        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool CommandQueue_OrdreDArrivee_SansEffet(byte[] keys)
        {
            keys = keys ?? Array.Empty<byte>();
            var a = new CommandQueue();
            var b = new CommandQueue();
            var inA = new bool[256];
            var inB = new bool[256];
            for (int i = 0; i < keys.Length; i++)
            {
                Add(a, inA, keys[i]);
                Add(b, inB, keys[keys.Length - 1 - i]);
            }
            for (long t = 0; t < 4; t++)
            {
                if (!a.TakeTick(t).SequenceEqual(b.TakeTick(t)))
                {
                    return false;
                }
            }
            return a.Count == 0 && b.Count == 0;
        }

        // Clé = (tick, joueur, séquence) tirée des bits de k ; les doublons sont écartés avant l'insertion.
        private static void Add(CommandQueue queue, bool[] seen, byte k)
        {
            if (!seen[k])
            {
                seen[k] = true;
                queue.Enqueue(new Command(k >> 6, (k >> 3) & 7, k & 7, 1, k, 0, 0, 0));
            }
        }

        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool Advance_DecoupageQuelconque_MemeNombreDeTicks(ushort[] slices, byte ratePlusOne)
        {
            slices = slices ?? Array.Empty<ushort>();
            int rate = ratePlusOne % 60 + 1;
            var runner = new SimRunner(new CountingSimulation(), new CommandQueue(), rate);
            long total = 0, ticks = 0;
            foreach (ushort s in slices)
            {
                total += s;
                ticks += runner.Advance(s, int.MaxValue);
            }
            return ticks == total * rate / 1_000_000 && runner.Simulation.CurrentTick == ticks;
        }

        private sealed class CountingSimulation : ISimulation
        {
            public long CurrentTick { get; private set; }
            public void Tick(ReadOnlySpan<Command> commands) => CurrentTick++;
            public ulong Hash() => (ulong)CurrentTick;
            public void Save(Stream output) { }
            public void Load(Stream input) { }
        }
    }
}
