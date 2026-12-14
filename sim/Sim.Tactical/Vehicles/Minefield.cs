using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Mines antichars (T-S5-07), types <see cref="AntiTankDefinition"/> de <see cref="AntiTankKind.Mine"/>. Une mine posée
    /// (<see cref="Lay"/>) frappe une seule fois le premier véhicule qui la couvre, quel que soit son camp.
    /// <para>
    /// Détection : segment vertical de la charge, à <see cref="AntiTankDefinition.DepthM"/> sous le sol, jusqu'à deux rayons
    /// englobants au-dessus du véhicule, contre les candidats de la grille de présélection à la cellule de la mine ; il doit
    /// d'abord franchir le plancher (<see cref="ArmorSide.Bottom"/>). Plusieurs véhicules : le plus petit indice. Le souffle
    /// est résolu comme un coup : <see cref="Ballistics.ResolveShot"/> depuis la charge, puis <see cref="VehicleDamage.ApplyShot"/>
    /// (flux <c>tir</c>) ; une mine qui ne déclenche pas ne tire rien.
    /// </para>
    /// <para>
    /// Ordre d'un tick, fixe : 1) poses de mouvement et grille des véhicules posés et non détruits ; 2) chaque mine vivante par
    /// indice croissant. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class Minefield
    {
        private const int RecordSize = 4 + 8 + 8 + 4;

        private static readonly Fix Two = (Fix)2;

        private readonly DataRegistry<AntiTankDefinition> _types;
        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly BallisticsRules _ballistics;
        private readonly VehicleDamage _damage;
        private readonly VehicleMovement _movement;
        private readonly VehicleGrid _grid;
        private readonly VehicleGeometry[] _geometryOfType;
        private readonly ShellDefinition[] _shellOfType;

        private readonly int[] _type;
        private readonly FVec2[] _position;
        private readonly int[] _victim;
        private readonly ShotResult[] _last;

        private readonly VehicleDefinition[] _defs;
        private readonly VehicleGeometry[] _geos;
        private readonly VehiclePose[] _poses;
        private readonly int[] _candidates;
        private readonly int[] _componentHits;
        private readonly int[] _crewHits;

        /// <param name="grid">Grille de présélection (capacité au moins celle de <paramref name="damage"/>), remplie à chaque tick.</param>
        public Minefield(DataRegistry<AntiTankDefinition> types, DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries,
            DataRegistry<ShellDefinition> shells, BallisticsRules ballistics, VehicleDamage damage, VehicleMovement movement, VehicleGrid grid, int capacity)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (grid.Capacity < damage.Capacity || capacity < 1)
            {
                throw new ArgumentException("grille plus petite que la capacité des véhicules, ou capacité nulle");
            }
            _geometryOfType = InfantryAntiTank.GeometryOfType(vehicles, geometries);
            _shellOfType = InfantryAntiTank.ShellOfType(types, shells);

            _type = new int[capacity];
            _position = new FVec2[capacity];
            _victim = new int[capacity];
            _last = new ShotResult[capacity];
            _defs = new VehicleDefinition[damage.Capacity];
            _geos = new VehicleGeometry[damage.Capacity];
            _poses = new VehiclePose[damage.Capacity];
            _candidates = new int[grid.Capacity];
            _componentHits = new int[ballistics.MaxComponentHits];
            _crewHits = new int[ballistics.MaxCrewHits];
        }

        public int Count { get; private set; }

        public int Capacity => _type.Length;

        /// <summary>Pose une mine de <paramref name="type"/> (rang dans le registre, une mine) en <paramref name="position"/> ; rend son indice.</summary>
        public int Lay(int type, FVec2 position)
        {
            if ((uint)type >= (uint)_types.Count || _types[type].Kind != AntiTankKind.Mine)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "type de mine inconnu");
            }
            if (Count == Capacity)
            {
                throw new InvalidOperationException("capacité des mines atteinte");
            }
            int mine = Count++;
            _type[mine] = type;
            _position[mine] = position;
            _victim[mine] = -1;
            _last[mine] = default;
            return mine;
        }

        public int TypeOf(int mine) => _type[Check(mine)];

        public FVec2 PositionOf(int mine) => _position[Check(mine)];

        /// <summary>Vrai tant que la mine n'a pas explosé.</summary>
        public bool IsLive(int mine) => _victim[Check(mine)] < 0;

        /// <summary>Véhicule frappé, -1 tant que la mine est vivante.</summary>
        public int VictimOf(int mine) => _victim[Check(mine)];

        /// <summary>Résultat de <see cref="Ballistics.ResolveShot"/> à l'explosion (vue : ni hash ni snapshot).</summary>
        public ShotResult LastResultOf(int mine) => _last[Check(mine)];

        /// <summary>Avance d'un tick ; <paramref name="rng"/> : flux <c>tir</c>. Ordre : voir la classe.</summary>
        public void Step(Pcg32 rng)
        {
            int count = _damage.Count;
            _grid.Clear();
            for (int v = 0; v < count; v++)
            {
                int type = _damage.TypeOf(v);
                _defs[v] = _vehicles[type];
                _geos[v] = _geometryOfType[type];
                if (_movement.IsPlaced(v) && _damage.ConditionOf(v) != VehicleCondition.Destroyed)
                {
                    _poses[v] = _movement.PoseOf(v);
                    _grid.Add(v, new FVec2(_poses[v].Position.X, _poses[v].Position.Y), _geos[v].BoundingRadius);
                }
            }
            _grid.Build();
            for (int mine = 0; mine < Count; mine++)
            {
                if (_victim[mine] < 0)
                {
                    StepMine(mine, rng);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int i = 0; i < Count; i++)
            {
                hasher.Write(_type[i]);
                hasher.Write(_position[i].X);
                hasher.Write(_position[i].Y);
                hasher.Write(_victim[i]);
            }
        }

        /// <summary>Écrit l'état de chaque mine, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(Count);
            for (int i = 0; i < Count; i++)
            {
                writer.WriteInt32(_type[i]);
                writer.WriteFix(_position[i].X);
                writer.WriteFix(_position[i].Y);
                writer.WriteInt32(_victim[i]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, après <see cref="VehicleDamage.Load"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count > Capacity)
            {
                throw new InvalidDataException($"mines : {count} pour une capacité de {Capacity}");
            }
            for (int i = 0; i < count; i++)
            {
                _type[i] = reader.ReadInt32();
                _position[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _victim[i] = reader.ReadInt32();
                _last[i] = default;
                if ((uint)_type[i] >= (uint)_types.Count || _types[_type[i]].Kind != AntiTankKind.Mine || _victim[i] < -1 || _victim[i] >= _damage.Count)
                {
                    throw new InvalidDataException($"mines : mine {i} invalide");
                }
            }
            Count = count;
        }

        private void StepMine(int mine, Pcg32 rng)
        {
            FVec2 p = _position[mine];
            int n = _grid.Candidates(p, p, _candidates);
            int victim = -1;
            ArmorHit hit = default;
            var charge = new FVec3(p.X, p.Y, -_types[_type[mine]].DepthM);
            for (int i = 0; i < n; i++)
            {
                int v = _candidates[i];
                if (victim >= 0 && v > victim)
                {
                    continue;
                }
                var top = new FVec3(p.X, p.Y, _poses[v].Position.Z + (_geos[v].BoundingRadius * Two));
                if (VehicleHitTest.Raycast(_defs[v], _geos[v], _poses[v], charge, top, out ArmorHit h) && h.Side == ArmorSide.Bottom)
                {
                    victim = v;
                    hit = h;
                }
            }
            if (victim < 0)
            {
                return;
            }
            ShotResult result = Ballistics.ResolveShot(_shellOfType[_type[mine]], charge, _geos[victim], _poses[victim], hit, _ballistics, rng,
                _componentHits, _crewHits);
            _damage.ApplyShot(victim, result, _componentHits, _crewHits, rng);
            _victim[mine] = victim;
            _last[mine] = result;
        }

        private int Check(int mine)
        {
            if ((uint)mine >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(mine), mine, "mine inconnue");
            }
            return mine;
        }
    }
}
