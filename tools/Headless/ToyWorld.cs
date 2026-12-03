using System;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Tools.Headless
{
    /// <summary>
    /// Simulation jouet du sprint S1 (T-S1-11) : N entités sur un tore de <see cref="WorldSize"/> cases de côté
    /// bougent et tirent au hasard. À chaque tick, dans l'ordre des indices : pas aléatoire de -1, 0 ou +1 case
    /// sur chaque axe (flux PCG32 <c>deplacement</c>) ; puis une chance sur <see cref="FireOneIn"/> de tirer sur une
    /// entité tirée au sort (flux <c>tir</c>), touchée si elle est à <see cref="Range"/> cases au plus ; à 0 point
    /// de vie, elle réapparaît ailleurs avec <see cref="MaxHealth"/> points. Commande <see cref="TeleportCommand"/> :
    /// entité A en (B, C) ; une commande hors bornes est ignorée. Entiers seulement, tableaux par indice, aucune
    /// allocation dans <see cref="Tick"/>. Ces constantes sont des paramètres techniques d'un banc de déterminisme,
    /// pas des valeurs de jeu (aucune ne vient de l'histoire ni n'atteint le joueur).
    /// </summary>
    public sealed class ToyWorld : ISimulation
    {
        /// <summary>Version de la simulation : en-tête de replay et format du snapshot.</summary>
        public const int Version = 1;

        public const int TeleportCommand = 1;

        public const int WorldSize = 256;

        public const int Range = 8;

        public const int FireOneIn = 16;

        public const int MaxHealth = 3;

        private static readonly SnapshotMigrator Migrations = new SnapshotMigrator(Version);

        private readonly int[] _x;
        private readonly int[] _y;
        private readonly int[] _health;
        private readonly Pcg32 _move;
        private readonly Pcg32 _fire;
        private readonly StateHasher _hasher = new StateHasher();
        private long _tick;

        /// <summary>Monde au tick 0 : positions tirées sur le flux <c>tir</c>, entités en pleine santé.</summary>
        public ToyWorld(ulong seed, int entities)
        {
            if (entities < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(entities));
            }
            _x = new int[entities];
            _y = new int[entities];
            _health = new int[entities];
            _move = Pcg32.ForStream(seed, "deplacement");
            _fire = Pcg32.ForStream(seed, "tir");
            for (int i = 0; i < entities; i++)
            {
                Spawn(i);
            }
        }

        public int Entities => _x.Length;

        public long CurrentTick => _tick;

        /// <summary>
        /// Hash des « données » de la simulation (nombre d'entités et constantes) : en-tête de replay, pour refuser un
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
            for (int i = 0; i < n; i++)
            {
                _x[i] = Wrap(_x[i] + _move.NextInt(-1, 2));
                _y[i] = Wrap(_y[i] + _move.NextInt(-1, 2));
            }
            for (int i = 0; i < n; i++)
            {
                if (_fire.NextUInt(FireOneIn) != 0)
                {
                    continue;
                }
                int target = (int)_fire.NextUInt((uint)n);
                if (target != i && Distance(_x[i], _x[target]) <= Range && Distance(_y[i], _y[target]) <= Range
                    && --_health[target] == 0)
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
            WriteRng(_move.Save());
            WriteRng(_fire.Save());
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var w = new SnapshotWriter(output, Version);
            w.WriteInt64(_tick);
            w.WritePcg32(_move.Save());
            w.WritePcg32(_fire.Save());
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
            Pcg32State move = r.ReadPcg32();
            Pcg32State fire = r.ReadPcg32();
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
            _move.Restore(move);
            _fire.Restore(fire);
        }

        private void Spawn(int i)
        {
            _x[i] = (int)_fire.NextUInt(WorldSize);
            _y[i] = (int)_fire.NextUInt(WorldSize);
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
