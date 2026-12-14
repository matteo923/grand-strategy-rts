using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles de la tourelle et du tir des véhicules (T-S5-06), lues dans <c>data/base/vehicles/gunnery.json</c> (schéma
    /// <c>data/schemas/gunnery.schema.json</c>) : temps de visée et dispersion selon l'entraînement du tireur, changement
    /// d'obus, tolérance de pointage, prolongement du tir ; par canon : rotation, arc, élévation, rechargement avec ou sans
    /// chargeur dédié, bouche du canon. Angles convertis en radians, durées en ticks
    /// (<see cref="SoldierMovement.TicksPerSecond"/>). Contrôles que le schéma n'exprime pas : chaque véhicule portant un canon
    /// cité exactement une fois (jamais un véhicule sans canon), élévation minimale au plus la maximale, visée et dispersion
    /// au plus longues sans entraînement, rechargement sans chargeur au moins aussi long qu'avec. Immuable.
    /// </summary>
    public sealed class GunneryRules
    {
        private static readonly string[] RootKeys =
        {
            "aim_time_s", "dispersion_mrad", "shell_change_s", "laid_tolerance_deg", "trace_beyond_m", "guns", "certainty", "sources",
        };

        private static readonly string[] TrainingKeys = { "training_0", "training_100" };
        private static readonly string[] GunKeys = { "vehicle", "traverse_deg_s", "arc_deg", "elevation_deg", "reload_s", "muzzle_m" };
        private static readonly Fix Tps = (Fix)SoldierMovement.TicksPerSecond;

        private readonly int _aimUntrained;
        private readonly int _aimTrained;
        private readonly Fix _dispersionUntrained;
        private readonly Fix _dispersionTrained;
        private readonly bool[] _hasGun;
        private readonly Fix[] _traverse;
        private readonly Fix[] _arc;
        private readonly Fix[] _minElevation;
        private readonly Fix[] _maxElevation;
        private readonly int[] _reloadLoader;
        private readonly int[] _reloadAlone;
        private readonly FVec3[] _muzzle;

        private GunneryRules(JsonValue root, DataRegistry<VehicleDefinition> vehicles)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            JsonValue aim = root.Get("aim_time_s");
            VehicleJson.OnlyKeys(aim, TrainingKeys);
            _aimUntrained = Ticks(VehicleJson.Number(aim, "training_0", Fix.Zero, (Fix)60));
            _aimTrained = Ticks(VehicleJson.Number(aim, "training_100", Fix.Zero, (Fix)60));
            JsonValue dispersion = root.Get("dispersion_mrad");
            VehicleJson.OnlyKeys(dispersion, TrainingKeys);
            _dispersionUntrained = VehicleJson.Number(dispersion, "training_0", Fix.Zero, (Fix)100) / (Fix)1000;
            _dispersionTrained = VehicleJson.Number(dispersion, "training_100", Fix.Zero, (Fix)100) / (Fix)1000;
            if (_aimTrained > _aimUntrained || _dispersionTrained > _dispersionUntrained)
            {
                throw (_aimTrained > _aimUntrained ? aim : dispersion).Error("l'entraînement maximal ne peut pas viser plus longtemps ni disperser plus");
            }
            ShellChangeTicks = Ticks(VehicleJson.Number(root, "shell_change_s", Fix.Zero, (Fix)60));
            LaidTolerance = Radians(VehicleJson.Number(root, "laid_tolerance_deg", Fix.FromRatio(1, 100), (Fix)10));
            TraceBeyondMetres = VehicleJson.Number(root, "trace_beyond_m", Fix.Zero, (Fix)5000);

            int types = vehicles.Count;
            _hasGun = new bool[types];
            _traverse = new Fix[types];
            _arc = new Fix[types];
            _minElevation = new Fix[types];
            _maxElevation = new Fix[types];
            _reloadLoader = new int[types];
            _reloadAlone = new int[types];
            _muzzle = new FVec3[types];
            JsonValue guns = root.Get("guns");
            for (int i = 0; i < guns.Count; i++)
            {
                JsonValue entry = guns[i];
                VehicleJson.OnlyKeys(entry, GunKeys);
                JsonValue id = entry.Get("vehicle");
                if (!vehicles.TryGetIndex(id.AsString(), out int v))
                {
                    throw id.Error($"véhicule « {id.AsString()} » inconnu");
                }
                if (_hasGun[v] || MainGun(vehicles[v]) == null)
                {
                    throw id.Error(_hasGun[v] ? $"véhicule « {id.AsString()} » cité deux fois" : $"véhicule « {id.AsString()} » sans canon");
                }
                _hasGun[v] = true;
                _traverse[v] = Radians(VehicleJson.Number(entry, "traverse_deg_s", Fix.FromRatio(1, 10), (Fix)360));
                _arc[v] = Radians(VehicleJson.Number(entry, "arc_deg", Fix.Zero, (Fix)360));
                JsonValue elevation = entry.Get("elevation_deg");
                VehicleJson.OnlyKeys(elevation, new[] { "min", "max" });
                Fix min = VehicleJson.Number(elevation, "min", (Fix)(-90), (Fix)90);
                Fix max = VehicleJson.Number(elevation, "max", min, (Fix)90);
                _minElevation[v] = Radians(min);
                _maxElevation[v] = Radians(max);
                JsonValue reload = entry.Get("reload_s");
                VehicleJson.OnlyKeys(reload, new[] { "loader", "no_loader" });
                Fix loader = VehicleJson.Number(reload, "loader", Fix.FromRatio(1, 20), (Fix)120);
                _reloadLoader[v] = Math.Max(1, Ticks(loader));
                _reloadAlone[v] = Math.Max(1, Ticks(VehicleJson.Number(reload, "no_loader", loader, (Fix)120)));
                JsonValue muzzle = entry.Get("muzzle_m");
                if (muzzle.Count != 3)
                {
                    throw muzzle.Error("« muzzle_m » : trois composantes attendues");
                }
                _muzzle[v] = new FVec3(muzzle[0].AsFix(), muzzle[1].AsFix(), muzzle[2].AsFix());
            }
            for (int v = 0; v < types; v++)
            {
                if (!_hasGun[v] && MainGun(vehicles[v]) != null)
                {
                    throw guns.Error($"véhicule à canon « {vehicles.IdAt(v)} » sans règles de tir");
                }
            }
        }

        /// <summary>Durée d'un changement d'obus, en ticks.</summary>
        public int ShellChangeTicks { get; }

        /// <summary>Écart de pointage en azimut au-delà duquel la visée recommence, en radians.</summary>
        public Fix LaidTolerance { get; }

        /// <summary>Prolongement du tir au-delà du point visé, en m.</summary>
        public Fix TraceBeyondMetres { get; }

        /// <summary>Vrai si le véhicule de rang <paramref name="vehicleType"/> porte un canon (règles de tir présentes).</summary>
        public bool HasGun(int vehicleType) => _hasGun[vehicleType];

        /// <summary>Vitesse de rotation de la tourelle ou du canon sur son affût, en rad/s.</summary>
        public Fix TraverseRate(int vehicleType) => _traverse[vehicleType];

        /// <summary>Arc de pointage en azimut, en radians (2π : tourelle complète).</summary>
        public Fix Arc(int vehicleType) => _arc[vehicleType];

        public Fix MinElevation(int vehicleType) => _minElevation[vehicleType];

        public Fix MaxElevation(int vehicleType) => _maxElevation[vehicleType];

        /// <summary>Rechargement, en ticks, avec un chargeur dédié valide (<paramref name="loader"/>) ou sans.</summary>
        public int ReloadTicks(int vehicleType, bool loader) => loader ? _reloadLoader[vehicleType] : _reloadAlone[vehicleType];

        /// <summary>Bouche du canon pointé droit devant : x avant, y gauche depuis le centre de la tourelle (ou du véhicule), z au-dessus du sol, en m.</summary>
        public FVec3 Muzzle(int vehicleType) => _muzzle[vehicleType];

        /// <summary>Temps de visée, en ticks, d'un tireur d'entraînement <paramref name="training"/> (0 à 100), interpolé et arrondi.</summary>
        public int AimTicks(int training)
        {
            CheckTraining(training);
            return _aimUntrained - ((((_aimUntrained - _aimTrained) * training) + 50) / 100);
        }

        /// <summary>Demi-largeur de l'écart angulaire, en radians, d'un tireur d'entraînement <paramref name="training"/>.</summary>
        public Fix DispersionRadians(int training)
        {
            CheckTraining(training);
            return _dispersionUntrained - ((_dispersionUntrained - _dispersionTrained) * (Fix)training / (Fix)100);
        }

        /// <summary>Canon principal du véhicule : sa première arme à obus, ou <c>null</c>.</summary>
        public static VehicleWeapon MainGun(VehicleDefinition vehicle)
        {
            for (int i = 0; i < vehicle.Weapons.Count; i++)
            {
                if (vehicle.Weapons[i].IsGun)
                {
                    return vehicle.Weapons[i];
                }
            }
            return null;
        }

        /// <summary>Lit les règles ; les véhicules cités sont cherchés dans <paramref name="vehicles"/>.</summary>
        public static GunneryRules Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles)
        {
            if (reader == null || vehicles == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(vehicles));
            }
            return new GunneryRules(reader.Parse(text, source), vehicles);
        }

        private static void CheckTraining(int training)
        {
            if ((uint)training > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(training), training, "entraînement de 0 à 100");
            }
        }

        private static int Ticks(Fix seconds) => (int)Fix.Floor((seconds * Tps) + Fix.FromRatio(1, 2));

        private static Fix Radians(Fix degrees) => degrees * Fix.Pi / (Fix)180;
    }
}
