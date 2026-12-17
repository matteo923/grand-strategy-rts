using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles de la vue de tireur et de pilote (T-S6-03), lues dans <c>data/base/vehicles/gun_sight.json</c> : vitesse initiale de
    /// chaque ligne de dotation (chute de l'obus tiré en contrôle direct), pesanteur, tracé du coup en segments, estimation de
    /// distance, grossissements et repères de la lunette, pilote (point visé devant, braquage). Toutes les valeurs : <c>incertain</c>.
    /// </summary>
    public sealed class GunSightRules
    {
        private static readonly string[] RootKeys =
        {
            "gravity_m_s2", "magnifications", "range_step_m", "range_cone_deg", "max_range_m", "trajectory_step_m", "drop_marks_m",
            "drive_lookahead_m", "drive_steer_deg", "guns", "certainty", "sources",
        };

        private static readonly string[] GunKeys = { "vehicle", "muzzle_velocity_m_s" };

        private readonly Fix[] _velocity;
        private readonly Fix[] _magnifications;
        private readonly Fix[] _dropMarks;

        private GunSightRules(JsonValue root, DataRegistry<VehicleDefinition> vehicles)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            Gravity = VehicleJson.Number(root, "gravity_m_s2", Fix.FromRatio(1, 10), (Fix)30);
            _magnifications = Increasing(root, "magnifications", Fix.One, (Fix)20);
            RangeStep = VehicleJson.Number(root, "range_step_m", Fix.One, (Fix)500);
            RangeCone = VehicleJson.Number(root, "range_cone_deg", Fix.FromRatio(1, 10), (Fix)45) * Fix.Pi / (Fix)180;
            MaxRange = VehicleJson.Number(root, "max_range_m", (Fix)100, (Fix)10000);
            TrajectoryStep = VehicleJson.Number(root, "trajectory_step_m", (Fix)10, (Fix)1000);
            _dropMarks = Increasing(root, "drop_marks_m", Fix.One, (Fix)10000);
            DriveLookahead = VehicleJson.Number(root, "drive_lookahead_m", Fix.One, (Fix)200);
            DriveSteer = VehicleJson.Number(root, "drive_steer_deg", Fix.One, (Fix)180) * Fix.Pi / (Fix)180;

            int types = vehicles.Count;
            _velocity = new Fix[types * VehicleGunnery.MaxAmmoLines];
            var seen = new bool[types];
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
                VehicleWeapon gun = GunneryRules.MainGun(vehicles[v]);
                if (seen[v] || gun == null)
                {
                    throw id.Error(seen[v] ? $"véhicule « {id.AsString()} » cité deux fois" : $"véhicule « {id.AsString()} » sans canon");
                }
                seen[v] = true;
                JsonValue speeds = entry.Get("muzzle_velocity_m_s");
                if (speeds.Count != gun.AmmoCount || gun.AmmoCount > VehicleGunnery.MaxAmmoLines)
                {
                    throw speeds.Error($"« muzzle_velocity_m_s » : {gun.AmmoCount} valeurs attendues, une par ligne de dotation");
                }
                for (int a = 0; a < speeds.Count; a++)
                {
                    Fix speed = speeds[a].AsFix();
                    if (speed < (Fix)50 || speed > (Fix)2000)
                    {
                        throw speeds[a].Error($"vitesse initiale {speed} hors de [50, 2000] m/s");
                    }
                    _velocity[(v * VehicleGunnery.MaxAmmoLines) + a] = speed;
                }
            }
            for (int v = 0; v < types; v++)
            {
                if (!seen[v] && GunneryRules.MainGun(vehicles[v]) != null)
                {
                    throw guns.Error($"véhicule à canon « {vehicles.IdAt(v)} » sans vitesses initiales");
                }
            }
        }

        /// <summary>Pesanteur, en m/s².</summary>
        public Fix Gravity { get; }

        /// <summary>Pas de l'estimation de distance, en m.</summary>
        public Fix RangeStep { get; }

        /// <summary>Demi-angle autour de l'axe du canon où la distance d'un ennemi est estimée, en radians.</summary>
        public Fix RangeCone { get; }

        /// <summary>Portée maximale du tracé d'un coup et de l'estimation, en m.</summary>
        public Fix MaxRange { get; }

        /// <summary>Longueur horizontale d'un segment du tracé, en m.</summary>
        public Fix TrajectoryStep { get; }

        /// <summary>Distance du point visé par le pilote devant le véhicule, en m.</summary>
        public Fix DriveLookahead { get; }

        /// <summary>Braquage maximal du pilote (axe plein), en radians.</summary>
        public Fix DriveSteer { get; }

        public int MagnificationCount => _magnifications.Length;

        public Fix Magnification(int index) => _magnifications[index];

        public int DropMarkCount => _dropMarks.Length;

        /// <summary>Distance du repère <paramref name="index"/> de la lunette, en m.</summary>
        public Fix DropMark(int index) => _dropMarks[index];

        /// <summary>Vitesse initiale de la ligne <paramref name="line"/> de la dotation du type <paramref name="vehicleType"/>, en m/s.</summary>
        public Fix MuzzleVelocity(int vehicleType, int line) => _velocity[(vehicleType * VehicleGunnery.MaxAmmoLines) + line];

        /// <summary>Chute de l'obus à la distance horizontale <paramref name="range"/> m : g·d²/(2v²), en m (tir tendu).</summary>
        public Fix Drop(Fix velocity, Fix range) => Gravity * range / ((Fix)2 * velocity) * range / velocity;

        /// <summary>
        /// Angle sous l'axe du canon (radians, petits angles) du repère de distance <paramref name="range"/> : chute / distance.
        /// Viser la cible avec ce repère élève le canon d'autant ; le coup retombe alors sur la cible.
        /// </summary>
        public Fix DropAngle(Fix velocity, Fix range) => range <= Fix.Zero ? Fix.Zero : Drop(velocity, range) / range;

        /// <summary>Lit les règles ; les véhicules cités sont cherchés dans <paramref name="vehicles"/>.</summary>
        public static GunSightRules Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles)
        {
            if (reader == null || vehicles == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(vehicles));
            }
            return new GunSightRules(reader.Parse(text, source), vehicles);
        }

        private static Fix[] Increasing(JsonValue root, string key, Fix min, Fix max)
        {
            JsonValue list = root.Get(key);
            if (list.Count == 0)
            {
                throw list.Error($"« {key} » vide");
            }
            var values = new Fix[list.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = list[i].AsFix();
                if (values[i] < min || values[i] > max || (i > 0 && values[i] <= values[i - 1]))
                {
                    throw list[i].Error($"« {key} » : valeurs croissantes entre {min} et {max} attendues");
                }
            }
            return values;
        }
    }
}
