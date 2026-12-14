using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles des dégâts des véhicules (T-S5-04), lues dans <c>data/base/vehicles/damage.json</c> (schéma
    /// <c>data/schemas/damage.schema.json</c>) : points de vie et durée de réparation par nature de composant, dégâts par
    /// impact, mort d'un équipier touché, explosion des munitions selon le rangement de chaque véhicule, incendie, abandon,
    /// remorquage, capture. Durées converties en ticks (<see cref="SoldierMovement.TicksPerSecond"/>). Contrôles que le schéma
    /// n'exprime pas : min ≤ max, véhicule connu et cité au plus une fois. Immuable.
    /// </summary>
    public sealed class DamageRules
    {
        private static readonly string[] RootKeys =
        {
            "component_hit_points", "hit_damage", "crew_kill_chance", "ammo_explosion_chance", "ammo_stowage", "fire_chance",
            "fire_burn_out_s", "abandon", "repair_s", "repair_crew_min", "tow_max_distance_m", "capture", "certainty", "sources",
        };

        private static readonly string[] ComponentNames = { "engine", "transmission", "fuel_tank", "ammo_rack", "main_gun", "tracks", "wheels", "radio" };
        private static readonly string[] StowageNames = { "protected", "exposed" };
        private static readonly string[] RoleNames = { "commander", "gunner", "loader", "driver", "radio_operator", "crewman" };

        private readonly int[] _hitPoints = new int[ComponentNames.Length];
        private readonly int[] _repairTicks = new int[ComponentNames.Length];
        private readonly Fix[] _explosion;

        private DamageRules(JsonValue root, DataRegistry<VehicleDefinition> vehicles)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            PerComponent(root.Get("component_hit_points"), _hitPoints, 1);
            PerComponent(root.Get("repair_s"), _repairTicks, SoldierMovement.TicksPerSecond);
            JsonValue damage = root.Get("hit_damage");
            VehicleJson.OnlyKeys(damage, new[] { "min", "max" });
            MinHitDamage = Integer(damage, "min", 0, 10000);
            MaxHitDamage = Integer(damage, "max", MinHitDamage, 10000);
            CrewKillChance = VehicleJson.Number(root, "crew_kill_chance", Fix.Zero, Fix.One);

            JsonValue chances = root.Get("ammo_explosion_chance");
            VehicleJson.OnlyKeys(chances, StowageNames);
            var byStowage = new Fix[StowageNames.Length];
            for (int i = 0; i < StowageNames.Length; i++)
            {
                byStowage[i] = VehicleJson.Number(chances, StowageNames[i], Fix.Zero, Fix.One);
            }
            _explosion = new Fix[vehicles.Count];
            var seen = new bool[vehicles.Count];
            JsonValue stowage = root.Get("ammo_stowage");
            for (int i = 0; i < stowage.Count; i++)
            {
                JsonValue entry = stowage[i];
                VehicleJson.OnlyKeys(entry, new[] { "vehicle", "stowage" });
                JsonValue id = entry.Get("vehicle");
                if (!vehicles.TryGetIndex(id.AsString(), out int v))
                {
                    throw id.Error($"véhicule « {id.AsString()} » inconnu");
                }
                if (seen[v])
                {
                    throw id.Error($"véhicule « {id.AsString()} » cité deux fois");
                }
                seen[v] = true;
                _explosion[v] = byStowage[VehicleJson.Enum(entry.Get("stowage"), StowageNames, "rangement")];
            }

            FireChance = VehicleJson.Number(root, "fire_chance", Fix.Zero, Fix.One);
            FireBurnOutTicks = Integer(root, "fire_burn_out_s", 1, 3600) * SoldierMovement.TicksPerSecond;
            JsonValue abandon = root.Get("abandon");
            VehicleJson.OnlyKeys(abandon, new[] { "out_of_action", "key_roles" });
            AbandonOutOfAction = Integer(abandon, "out_of_action", 1, 16);
            JsonValue roles = abandon.Get("key_roles");
            for (int i = 0; i < roles.Count; i++)
            {
                AbandonKeyRoles |= (CrewRole)(1 << VehicleJson.Enum(roles[i], RoleNames, "fonction"));
            }
            RepairCrewMin = Integer(root, "repair_crew_min", 1, 16);
            TowMaxDistanceM = VehicleJson.Number(root, "tow_max_distance_m", Fix.Zero, (Fix)100);
            JsonValue capture = root.Get("capture");
            VehicleJson.OnlyKeys(capture, new[] { "radius_m", "time_s" });
            CaptureRadiusM = VehicleJson.Number(capture, "radius_m", Fix.Zero, (Fix)1000);
            CaptureTicks = Integer(capture, "time_s", 1, 3600) * SoldierMovement.TicksPerSecond;
        }

        /// <summary>Points de vie perdus par un composant touché : tirage uniforme entre ce minimum…</summary>
        public int MinHitDamage { get; }

        /// <summary>… et ce maximum (inclus).</summary>
        public int MaxHitDamage { get; }

        /// <summary>Probabilité qu'un équipier touché soit tué (sinon blessé).</summary>
        public Fix CrewKillChance { get; }

        /// <summary>Probabilité qu'un réservoir ou un moteur touché prenne feu.</summary>
        public Fix FireChance { get; }

        /// <summary>Durée de l'incendie avant l'épave, en ticks.</summary>
        public int FireBurnOutTicks { get; }

        /// <summary>Équipiers hors de combat (blessés ou tués) qui déclenchent l'abandon.</summary>
        public int AbandonOutOfAction { get; }

        /// <summary>Fonctions dont la mort déclenche l'abandon.</summary>
        public CrewRole AbandonKeyRoles { get; }

        /// <summary>Équipiers valides nécessaires pour réparer sans équipe extérieure.</summary>
        public int RepairCrewMin { get; }

        /// <summary>Distance horizontale au plus pour atteler, en m.</summary>
        public Fix TowMaxDistanceM { get; }

        /// <summary>Rayon de présence pour la capture, en m.</summary>
        public Fix CaptureRadiusM { get; }

        /// <summary>Présence ennemie exclusive nécessaire à la capture, en ticks.</summary>
        public int CaptureTicks { get; }

        public int ComponentHitPoints(ComponentKind kind) => _hitPoints[(int)kind];

        /// <summary>Durée de réparation d'un composant détruit, en ticks.</summary>
        public int RepairTicks(ComponentKind kind) => _repairTicks[(int)kind];

        /// <summary>Probabilité d'explosion des munitions touchées du véhicule de rang <paramref name="vehicleType"/> (0 : non cité).</summary>
        public Fix AmmoExplosionChance(int vehicleType) => _explosion[vehicleType];

        /// <summary>Lit les règles ; les véhicules cités sont cherchés dans <paramref name="vehicles"/>.</summary>
        public static DamageRules Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles)
        {
            if (reader == null || vehicles == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(vehicles));
            }
            return new DamageRules(reader.Parse(text, source), vehicles);
        }

        private static void PerComponent(JsonValue node, int[] output, int scale)
        {
            VehicleJson.OnlyKeys(node, ComponentNames);
            for (int i = 0; i < ComponentNames.Length; i++)
            {
                output[i] = Integer(node, ComponentNames[i], 1, 10000) * scale;
            }
        }

        private static int Integer(JsonValue parent, string key, int min, int max)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
