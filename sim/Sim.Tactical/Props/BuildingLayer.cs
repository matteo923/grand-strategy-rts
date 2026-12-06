using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Bâtiments posés sur une carte tactique (T-S2-02), en tableaux parallèles de capacité fixe : type (rang dans le
    /// registre des <see cref="BuildingDefinition"/>), position en mètres (repère de <see cref="TacticalMap"/>) de
    /// l'origine de l'emprise, orientation en radians dans [0, 2π), et points de vie de chaque segment, à plat
    /// (segments du bâtiment b à partir de <c>_firstSegment[b]</c>, dans l'ordre du type). Seules allocations : à la pose
    /// d'un bâtiment, quand le tableau des segments doit grandir (pose de carte, jamais pendant un tick).
    /// </summary>
    public sealed class BuildingLayer
    {
        private readonly DataRegistry<BuildingDefinition> _types;
        private readonly int[] _type;
        private readonly FVec2[] _position;
        private readonly Fix[] _orientation;
        private readonly int[] _firstSegment;
        private int[] _segmentHitPoints = Array.Empty<int>();
        private int _segmentCount;

        public BuildingLayer(DataRegistry<BuildingDefinition> types, int capacity)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _type = new int[capacity];
            _position = new FVec2[capacity];
            _orientation = new Fix[capacity];
            _firstSegment = new int[capacity];
        }

        public int Count { get; private set; }

        public int Capacity => _type.Length;

        /// <summary>Pose un bâtiment neuf (segments aux points de vie de son type) et rend son indice.</summary>
        public int Add(int typeIndex, FVec2 position, Fix orientation)
        {
            if ((uint)typeIndex >= (uint)_types.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(typeIndex), typeIndex, "type de bâtiment inconnu");
            }
            PropLayer.CheckOrientation(orientation);
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"capacité de {Capacity} bâtiments atteinte");
            }
            BuildingDefinition type = _types[typeIndex];
            int needed = _segmentCount + type.Segments.Count;
            if (needed > _segmentHitPoints.Length)
            {
                Array.Resize(ref _segmentHitPoints, Math.Max(needed, _segmentHitPoints.Length * 2));
            }
            int b = Count++;
            _type[b] = typeIndex;
            _position[b] = position;
            _orientation[b] = orientation;
            _firstSegment[b] = _segmentCount;
            for (int s = 0; s < type.Segments.Count; s++)
            {
                _segmentHitPoints[_segmentCount++] = type.Segments[s].HitPoints;
            }
            return b;
        }

        public int TypeOf(int building) => _type[Check(building)];

        /// <summary>Type du bâtiment (emprise, segments), pour les calques dérivés (T-S2-04).</summary>
        public BuildingDefinition DefinitionOf(int building) => _types[TypeOf(building)];

        public FVec2 PositionOf(int building) => _position[Check(building)];

        public Fix OrientationOf(int building) => _orientation[Check(building)];

        public int SegmentCountOf(int building) => _types[TypeOf(building)].Segments.Count;

        public int SegmentHitPointsOf(int building, int segment) => _segmentHitPoints[Slot(building, segment)];

        public bool IsSegmentDestroyed(int building, int segment) => _segmentHitPoints[Slot(building, segment)] == 0;

        /// <summary>Retire <paramref name="amount"/> points de vie au segment (borné à 0) ; vrai si ce coup le détruit.</summary>
        public bool ApplySegmentDamage(int building, int segment, int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "dégâts négatifs");
            }
            int slot = Slot(building, segment);
            int before = _segmentHitPoints[slot];
            int after = amount >= before ? 0 : before - amount;
            _segmentHitPoints[slot] = after;
            return before > 0 && after == 0;
        }

        /// <summary>Fenêtres de garnison encore utilisables : celles des murs qui ne sont pas détruits.</summary>
        public int UsableWindowCountOf(int building)
        {
            BuildingDefinition type = _types[TypeOf(building)];
            int first = _firstSegment[building];
            int count = 0;
            for (int s = 0; s < type.Segments.Count; s++)
            {
                if (_segmentHitPoints[first + s] > 0)
                {
                    count += type.Segments[s].Windows.Count;
                }
            }
            return count;
        }

        /// <summary>Écrit l'état (nombre, puis type, position, orientation et points de vie des segments) dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int b = 0; b < Count; b++)
            {
                hasher.Write(_type[b]);
                hasher.Write(_position[b].X);
                hasher.Write(_position[b].Y);
                hasher.Write(_orientation[b]);
            }
            hasher.Write(_segmentCount);
            for (int s = 0; s < _segmentCount; s++)
            {
                hasher.Write(_segmentHitPoints[s]);
            }
        }

        private int Slot(int building, int segment)
        {
            if ((uint)segment >= (uint)SegmentCountOf(building))
            {
                throw new ArgumentOutOfRangeException(nameof(segment), segment, "segment inconnu pour ce bâtiment");
            }
            return _firstSegment[building] + segment;
        }

        private int Check(int building)
        {
            if ((uint)building >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(building), building, $"bâtiment inconnu ({Count} posés)");
            }
            return building;
        }
    }
}
