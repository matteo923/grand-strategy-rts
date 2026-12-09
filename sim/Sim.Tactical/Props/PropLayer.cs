using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Décors posés sur une carte tactique (T-S2-02), en tableaux parallèles de capacité fixe : type (rang dans le
    /// registre des <see cref="PropDefinition"/>), position en mètres (repère de <see cref="TacticalMap"/>), orientation
    /// en radians dans [0, 2π) et points de vie courants. Couverture, hauteur et drapeaux se lisent sur le type.
    /// Aucune allocation après la construction ; un décor n'est jamais retiré : à 0 point de vie, il est détruit.
    /// </summary>
    public sealed class PropLayer
    {
        private readonly DataRegistry<PropDefinition> _types;
        private readonly int[] _type;
        private readonly FVec2[] _position;
        private readonly Fix[] _orientation;
        private readonly int[] _hitPoints;

        public PropLayer(DataRegistry<PropDefinition> types, int capacity)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _type = new int[capacity];
            _position = new FVec2[capacity];
            _orientation = new Fix[capacity];
            _hitPoints = new int[capacity];
        }

        public int Count { get; private set; }

        public int Capacity => _type.Length;

        /// <summary>Pose un décor neuf (points de vie de son type) et rend son indice, attribué dans l'ordre des appels.</summary>
        public int Add(int typeIndex, FVec2 position, Fix orientation)
        {
            if ((uint)typeIndex >= (uint)_types.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(typeIndex), typeIndex, "type de décor inconnu");
            }
            CheckOrientation(orientation);
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"capacité de {Capacity} décors atteinte");
            }
            int i = Count++;
            _type[i] = typeIndex;
            _position[i] = position;
            _orientation[i] = orientation;
            _hitPoints[i] = _types[typeIndex].HitPoints;
            return i;
        }

        public int TypeOf(int prop) => _type[Check(prop)];

        public PropDefinition DefinitionOf(int prop) => _types[TypeOf(prop)];

        public FVec2 PositionOf(int prop) => _position[Check(prop)];

        public Fix OrientationOf(int prop) => _orientation[Check(prop)];

        public int HitPointsOf(int prop) => _hitPoints[Check(prop)];

        public bool IsDestroyed(int prop) => _hitPoints[Check(prop)] == 0;

        public CoverLevel CoverOf(int prop) => _types[TypeOf(prop)].Cover;

        public int HeightCmOf(int prop) => _types[TypeOf(prop)].HeightCm;

        public BlockerFlags BlockersOf(int prop) => _types[TypeOf(prop)].Blockers;

        /// <summary>Retire <paramref name="amount"/> points de vie (borné à 0) ; vrai si ce coup détruit le décor.</summary>
        public bool ApplyDamage(int prop, int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "dégâts négatifs");
            }
            int before = _hitPoints[Check(prop)];
            int after = amount >= before ? 0 : before - amount;
            _hitPoints[prop] = after;
            return before > 0 && after == 0;
        }

        /// <summary>Écrit l'état (nombre, puis type, position, orientation, points de vie de chaque décor) dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int i = 0; i < Count; i++)
            {
                hasher.Write(_type[i]);
                hasher.Write(_position[i].X);
                hasher.Write(_position[i].Y);
                hasher.Write(_orientation[i]);
                hasher.Write(_hitPoints[i]);
            }
        }

        internal static void CheckOrientation(Fix orientation)
        {
            if (orientation < Fix.Zero || orientation >= Fix.TwoPi)
            {
                throw new ArgumentOutOfRangeException(nameof(orientation), orientation.Raw, "orientation attendue dans [0, 2π) radians");
            }
        }

        private int Check(int prop)
        {
            if ((uint)prop >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(prop), prop, $"décor inconnu ({Count} posés)");
            }
            return prop;
        }
    }
}
