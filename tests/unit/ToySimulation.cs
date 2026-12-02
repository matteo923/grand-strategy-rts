// T-S1-05 : petite simulation de test qui implémente ISimulation. N entités sur une droite, un pas aléatoire
// par tick (flux PCG32 « deplacement ») ; commande de type 1 = déplacer l'entité A de B.
using System;
using System.Buffers.Binary;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Tests.Unit
{
    internal sealed class ToySimulation : ISimulation
    {
        public const int MoveCommand = 1;

        private readonly long[] _positions;
        private readonly Pcg32 _rng;
        private readonly StateHasher _hasher = new StateHasher();
        private long _tick;

        public ToySimulation(ulong seed, int entities)
        {
            _positions = new long[entities];
            _rng = Pcg32.ForStream(seed, "deplacement");
        }

        public long CurrentTick => _tick;

        public void Tick(ReadOnlySpan<Command> commands)
        {
            foreach (var c in commands)
            {
                if (c.Type == MoveCommand)
                {
                    _positions[c.A] += c.B;
                }
            }
            for (int i = 0; i < _positions.Length; i++)
            {
                _positions[i] += _rng.NextInt(-1, 2);
            }
            _tick++;
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(_tick);
            foreach (long p in _positions)
            {
                _hasher.Write(p);
            }
            var s = _rng.Save();
            _hasher.Write(s.State);
            _hasher.Write(s.Increment);
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var s = _rng.Save();
            WriteLong(output, _tick);
            WriteLong(output, (long)s.State);
            WriteLong(output, (long)s.Increment);
            foreach (long p in _positions)
            {
                WriteLong(output, p);
            }
        }

        public void Load(Stream input)
        {
            _tick = ReadLong(input);
            ulong state = (ulong)ReadLong(input);
            ulong increment = (ulong)ReadLong(input);
            _rng.Restore(new Pcg32State(state, increment));
            for (int i = 0; i < _positions.Length; i++)
            {
                _positions[i] = ReadLong(input);
            }
        }

        private static void WriteLong(Stream s, long v)
        {
            Span<byte> b = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(b, v);
            s.Write(b);
        }

        private static long ReadLong(Stream s)
        {
            Span<byte> b = stackalloc byte[8];
            s.ReadExactly(b);
            return BinaryPrimitives.ReadInt64LittleEndian(b);
        }
    }
}
