using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Tourelle et tir du canon principal des véhicules (T-S5-06), règles dans <see cref="GunneryRules"/>. Indices partagés
    /// avec <see cref="VehicleDamage"/> et <see cref="VehicleMovement"/> ; un véhicule à canon est armé par <see cref="Arm"/>
    /// (entraînement du tireur, dotation pleine, chargé du premier obus de la dotation).
    /// <para>
    /// Pointage vers la cible (<see cref="SetTarget"/>, centre de sa coque) : la tourelle, ou le canon sur son affût, tourne
    /// au plus à <see cref="GunneryRules.TraverseRate"/> par rapport à la coque, sans sortir de son arc ; l'élévation suit
    /// aussitôt dans ses limites (ligne droite, sans chute de l'obus). Le canon est pointé quand la cible est dans l'arc et les
    /// limites d'élévation et que l'écart d'azimut reste sous <see cref="GunneryRules.LaidTolerance"/> ; la visée compte les
    /// ticks pointés et recommence à zéro dès que le canon ne l'est plus ou que la cible change. Tir quand la visée atteint
    /// <see cref="GunneryRules.AimTicks"/> (entraînement), le canon chargé (rechargement fini : avec un chargeur dédié valide
    /// ou non, compté au départ du coup) et aucun changement d'obus en cours (<see cref="SelectShell"/> :
    /// <see cref="GunneryRules.ShellChangeTicks"/>, en parallèle du rechargement ; le coup chargé retourne au râtelier).
    /// Pas de tir sans tireur ni canon (<see cref="VehicleDamage.CanFireMainGun"/>), sur une cible détruite ni sans obus.
    /// </para>
    /// <para>
    /// Coup : deux tirages d'écart angulaire uniformes (azimut puis site, flux <c>tir</c>) dans ± la dispersion du tireur, d'où
    /// un écart en mètres proportionnel à la distance ; tracé de la bouche au point visé écarté, prolongé de
    /// <see cref="GunneryRules.TraceBeyondMetres"/>, contre la grille de présélection (le tireur exclu) ; premier véhicule
    /// touché : <see cref="Ballistics.ResolveShot"/> puis <see cref="VehicleDamage.ApplyShot"/>, mêmes tirages sur le même flux.
    /// </para>
    /// <para>
    /// Ordre d'un tick, fixe : 1) poses (tourelle comprise) et grille de tous les véhicules posés ; 2) chaque véhicule armé
    /// par indice croissant : minuteries, pointage, visée, tir. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class VehicleGunnery
    {
        /// <summary>Lignes de dotation d'obus au plus par canon.</summary>
        public const int MaxAmmoLines = 4;

        private const int RecordSize = 1 + 4 + 4 + 8 + 8 + (5 * 4) + (MaxAmmoLines * 4) + 4;

        private static readonly Fix Tps = (Fix)SoldierMovement.TicksPerSecond;
        private static readonly Fix Two = (Fix)2;

        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly DataRegistry<ShellDefinition> _shells;
        private readonly BallisticsRules _ballistics;
        private readonly VehicleDamage _damage;
        private readonly VehicleMovement _movement;
        private readonly VehicleGrid _grid;

        private readonly VehicleGeometry[] _geometryOfType;
        private readonly int[] _shellOfType;

        private readonly bool[] _armed;
        private readonly int[] _training;
        private readonly int[] _target;
        private readonly Fix[] _gunYaw;
        private readonly Fix[] _elevation;
        private readonly int[] _aim;
        private readonly int[] _reload;
        private readonly int[] _change;
        private readonly int[] _loaded;
        private readonly int[] _selected;
        private readonly int[] _rounds;
        private readonly int[] _shots;
        private readonly GunShot[] _last;

        private readonly VehicleDefinition[] _defs;
        private readonly VehicleGeometry[] _geos;
        private readonly VehiclePose[] _poses;
        private readonly int[] _componentHits;
        private readonly int[] _crewHits;

        // Contrôle direct (T-S6-03) : état dérivé, reposé à chaque tick par VehicleControl.Push (ni hash ni snapshot).
        private readonly bool[] _manual;
        private readonly Fix[] _layBearing;
        private readonly Fix[] _layElevation;
        private readonly bool[] _trigger;
        private GunSightRules _sight;

        /// <param name="grid">Grille de présélection (capacité au moins celle de <paramref name="damage"/>), remplie à chaque tick.</param>
        public VehicleGunnery(DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries, DataRegistry<ShellDefinition> shells,
            BallisticsRules ballistics, GunneryRules rules, VehicleDamage damage, VehicleMovement movement, VehicleGrid grid)
        {
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _shells = shells ?? throw new ArgumentNullException(nameof(shells));
            _ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (geometries == null)
            {
                throw new ArgumentNullException(nameof(geometries));
            }
            if (grid.Capacity < damage.Capacity)
            {
                throw new ArgumentException("grille plus petite que la capacité des véhicules", nameof(grid));
            }

            int types = vehicles.Count;
            _geometryOfType = new VehicleGeometry[types];
            _shellOfType = new int[types * MaxAmmoLines];
            for (int g = 0; g < geometries.Count; g++)
            {
                _geometryOfType[vehicles.IndexOf(geometries[g].VehicleId)] = geometries[g];
            }
            for (int t = 0; t < types; t++)
            {
                if (_geometryOfType[t] == null)
                {
                    throw new ArgumentException($"véhicule « {vehicles.IdAt(t)} » sans géométrie", nameof(geometries));
                }
                VehicleWeapon gun = GunneryRules.MainGun(vehicles[t]);
                if (gun == null)
                {
                    continue;
                }
                if (gun.AmmoCount > MaxAmmoLines)
                {
                    throw new ArgumentException($"véhicule « {vehicles.IdAt(t)} » : plus de {MaxAmmoLines} obus", nameof(vehicles));
                }
                for (int a = 0; a < gun.AmmoCount; a++)
                {
                    if (!shells.TryGetIndex(gun.AmmoShell(a), out int s))
                    {
                        throw new ArgumentException($"obus « {gun.AmmoShell(a)} » inconnu", nameof(shells));
                    }
                    _shellOfType[(t * MaxAmmoLines) + a] = s;
                }
            }

            int capacity = damage.Capacity;
            _armed = new bool[capacity];
            _training = new int[capacity];
            _target = new int[capacity];
            Array.Fill(_target, -1);
            _gunYaw = new Fix[capacity];
            _elevation = new Fix[capacity];
            _aim = new int[capacity];
            _reload = new int[capacity];
            _change = new int[capacity];
            _loaded = new int[capacity];
            _selected = new int[capacity];
            _rounds = new int[capacity * MaxAmmoLines];
            _shots = new int[capacity];
            _last = new GunShot[capacity];
            _defs = new VehicleDefinition[capacity];
            _geos = new VehicleGeometry[capacity];
            _poses = new VehiclePose[capacity];
            _componentHits = new int[ballistics.MaxComponentHits];
            _crewHits = new int[ballistics.MaxCrewHits];
            _manual = new bool[capacity];
            _layBearing = new Fix[capacity];
            _layElevation = new Fix[capacity];
            _trigger = new bool[capacity];
        }

        public GunneryRules Rules { get; }

        /// <summary>Arme le canon du véhicule <paramref name="vehicle"/> : tireur d'entraînement <paramref name="training"/> (0 à 100), dotation pleine, premier obus chargé, sans cible.</summary>
        public void Arm(int vehicle, int training)
        {
            int type = _damage.TypeOf(vehicle);
            if (!Rules.HasGun(type))
            {
                throw new InvalidOperationException($"véhicule {vehicle} sans canon");
            }
            Rules.AimTicks(training);
            VehicleWeapon gun = GunneryRules.MainGun(_vehicles[type]);
            _armed[vehicle] = true;
            _training[vehicle] = training;
            _target[vehicle] = -1;
            _gunYaw[vehicle] = Fix.Zero;
            _elevation[vehicle] = Fix.Zero;
            _aim[vehicle] = 0;
            _reload[vehicle] = 0;
            _change[vehicle] = 0;
            _loaded[vehicle] = 0;
            _selected[vehicle] = 0;
            for (int a = 0; a < MaxAmmoLines; a++)
            {
                _rounds[(vehicle * MaxAmmoLines) + a] = a < gun.AmmoCount ? gun.AmmoRounds(a) : 0;
            }
            _shots[vehicle] = 0;
        }

        /// <summary>Cible du canon (-1 : aucune) ; une nouvelle cible fait recommencer la visée.</summary>
        public void SetTarget(int vehicle, int target)
        {
            CheckArmed(vehicle);
            if (target < -1 || target >= _damage.Count || target == vehicle)
            {
                throw new ArgumentOutOfRangeException(nameof(target), target, "cible inconnue");
            }
            if (_target[vehicle] != target)
            {
                _target[vehicle] = target;
                _aim[vehicle] = 0;
            }
        }

        /// <summary>Obus voulu (ligne de la dotation) : s'il n'est pas celui chargé, changement en <see cref="GunneryRules.ShellChangeTicks"/>.</summary>
        public void SelectShell(int vehicle, int line)
        {
            CheckArmed(vehicle);
            if ((uint)line >= (uint)GunneryRules.MainGun(_vehicles[_damage.TypeOf(vehicle)]).AmmoCount)
            {
                throw new ArgumentOutOfRangeException(nameof(line), line, "obus hors de la dotation");
            }
            if (line != _selected[vehicle])
            {
                _selected[vehicle] = line;
                _change[vehicle] = line == _loaded[vehicle] ? 0 : Rules.ShellChangeTicks;
            }
        }

        /// <summary>Règles de la lunette et du coup en parabole, posées par <see cref="VehicleControl"/> (T-S6-03).</summary>
        public void UseSight(GunSightRules rules) => _sight = rules ?? throw new ArgumentNullException(nameof(rules));

        /// <summary>
        /// Pointage à la main (T-S6-03, état dérivé posé à chaque tick) : la tourelle tourne vers le gisement <paramref name="bearing"/>
        /// (repère de la carte, radians) à sa vitesse et dans son arc, l'élévation prend <paramref name="elevation"/> dans ses limites ;
        /// gâchette tenue, le canon tire dès qu'il est chargé, sans temps de visée, un coup en parabole (<see cref="GunSightRules"/>).
        /// </summary>
        public void SetManual(int vehicle, bool manual, Fix bearing, Fix elevation, bool trigger)
        {
            Check(vehicle);
            _manual[vehicle] = manual;
            _layBearing[vehicle] = bearing;
            _layElevation[vehicle] = elevation;
            _trigger[vehicle] = manual && trigger;
        }

        public bool IsManual(int vehicle) => _manual[Check(vehicle)];

        public bool IsArmed(int vehicle) => _armed[Check(vehicle)];

        public int TargetOf(int vehicle) => _target[Check(vehicle)];

        /// <summary>Cap de la tourelle, ou du canon sur son affût, relatif à la coque, en radians dans (−π, π].</summary>
        public Fix TurretYawOf(int vehicle) => _gunYaw[Check(vehicle)];

        /// <summary>Élévation du canon, en radians.</summary>
        public Fix ElevationOf(int vehicle) => _elevation[Check(vehicle)];

        /// <summary>Ticks de visée accumulés sur la cible.</summary>
        public int AimTicksOf(int vehicle) => _aim[Check(vehicle)];

        /// <summary>Ticks de rechargement restants.</summary>
        public int ReloadTicksOf(int vehicle) => _reload[Check(vehicle)];

        /// <summary>Ticks de changement d'obus restants.</summary>
        public int ShellChangeTicksOf(int vehicle) => _change[Check(vehicle)];

        /// <summary>Ligne de la dotation chargée.</summary>
        public int LoadedShellOf(int vehicle) => _loaded[Check(vehicle)];

        public int SelectedShellOf(int vehicle) => _selected[Check(vehicle)];

        /// <summary>Coups restants de la ligne <paramref name="line"/> de la dotation.</summary>
        public int RoundsOf(int vehicle, int line) => _rounds[(Check(vehicle) * MaxAmmoLines) + line];

        public int ShotsFiredOf(int vehicle) => _shots[Check(vehicle)];

        /// <summary>Dernier coup tiré (vue : ni hash ni snapshot).</summary>
        public GunShot LastShotOf(int vehicle) => _last[Check(vehicle)];

        /// <summary>Pose pour la géométrie et le tir : celle du mouvement, tourelle tournée (les véhicules sans tourelle la gardent droite).</summary>
        public VehiclePose PoseOf(int vehicle)
        {
            VehiclePose p = _movement.PoseOf(vehicle);
            return _geometryOfType[_damage.TypeOf(vehicle)].HasTurret ? new VehiclePose(p.Position, p.HullYaw, _gunYaw[vehicle]) : p;
        }

        /// <summary>
        /// Bout du tracé d'un coup de <paramref name="muzzle"/> vers <paramref name="aim"/> : écart angulaire uniforme dans
        /// ±<paramref name="dispersion"/> rad en azimut puis en site (deux tirages sur <paramref name="rng"/>), prolongé de
        /// <paramref name="beyond"/> m au-delà de la distance visée. L'écart en mètres croît avec la distance.
        /// </summary>
        public static FVec3 DispersedEnd(FVec3 muzzle, FVec3 aim, Fix dispersion, Fix beyond, Pcg32 rng)
        {
            Fix azimuth = dispersion * ((Two * rng.NextFix()) - Fix.One);
            Fix site = dispersion * ((Two * rng.NextFix()) - Fix.One);
            FVec3 d = aim - muzzle;
            Fix range = d.Length;
            if (range == Fix.Zero)
            {
                return aim;
            }
            Fix horizontal = FixMath.Sqrt((d.X * d.X) + (d.Y * d.Y));
            FVec3 side = horizontal == Fix.Zero ? new FVec3(Fix.Zero, Fix.One, Fix.Zero) : new FVec3(-d.Y / horizontal, d.X / horizontal, Fix.Zero);
            FVec3 dispersed = aim + (side * (range * azimuth)) + new FVec3(Fix.Zero, Fix.Zero, range * site);
            return muzzle + ((dispersed - muzzle) * ((range + beyond) / range));
        }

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
                    _poses[v] = PoseOf(v);
                    _grid.Add(v, new FVec2(_poses[v].Position.X, _poses[v].Position.Y), _geos[v].BoundingRadius);
                }
            }
            _grid.Build();
            for (int v = 0; v < count; v++)
            {
                if (_armed[v])
                {
                    StepGun(v, rng);
                }
            }
        }

        /// <summary>Écrit l'état de chaque véhicule ajouté, dans l'ordre des indices.</summary>
        public void WriteHash(StateHasher hasher)
        {
            int count = _damage.Count;
            hasher.Write(count);
            for (int v = 0; v < count; v++)
            {
                hasher.Write(_armed[v]);
                hasher.Write(_training[v]);
                hasher.Write(_target[v]);
                hasher.Write(_gunYaw[v]);
                hasher.Write(_elevation[v]);
                hasher.Write(_aim[v]);
                hasher.Write(_reload[v]);
                hasher.Write(_change[v]);
                hasher.Write(_loaded[v]);
                hasher.Write(_selected[v]);
                for (int a = 0; a < MaxAmmoLines; a++)
                {
                    hasher.Write(_rounds[(v * MaxAmmoLines) + a]);
                }
                hasher.Write(_shots[v]);
            }
        }

        /// <summary>Écrit l'état de chaque véhicule, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            int count = _damage.Count;
            writer.WriteCount(count);
            for (int v = 0; v < count; v++)
            {
                writer.WriteBool(_armed[v]);
                writer.WriteInt32(_training[v]);
                writer.WriteInt32(_target[v]);
                writer.WriteFix(_gunYaw[v]);
                writer.WriteFix(_elevation[v]);
                writer.WriteInt32(_aim[v]);
                writer.WriteInt32(_reload[v]);
                writer.WriteInt32(_change[v]);
                writer.WriteInt32(_loaded[v]);
                writer.WriteInt32(_selected[v]);
                for (int a = 0; a < MaxAmmoLines; a++)
                {
                    writer.WriteInt32(_rounds[(v * MaxAmmoLines) + a]);
                }
                writer.WriteInt32(_shots[v]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, après <see cref="VehicleMovement.Load"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count != _damage.Count)
            {
                throw new InvalidDataException($"tir : {count} véhicules pour {_damage.Count} dans les dégâts");
            }
            for (int v = 0; v < count; v++)
            {
                _armed[v] = reader.ReadBool();
                _training[v] = reader.ReadInt32();
                _target[v] = reader.ReadInt32();
                _gunYaw[v] = reader.ReadFix();
                _elevation[v] = reader.ReadFix();
                _aim[v] = reader.ReadInt32();
                _reload[v] = reader.ReadInt32();
                _change[v] = reader.ReadInt32();
                _loaded[v] = reader.ReadInt32();
                _selected[v] = reader.ReadInt32();
                bool bad = false;
                for (int a = 0; a < MaxAmmoLines; a++)
                {
                    _rounds[(v * MaxAmmoLines) + a] = reader.ReadInt32();
                    bad |= _rounds[(v * MaxAmmoLines) + a] < 0;
                }
                _shots[v] = reader.ReadInt32();
                _last[v] = default;
                int type = _damage.TypeOf(v);
                int lines = Rules.HasGun(type) ? GunneryRules.MainGun(_vehicles[type]).AmmoCount : 0;
                bad |= (_armed[v] && lines == 0) || (uint)_training[v] > 100 || _target[v] < -1 || _target[v] >= count || _target[v] == v
                    || _gunYaw[v] <= -Fix.Pi || _gunYaw[v] > Fix.Pi || _aim[v] < 0 || _reload[v] < 0 || _change[v] < 0 || _shots[v] < 0
                    || (_armed[v] && ((uint)_loaded[v] >= (uint)lines || (uint)_selected[v] >= (uint)lines));
                if (bad)
                {
                    throw new InvalidDataException($"tir : enregistrement {v} invalide");
                }
            }
        }

        private void StepGun(int v, Pcg32 rng)
        {
            if (_reload[v] > 0)
            {
                _reload[v]--;
            }
            if (_change[v] > 0 && --_change[v] == 0)
            {
                _loaded[v] = _selected[v];
            }
            if (_manual[v])
            {
                StepManual(v, rng);
                return;
            }
            int t = _target[v];
            if (t < 0 || !_damage.CanFireMainGun(v) || !_movement.IsPlaced(v) || !_movement.IsPlaced(t) || _damage.ConditionOf(t) == VehicleCondition.Destroyed)
            {
                _aim[v] = 0;
                return;
            }

            int type = _damage.TypeOf(v);
            VehiclePose pose = _poses[v];
            FVec3 pivot = Pivot(type, pose);
            FVec3 aim = _poses[t].Position + new FVec3(Fix.Zero, Fix.Zero, _geos[t].HullSize.Z / Two);
            Fix desired = Wrap(FixMath.Atan2(aim.Y - pivot.Y, aim.X - pivot.X) - pose.HullYaw);
            Fix half = Rules.Arc(type) / Two;
            bool limited = Rules.Arc(type) < Fix.TwoPi;
            bool inArc = !limited || Fix.Abs(desired) <= half;
            if (!inArc)
            {
                desired = desired > Fix.Zero ? half : -half;
            }
            Fix stepMax = Rules.TraverseRate(type) / Tps;
            Fix error = Wrap(desired - _gunYaw[v]);
            Fix yaw = Wrap(_gunYaw[v] + (error > stepMax ? stepMax : error < -stepMax ? -stepMax : error));
            _gunYaw[v] = limited ? Fix.Max(-half, Fix.Min(half, yaw)) : yaw;
            Fix residual = Fix.Abs(Wrap(desired - _gunYaw[v]));

            FVec3 muzzle = Muzzle(type, pivot, pose, _gunYaw[v]);
            Fix horizontal = FixMath.Sqrt(((aim.X - muzzle.X) * (aim.X - muzzle.X)) + ((aim.Y - muzzle.Y) * (aim.Y - muzzle.Y)));
            Fix need = FixMath.Atan2(aim.Z - muzzle.Z, horizontal);
            _elevation[v] = Fix.Max(Rules.MinElevation(type), Fix.Min(Rules.MaxElevation(type), need));
            if (!inArc || _elevation[v] != need || residual > Rules.LaidTolerance)
            {
                _aim[v] = 0;
                return;
            }
            int aimTicks = Rules.AimTicks(_training[v]);
            _aim[v] = Math.Min(_aim[v] + 1, aimTicks);
            int slot = (v * MaxAmmoLines) + _loaded[v];
            if (_aim[v] < aimTicks || _reload[v] > 0 || _change[v] > 0 || _rounds[slot] == 0)
            {
                return;
            }

            FVec3 end = DispersedEnd(muzzle, aim, Rules.DispersionRadians(_training[v]), Rules.TraceBeyondMetres, rng);
            _rounds[slot]--;
            _shots[v]++;
            _reload[v] = Rules.ReloadTicks(type, HasLoader(v));
            if (!_grid.Raycast(muzzle, end, v, _defs, _geos, _poses, out int hitVehicle, out ArmorHit hit))
            {
                _last[v] = new GunShot(_loaded[v], muzzle, end, -1, default);
                return;
            }
            ShellDefinition shell = _shells[_shellOfType[(type * MaxAmmoLines) + _loaded[v]]];
            ShotResult result = Ballistics.ResolveShot(shell, muzzle, _geos[hitVehicle], _poses[hitVehicle], hit, _ballistics, rng, _componentHits, _crewHits);
            _damage.ApplyShot(hitVehicle, result, _componentHits, _crewHits, rng);
            _last[v] = new GunShot(_loaded[v], muzzle, hit.Point, hitVehicle, result.Outcome);
        }

        /// <summary>
        /// Distance estimée par la lunette (T-S6-03, lecture seule) : ennemi posé, non détruit, le plus proche dont le gisement est à
        /// <see cref="GunSightRules.RangeCone"/> de l'axe du canon, distance horizontale depuis la bouche arrondie à
        /// <see cref="GunSightRules.RangeStep"/> ; −1 sans ennemi dans le cône, à plus de <see cref="GunSightRules.MaxRange"/> ou sans lunette.
        /// </summary>
        public Fix EstimateRange(int vehicle, out int target)
        {
            target = -1;
            if (_sight == null || !_movement.IsPlaced(Check(vehicle)))
            {
                return -Fix.One;
            }
            FVec3 muzzle = MuzzleOf(vehicle);
            Fix axis = _movement.YawOf(vehicle) + _gunYaw[vehicle];
            Fix best = _sight.MaxRange;
            for (int t = 0; t < _damage.Count; t++)
            {
                if (t == vehicle || !_movement.IsPlaced(t) || _damage.SideOf(t) == _damage.SideOf(vehicle)
                    || _damage.ConditionOf(t) == VehicleCondition.Destroyed)
                {
                    continue;
                }
                FVec2 p = _movement.PositionOf(t);
                Fix dx = p.X - muzzle.X, dy = p.Y - muzzle.Y;
                Fix range = FixMath.Sqrt((dx * dx) + (dy * dy));
                if (range <= best && Fix.Abs(Wrap(FixMath.Atan2(dy, dx) - axis)) <= _sight.RangeCone)
                {
                    best = range;
                    target = t;
                }
            }
            return target < 0 ? -Fix.One : Fix.Floor((best / _sight.RangeStep) + Fix.FromRatio(1, 2)) * _sight.RangeStep;
        }

        /// <summary>Bouche du canon dans la pose courante (lecture seule : vue du tireur).</summary>
        public FVec3 MuzzleOf(int vehicle)
        {
            int type = _damage.TypeOf(Check(vehicle));
            VehiclePose pose = PoseOf(vehicle);
            return Muzzle(type, Pivot(type, pose), pose, _gunYaw[vehicle]);
        }

        private void StepManual(int v, Pcg32 rng)
        {
            _aim[v] = 0;
            if (!_damage.CanFireMainGun(v) || !_movement.IsPlaced(v))
            {
                return;
            }
            int type = _damage.TypeOf(v);
            VehiclePose pose = _poses[v];
            Fix half = Rules.Arc(type) / Two;
            bool limited = Rules.Arc(type) < Fix.TwoPi;
            Fix desired = Wrap(_layBearing[v] - pose.HullYaw);
            desired = limited ? Fix.Max(-half, Fix.Min(half, desired)) : desired;
            Fix stepMax = Rules.TraverseRate(type) / Tps;
            Fix error = Wrap(desired - _gunYaw[v]);
            Fix yaw = Wrap(_gunYaw[v] + (error > stepMax ? stepMax : error < -stepMax ? -stepMax : error));
            _gunYaw[v] = limited ? Fix.Max(-half, Fix.Min(half, yaw)) : yaw;
            _elevation[v] = Fix.Max(Rules.MinElevation(type), Fix.Min(Rules.MaxElevation(type), _layElevation[v]));
            int slot = (v * MaxAmmoLines) + _loaded[v];
            if (!_trigger[v] || _sight == null || _reload[v] > 0 || _change[v] > 0 || _rounds[slot] == 0)
            {
                return;
            }
            Fix dispersion = Rules.DispersionRadians(_training[v]);
            Fix azimuth = dispersion * ((Two * rng.NextFix()) - Fix.One);
            Fix site = dispersion * ((Two * rng.NextFix()) - Fix.One);
            _rounds[slot]--;
            _shots[v]++;
            _reload[v] = Rules.ReloadTicks(type, HasLoader(v));
            ManualShot(v, type, pose, pose.HullYaw + _gunYaw[v] + azimuth, _elevation[v] + site, rng);
        }

        // Coup du tireur en contrôle direct : parabole dans le vide (T-S6-03), en segments de TrajectoryStep m jusqu'à MaxRange ou
        // au sol de la pose du tireur ; premier véhicule touché par la grille, puis ResolveShot et ApplyShot comme un coup de l'IA.
        private void ManualShot(int v, int type, in VehiclePose pose, Fix bearing, Fix elevation, Pcg32 rng)
        {
            FVec3 muzzle = Muzzle(type, Pivot(type, pose), pose, _gunYaw[v]);
            Fix speed = _sight.MuzzleVelocity(type, _loaded[v]);
            Fix horizontal = speed * FixMath.Cos(elevation), vertical = speed * FixMath.Sin(elevation);
            Fix c = FixMath.Cos(bearing), s = FixMath.Sin(bearing), ground = pose.Position.Z;
            FVec3 from = muzzle;
            for (Fix x = Fix.Zero; x < _sight.MaxRange && horizontal > Fix.One;)
            {
                x = Fix.Min(x + _sight.TrajectoryStep, _sight.MaxRange);
                Fix t = x / horizontal;
                Fix z = muzzle.Z + (vertical * t) - (_sight.Gravity * t * t / Two);
                var to = new FVec3(muzzle.X + (c * x), muzzle.Y + (s * x), z);
                bool landed = z <= ground;
                if (landed)
                {
                    to = from + ((to - from) * ((from.Z - ground) / (from.Z - z)));
                }
                if (_grid.Raycast(from, to, v, _defs, _geos, _poses, out int hitVehicle, out ArmorHit hit))
                {
                    ShellDefinition shell = _shells[_shellOfType[(type * MaxAmmoLines) + _loaded[v]]];
                    ShotResult result = Ballistics.ResolveShot(shell, muzzle, _geos[hitVehicle], _poses[hitVehicle], hit, _ballistics, rng, _componentHits, _crewHits);
                    _damage.ApplyShot(hitVehicle, result, _componentHits, _crewHits, rng);
                    _last[v] = new GunShot(_loaded[v], muzzle, hit.Point, hitVehicle, result.Outcome);
                    return;
                }
                from = to;
                if (landed)
                {
                    break;
                }
            }
            _last[v] = new GunShot(_loaded[v], muzzle, from, -1, default);
        }

        // Centre de rotation : centre de la tourelle, ou du véhicule sans tourelle, au niveau du sol.
        private FVec3 Pivot(int type, in VehiclePose pose)
        {
            VehicleGeometry g = _geometryOfType[type];
            if (!g.HasTurret)
            {
                return pose.Position;
            }
            Fix c = FixMath.Cos(pose.HullYaw), s = FixMath.Sin(pose.HullYaw);
            FVec2 o = g.TurretOffset;
            return pose.Position + new FVec3((c * o.X) - (s * o.Y), (s * o.X) + (c * o.Y), Fix.Zero);
        }

        private FVec3 Muzzle(int type, FVec3 pivot, in VehiclePose pose, Fix gunYaw)
        {
            FVec3 m = Rules.Muzzle(type);
            Fix yaw = pose.HullYaw + gunYaw;
            Fix c = FixMath.Cos(yaw), s = FixMath.Sin(yaw);
            return new FVec3(pivot.X + (c * m.X) - (s * m.Y), pivot.Y + (s * m.X) + (c * m.Y), pose.Position.Z + m.Z);
        }

        // Chargeur dédié valide : poste de chargeur qui n'est pas aussi tireur.
        private bool HasLoader(int v)
        {
            VehicleDefinition def = _defs[v];
            for (int s = 0; s < def.Crew.Count; s++)
            {
                CrewRole roles = def.Crew[s].Roles;
                if ((roles & CrewRole.Loader) != 0 && (roles & CrewRole.Gunner) == 0 && _damage.CrewStatusOf(v, s) == CrewStatus.Active)
                {
                    return true;
                }
            }
            return false;
        }

        private static Fix Wrap(Fix angle)
        {
            while (angle > Fix.Pi)
            {
                angle -= Fix.TwoPi;
            }
            while (angle <= -Fix.Pi)
            {
                angle += Fix.TwoPi;
            }
            return angle;
        }

        private int Check(int vehicle)
        {
            if ((uint)vehicle >= (uint)_damage.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, "véhicule inconnu");
            }
            return vehicle;
        }

        private int CheckArmed(int vehicle)
        {
            if (!_armed[Check(vehicle)])
            {
                throw new InvalidOperationException($"véhicule {vehicle} pas armé");
            }
            return vehicle;
        }
    }
}
