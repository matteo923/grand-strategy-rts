using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Core.Math;
using Core.Sim;

namespace Tools.Headless
{
    /// <summary>
    /// Simulation jouet du sprint S1 (T-S1-11, T-S1-12) : N entités sur un tore de <see cref="WorldSize"/> cases de
    /// côté bougent et tirent au hasard. Les entités sont découpées en partitions fixes de <see cref="PartitionSize"/>
    /// indices, chacune avec ses flux PCG32 <c>deplacement.k</c> et <c>tir.k</c> ; un tick : (1) commandes ;
    /// (2) par partition, pas aléatoire de -1, 0 ou +1 case sur chaque axe ; (3) par partition, une chance sur
    /// <see cref="FireOneIn"/> de viser une entité tirée au sort, retenue si elle est à <see cref="Range"/> cases au
    /// plus (positions de l'étape 2) ; (4) dans l'ordre des indices des tireurs, la cible perd un point de vie et, à 0,
    /// réapparaît ailleurs (flux <c>apparition</c>) avec <see cref="MaxHealth"/> points. Les étapes 2 et 3 n'écrivent
    /// que dans leur partition et ne lisent que l'état figé : elles peuvent tourner en parallèle (<c>threads</c>),
    /// le résultat ne dépend pas du nombre de threads (ch. 3 : partitions disjointes, appliquées dans un ordre fixe).
    /// Commande <see cref="TeleportCommand"/> : entité A en (B, C) ; une commande hors bornes est ignorée. Entiers
    /// seulement, tableaux par indice, aucune allocation dans <see cref="Tick"/> en séquentiel. Ces constantes sont
    /// des paramètres techniques d'un banc de déterminisme, pas des valeurs de jeu (aucune ne vient de l'histoire ni
    /// n'atteint le joueur).
    /// </summary>
    public sealed class ToyWorld : ISimulation
    {
        /// <summary>Version de la simulation : en-tête de replay et format du snapshot.</summary>
        public const int Version = 2;

        public const int TeleportCommand = 1;

        public const int WorldSize = 256;

        public const int Range = 8;

        public const int FireOneIn = 16;

        public const int MaxHealth = 3;

        public const int PartitionSize = 1024;

        private static readonly SnapshotMigrator Migrations = new SnapshotMigrator(Version);

        private readonly int[] _x;
        private readonly int[] _y;
        private readonly int[] _health;
        private readonly int[] _target;
        private readonly Pcg32[] _move;
        private readonly Pcg32[] _fire;
        private readonly Pcg32 _spawn;
        private readonly StateHasher _hasher = new StateHasher();
        private readonly ParallelOptions? _parallel;
        private readonly Action<int> _moveStep;
        private readonly Action<int> _aimStep;
        private long _tick;

