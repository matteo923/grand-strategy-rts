#nullable enable
using System;
using Core.Math;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Dernières positions ennemies connues d'un camp (T-S6-07), sans <c>UnityEngine</c> : tant qu'un ennemi vivant est repéré par
    /// le camp (<see cref="Visibility.IsVisibleTo"/>), sa position, sa posture et le tick sont relevés ; perdu de vue, la dernière
    /// position est gardée et son opacité décroît linéairement jusqu'à l'oubli au bout de l'estompage. Un mort est oublié (son corps
    /// reste dessiné). Jamais la position réelle d'un ennemi caché. Vue seulement : ni hash ni snapshot ; sans allocation.
    /// </summary>
    public sealed class EnemyMemory
    {
        private readonly int _fadeTicks;
        private readonly bool[] _known;
        private readonly bool[] _seen;
        private readonly FVec2[] _position;
        private readonly Posture[] _posture;
        private readonly long[] _lastSeen;

        public EnemyMemory(int capacity, int fadeTicks)
        {
            if (capacity < 0 || fadeTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(fadeTicks), fadeTicks, "capacité positive et estompage d'au moins un tick");
            }
            _fadeTicks = fadeTicks;
            _known = new bool[capacity];
            _seen = new bool[capacity];
            _position = new FVec2[capacity];
            _posture = new Posture[capacity];
            _lastSeen = new long[capacity];
        }

        public int Capacity => _known.Length;

        /// <summary>Relevé au tick courant de la simulation, vu du camp <paramref name="side"/> (après les ticks de l'image).</summary>
        public void Observe(InfantrySimulation sim, int side)
        {
            Visibility visibility = sim.Visibility ?? throw new InvalidOperationException("mémoire : visibilité requise");
            Soldiers soldiers = sim.Soldiers;
            long tick = sim.CurrentTick;
            int n = Math.Min(Capacity, soldiers.Count);
            for (int i = 0; i < n; i++)
            {
                bool enemy = visibility.SideOf(i) != side;
                _seen[i] = enemy && !soldiers.IsDead(i) && visibility.IsVisibleTo(side, i);
                if (_seen[i])
                {
                    _known[i] = true;
                    _position[i] = soldiers.PositionOf(i);
                    _posture[i] = soldiers.PostureOf(i);
                    _lastSeen[i] = tick;
                }
                else if (!enemy || soldiers.IsDead(i) || tick - _lastSeen[i] >= _fadeTicks)
                {
                    _known[i] = false;
                }
            }
        }

        /// <summary>Vrai si le camp connaît une position de ce soldat (vu, ou perdu de vue depuis moins que l'estompage).</summary>
        public bool IsKnown(int soldier) => _known[soldier];

        /// <summary>Vrai si le soldat était repéré lors du dernier relevé.</summary>
        public bool IsSeen(int soldier) => _seen[soldier];

        public FVec2 PositionOf(int soldier) => _position[soldier];

        public Posture PostureOf(int soldier) => _posture[soldier];

        public long LastSeenTick(int soldier) => _lastSeen[soldier];

        /// <summary>Opacité de la marque au tick <paramref name="tick"/> : 1 vu, puis décroissante, 0 oublié.</summary>
        public Fix Opacity(int soldier, long tick)
        {
            if (!_known[soldier])
            {
                return Fix.Zero;
            }
            long elapsed = _seen[soldier] ? 0 : Math.Max(0, tick - _lastSeen[soldier]);
            return elapsed >= _fadeTicks ? Fix.Zero : Fix.FromRatio(_fadeTicks - elapsed, _fadeTicks);
        }

        /// <summary>Positions et postures connues (vues et mémorisées), par indice croissant ; rend leur nombre.</summary>
        public int CopyThreats(Span<FVec2> positions, Span<Posture> postures)
        {
            int capacity = Math.Min(positions.Length, postures.Length), n = 0;
            for (int i = 0; i < Capacity && n < capacity; i++)
            {
                if (_known[i])
                {
                    positions[n] = _position[i];
                    postures[n++] = _posture[i];
                }
            }
            return n;
        }
    }
}
