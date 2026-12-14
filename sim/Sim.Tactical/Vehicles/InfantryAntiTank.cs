using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Équipes antichars de l'infanterie (T-S5-07) : fusils antichars et lance-roquettes (<see cref="AntiTankDefinition"/>).
    /// Une équipe est posée au sol (<see cref="Add"/>, <see cref="MoveTo"/> : la position suit l'escouade, tenue par
    /// l'appelant) et vise un véhicule (<see cref="SetTarget"/>, centre de sa coque).
    /// <para>
    /// Visée : comptée tant que la cible est posée, non détruite et à portée (distance horizontale au centre de la coque),
    /// remise à zéro sinon ou quand la cible change. Tir quand la visée atteint <see cref="AntiTankDefinition.AimTicks"/>,
    /// le rechargement fini et un coup restant ; puis rechargement de <see cref="AntiTankDefinition.ReloadTicks"/> (la visée
    /// est gardée). Coup : <see cref="VehicleGunnery.DispersedEnd"/> (deux tirages, flux <c>tir</c>) de la bouche au centre
    /// de la coque, sans prolongement ; tracé contre la grille de présélection ; premier véhicule touché :
    /// <see cref="Ballistics.ResolveShot"/> puis <see cref="VehicleDamage.ApplyShot"/>, mêmes tirages que le canon d'un char.
    /// </para>
    /// <para>
    /// Ordre d'un tick, fixe : 1) poses de tir (<see cref="VehicleGunnery.PoseOf"/>, tourelle comprise) et grille des
    /// véhicules posés ; 2) chaque équipe par indice croissant. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class InfantryAntiTank
    {
        private const int RecordSize = 4 + 8 + 8 + (5 * 4);

        private static readonly Fix Two = (Fix)2;

        private readonly DataRegistry<AntiTankDefinition> _types;
        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly BallisticsRules _ballistics;
        private readonly VehicleDamage _damage;
        private readonly VehicleMovement _movement;
        private readonly VehicleGunnery _gunnery;
        private readonly VehicleGrid _grid;
        private readonly VehicleGeometry[] _geometryOfType;
        private readonly ShellDefinition[] _shellOfType;

        private readonly int[] _type;
        private readonly FVec2[] _position;
        private readonly int[] _target;
        private readonly int[] _aim;
        private readonly int[] _reload;
        private readonly int[] _rounds;
        private readonly int[] _shots;
        private readonly GunShot[] _last;

        private readonly VehicleDefinition[] _defs;
        private readonly VehicleGeometry[] _geos;
        private readonly VehiclePose[] _poses;
        private readonly int[] _componentHits;
        private readonly int[] _crewHits;

        /// <param name="grid">Grille de présélection (capacité au moins celle de <paramref name="damage"/>), remplie à chaque tick.</param>
        public InfantryAntiTank(DataRegistry<AntiTankDefinition> types, DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries,
            DataRegistry<ShellDefinition> shells, BallisticsRules ballistics, VehicleDamage damage, VehicleMovement movement, VehicleGunnery gunnery,
            VehicleGrid grid, int capacity)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _gunnery = gunnery ?? throw new ArgumentNullException(nameof(gunnery));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (grid.Capacity < damage.Capacity || capacity < 1)
            {
                throw new ArgumentException("grille plus petite que la capacité des véhicules, ou capacité nulle");
            }
            _geometryOfType = GeometryOfType(vehicles, geometries);
            _shellOfType = ShellOfType(types, shells);

            _type = new int[capacity];
            _position = new FVec2[capacity];
            _target = new int[capacity];
            _aim = new int[capacity];
            _reload = new int[capacity];
            _rounds = new int[capacity];
            _shots = new int[capacity];
            _last = new GunShot[capacity];
            _defs = new VehicleDefinition[damage.Capacity];
            _geos = new VehicleGeometry[damage.Capacity];
            _poses = new VehiclePose[damage.Capacity];
            _componentHits = new int[ballistics.MaxComponentHits];
            _crewHits = new int[ballistics.MaxCrewHits];
        }

        public int Count { get; private set; }

        public int Capacity => _type.Length;

        /// <summary>Ajoute une équipe armée de <paramref name="type"/> (rang dans le registre, pas une mine), dotation pleine, sans cible.</summary>
        public int Add(int type, FVec2 position)
        {
            if ((uint)type >= (uint)_types.Count || _types[type].Kind == AntiTankKind.Mine)
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "arme antichar inconnue");
            }
            if (Count == Capacity)
            {
                throw new InvalidOperationException("capacité des équipes antichars atteinte");
            }
            int team = Count++;
            _type[team] = type;
            _position[team] = position;
            _target[team] = -1;
            _aim[team] = 0;
            _reload[team] = 0;
            _rounds[team] = _types[type].Rounds;
            _shots[team] = 0;
            _last[team] = default;
            return team;
        }

        /// <summary>Déplace l'équipe (la visée continue).</summary>
        public void MoveTo(int team, FVec2 position) => _position[Check(team)] = position;

        /// <summary>Cible (-1 : aucune) ; une nouvelle cible fait recommencer la visée.</summary>
        public void SetTarget(int team, int vehicle)
        {
            Check(team);
            if (vehicle < -1 || vehicle >= _damage.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, "véhicule inconnu");
            }
            if (_target[team] != vehicle)
            {
                _target[team] = vehicle;
                _aim[team] = 0;
            }
        }

        public int TypeOf(int team) => _type[Check(team)];

        public FVec2 PositionOf(int team) => _position[Check(team)];

        public int TargetOf(int team) => _target[Check(team)];

        public int AimTicksOf(int team) => _aim[Check(team)];

        public int ReloadTicksOf(int team) => _reload[Check(team)];

        public int RoundsOf(int team) => _rounds[Check(team)];

        public int ShotsFiredOf(int team) => _shots[Check(team)];

        /// <summary>Dernier coup tiré (vue : ni hash ni snapshot ; <see cref="GunShot.Shell"/> vaut 0).</summary>
        public GunShot LastShotOf(int team) => _last[Check(team)];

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
                if (_movement.IsPlaced(v))
                {
                    _poses[v] = _gunnery.PoseOf(v);
                    _grid.Add(v, new FVec2(_poses[v].Position.X, _poses[v].Position.Y), _geos[v].BoundingRadius);
                }
            }
            _grid.Build();
            for (int team = 0; team < Count; team++)
            {
                StepTeam(team, rng);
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
                hasher.Write(_target[i]);
                hasher.Write(_aim[i]);
                hasher.Write(_reload[i]);
                hasher.Write(_rounds[i]);
                hasher.Write(_shots[i]);
            }
        }

        /// <summary>Écrit l'état de chaque équipe, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(Count);
            for (int i = 0; i < Count; i++)
            {
                writer.WriteInt32(_type[i]);
                writer.WriteFix(_position[i].X);
                writer.WriteFix(_position[i].Y);
                writer.WriteInt32(_target[i]);
                writer.WriteInt32(_aim[i]);
                writer.WriteInt32(_reload[i]);
                writer.WriteInt32(_rounds[i]);
                writer.WriteInt32(_shots[i]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, après <see cref="VehicleDamage.Load"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count > Capacity)
            {
                throw new InvalidDataException($"antichar : {count} équipes pour une capacité de {Capacity}");
            }
            for (int i = 0; i < count; i++)
            {
                _type[i] = reader.ReadInt32();
                _position[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _target[i] = reader.ReadInt32();
                _aim[i] = reader.ReadInt32();
                _reload[i] = reader.ReadInt32();
                _rounds[i] = reader.ReadInt32();
                _shots[i] = reader.ReadInt32();
                _last[i] = default;
                bool bad = (uint)_type[i] >= (uint)_types.Count || _types[_type[i]].Kind == AntiTankKind.Mine || _target[i] < -1
                    || _target[i] >= _damage.Count || _aim[i] < 0 || _reload[i] < 0 || _rounds[i] < 0 || _shots[i] < 0;
                if (bad)
                {
                    throw new InvalidDataException($"antichar : équipe {i} invalide");
                }
            }
            Count = count;
        }

        /// <summary>Géométrie de chaque type de véhicule (rang du registre) ; un véhicule sans géométrie est refusé.</summary>
        internal static VehicleGeometry[] GeometryOfType(DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries)
        {
            if (geometries == null)
            {
                throw new ArgumentNullException(nameof(geometries));
            }
            var result = new VehicleGeometry[vehicles.Count];
            for (int g = 0; g < geometries.Count; g++)
            {
                result[vehicles.IndexOf(geometries[g].VehicleId)] = geometries[g];
            }
            for (int t = 0; t < result.Length; t++)
            {
                if (result[t] == null)
                {
                    throw new ArgumentException($"véhicule « {vehicles.IdAt(t)} » sans géométrie", nameof(geometries));
                }
            }
            return result;
        }

        /// <summary>Obus de chaque arme ou mine (rang du registre) ; un obus inconnu est refusé.</summary>
        internal static ShellDefinition[] ShellOfType(DataRegistry<AntiTankDefinition> types, DataRegistry<ShellDefinition> shells)
        {
            if (shells == null)
            {
                throw new ArgumentNullException(nameof(shells));
            }
            var result = new ShellDefinition[types.Count];
            for (int t = 0; t < result.Length; t++)
            {
                if (!shells.TryGetIndex(types[t].Shell, out int s))
                {
                    throw new ArgumentException($"obus « {types[t].Shell} » inconnu ({types.IdAt(t)})", nameof(shells));
                }
                result[t] = shells[s];
            }
            return result;
        }

        private void StepTeam(int team, Pcg32 rng)
        {
            if (_reload[team] > 0)
            {
                _reload[team]--;
            }
            int t = _target[team];
            AntiTankDefinition weapon = _types[_type[team]];
            if (t < 0 || !_movement.IsPlaced(t) || _damage.ConditionOf(t) == VehicleCondition.Destroyed)
            {
                _aim[team] = 0;
                return;
            }
            FVec3 aim = _poses[t].Position + new FVec3(Fix.Zero, Fix.Zero, _geos[t].HullSize.Z / Two);
            FVec2 p = _position[team];
            Fix dx = aim.X - p.X, dy = aim.Y - p.Y;
            if ((dx * dx) + (dy * dy) > weapon.RangeM * weapon.RangeM)
            {
                _aim[team] = 0;
                return;
            }
            _aim[team] = Math.Min(_aim[team] + 1, weapon.AimTicks);
            if (_aim[team] < weapon.AimTicks || _reload[team] > 0 || _rounds[team] == 0)
            {
                return;
            }

            var muzzle = new FVec3(p.X, p.Y, weapon.MuzzleHeightM);
            FVec3 end = VehicleGunnery.DispersedEnd(muzzle, aim, weapon.DispersionRadians, Fix.Zero, rng);
            _rounds[team]--;
            _shots[team]++;
            _reload[team] = weapon.ReloadTicks;
            if (!_grid.Raycast(muzzle, end, -1, _defs, _geos, _poses, out int hitVehicle, out ArmorHit hit))
            {
                _last[team] = new GunShot(0, muzzle, end, -1, default);
                return;
            }
            ShotResult result = Ballistics.ResolveShot(_shellOfType[_type[team]], muzzle, _geos[hitVehicle], _poses[hitVehicle], hit, _ballistics, rng,
                _componentHits, _crewHits);
            _damage.ApplyShot(hitVehicle, result, _componentHits, _crewHits, rng);
            _last[team] = new GunShot(0, muzzle, hit.Point, hitVehicle, result.Outcome);
        }

        private int Check(int team)
        {
            if ((uint)team >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(team), team, "équipe inconnue");
            }
            return team;
        }
    }
}
