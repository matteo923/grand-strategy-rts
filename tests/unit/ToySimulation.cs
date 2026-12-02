// T-S1-05 : petite simulation de test qui implémente ISimulation. N entités sur une droite, un pas aléatoire
// par tick (flux PCG32 « deplacement ») ; commande de type 1 = déplacer l'entité A de B.
using System;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Tests.Unit
{
    internal sealed class ToySimulation : ISimulation
    {
        public const int MoveCommand = 1;

        // T-S1-06 : format du snapshot, version 1, sans migration.
        public const int SnapshotVersion = 1;

        private static readonly SnapshotMigrator Migrations = new SnapshotMigrator(SnapshotVersion);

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
            var w = new SnapshotWriter(output, SnapshotVersion);
            w.WriteInt64(_tick);
            w.WritePcg32(_rng.Save());
            w.WriteCount(_positions.Length);
            foreach (long p in _positions)
            {
                w.WriteInt64(p);
            }
            w.Complete();
        }

        public void Load(Stream input)
        {
            SnapshotReader r = Migrations.Open(input);
            long tick = r.ReadInt64();
            Pcg32State rng = r.ReadPcg32();
            if (r.ReadCount(8) != _positions.Length)
            {
                throw new InvalidDataException("nombre d'entités différent");
            }
            for (int i = 0; i < _positions.Length; i++)
            {
                _positions[i] = r.ReadInt64();
            }
            r.ReadEnd();
            _tick = tick;
            _rng.Restore(rng);
        }
    }
}