        /// <summary>
        /// Monde au tick 0 : positions tirées sur le flux <c>apparition</c>, entités en pleine santé. <paramref name="threads"/>
        /// (1 = séquentiel) ne change que la vitesse, jamais l'état : il n'entre ni dans le hash ni dans le snapshot.
        /// </summary>
        public ToyWorld(ulong seed, int entities, int threads = 1)
        {
            if (entities < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(entities));
            }
            if (threads < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(threads));
            }
            _x = new int[entities];
            _y = new int[entities];
            _health = new int[entities];
            _target = new int[entities];
            int partitions = (entities + PartitionSize - 1) / PartitionSize;
            _move = new Pcg32[partitions];
            _fire = new Pcg32[partitions];
            for (int k = 0; k < partitions; k++)
            {
                string suffix = "." + k.ToString(CultureInfo.InvariantCulture);
                _move[k] = Pcg32.ForStream(seed, "deplacement" + suffix);
                _fire[k] = Pcg32.ForStream(seed, "tir" + suffix);
            }
            _spawn = Pcg32.ForStream(seed, "apparition");
            _parallel = threads > 1 ? new ParallelOptions { MaxDegreeOfParallelism = threads } : null;
            _moveStep = MovePartition;
            _aimStep = AimPartition;
            for (int i = 0; i < entities; i++)
            {
                Spawn(i);
            }
        }

        public int Threads => _parallel == null ? 1 : _parallel.MaxDegreeOfParallelism;

        public int Entities => _x.Length;

        public long CurrentTick => _tick;

        /// <summary>
        /// Hash des « données » de la simulation (nombre d'entités et constantes, pas le nombre de threads) : en-tête de replay, pour refuser un
        /// replay joué avec un autre monde avant toute désynchronisation.
        /// </summary>
        public static ulong DataHash(int entities)
        {
            var h = new StateHasher();
            h.Write(entities);
            h.Write(WorldSize);
            h.Write(Range);
            h.Write(FireOneIn);
            h.Write(MaxHealth);
            h.Write(PartitionSize);
            return h.Digest();
        }

        public void Tick(ReadOnlySpan<Command> commands)
        {
            int n = _x.Length;
            foreach (var c in commands)
            {
                if (c.Type == TeleportCommand && c.A >= 0 && c.A < n && c.B >= 0 && c.B < WorldSize && c.C >= 0
                    && c.C < WorldSize)
                {
                    _x[c.A] = (int)c.B;
                    _y[c.A] = (int)c.C;
                }
            }
            ForEachPartition(_moveStep);
            ForEachPartition(_aimStep);
            for (int i = 0; i < n; i++)
            {
                int target = _target[i];
                if (target >= 0 && --_health[target] == 0)
                {
                    Spawn(target);
                }
            }
            _tick++;
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(_tick);
            _hasher.Write(_x.Length);
            for (int i = 0; i < _x.Length; i++)
            {
                _hasher.Write(_x[i]);
                _hasher.Write(_y[i]);
                _hasher.Write(_health[i]);
            }
            for (int k = 0; k < _move.Length; k++)
            {
                WriteRng(_move[k].Save());
                WriteRng(_fire[k].Save());
            }
            WriteRng(_spawn.Save());
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var w = new SnapshotWriter(output, Version);
            w.WriteInt64(_tick);
            w.WritePcg32(_spawn.Save());
            w.WriteCount(_move.Length);
            for (int k = 0; k < _move.Length; k++)
            {
                w.WritePcg32(_move[k].Save());
                w.WritePcg32(_fire[k].Save());
            }
            w.WriteCount(_x.Length);
            for (int i = 0; i < _x.Length; i++)
            {
                w.WriteInt32(_x[i]);
                w.WriteInt32(_y[i]);
                w.WriteInt32(_health[i]);
            }
            w.Complete();
        }

        public void Load(Stream input)
        {
            SnapshotReader r = Migrations.Open(input);
            long tick = r.ReadInt64();
            Pcg32State spawn = r.ReadPcg32();
            if (r.ReadCount(32) != _move.Length)
            {
                throw new InvalidDataException("nombre de partitions différent");
            }
            var move = new Pcg32State[_move.Length];
            var fire = new Pcg32State[_move.Length];
            for (int k = 0; k < _move.Length; k++)
            {
                move[k] = r.ReadPcg32();
                fire[k] = r.ReadPcg32();
            }
            if (r.ReadCount(12) != _x.Length)
            {
                throw new InvalidDataException("nombre d'entités différent");
            }
            for (int i = 0; i < _x.Length; i++)
            {
                _x[i] = r.ReadInt32();
                _y[i] = r.ReadInt32();
                _health[i] = r.ReadInt32();
            }
            r.ReadEnd();
            _tick = tick;
            _spawn.Restore(spawn);
            for (int k = 0; k < _move.Length; k++)
            {
                _move[k].Restore(move[k]);
                _fire[k].Restore(fire[k]);
            }
        }

        private void ForEachPartition(Action<int> step)
        {
            if (_parallel == null)
            {
                for (int k = 0; k < _move.Length; k++)
                {
                    step(k);
                }
            }
            else
            {
                Parallel.For(0, _move.Length, _parallel, step);
            }
        }

        // Étape 2 : n'écrit que les positions de la partition k, ne tire que sur son flux.
        private void MovePartition(int k)
        {
            Pcg32 rng = _move[k];
            int end = System.Math.Min(_x.Length, (k + 1) * PartitionSize);
            for (int i = k * PartitionSize; i < end; i++)
            {
                _x[i] = Wrap(_x[i] + rng.NextInt(-1, 2));
                _y[i] = Wrap(_y[i] + rng.NextInt(-1, 2));
            }
        }

        // Étape 3 : lit les positions (figées), n'écrit que la cible des tireurs de la partition k.
        private void AimPartition(int k)
        {
            Pcg32 rng = _fire[k];
            int n = _x.Length;
            int end = System.Math.Min(n, (k + 1) * PartitionSize);
            for (int i = k * PartitionSize; i < end; i++)
            {
                _target[i] = -1;
                if (rng.NextUInt(FireOneIn) != 0)
                {
                    continue;
                }
                int target = (int)rng.NextUInt((uint)n);
                if (target != i && Distance(_x[i], _x[target]) <= Range && Distance(_y[i], _y[target]) <= Range)
                {
                    _target[i] = target;
                }
            }
        }

        private void Spawn(int i)
        {
            _x[i] = (int)_spawn.NextUInt(WorldSize);
            _y[i] = (int)_spawn.NextUInt(WorldSize);
            _health[i] = MaxHealth;
        }

        private void WriteRng(Pcg32State s)
        {
            _hasher.Write(s.State);
            _hasher.Write(s.Increment);
        }

        private static int Wrap(int v) => v < 0 ? v + WorldSize : v >= WorldSize ? v - WorldSize : v;

        // Distance sur un axe du tore (le plus court des deux sens).
        private static int Distance(int a, int b)
        {
            int d = a > b ? a - b : b - a;
            return d < WorldSize - d ? d : WorldSize - d;
        }
    }
}
