using System;
using System.Collections.Generic;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Règles des blessures et des soins (T-S4-06), lues dans <c>data/base/units/wounds.json</c> (schéma
    /// <c>data/schemas/wounds.schema.json</c>). Durées converties en ticks (<see cref="SoldierMovement.TicksPerSecond"/>).
    /// Immuable.
    /// </summary>
    public sealed class WoundRules
    {
        private static readonly string[] RootKeys = { "light", "severe", "medic", "evacuation_radius_m", "certainty", "sources" };

        private WoundRules(JsonValue root, MovementRules roles)
        {
            Keys(root, RootKeys);
            JsonValue light = root.Get("light");
            Keys(light, new[] { "hit_factor" });
            LightHitFactor = Number(light, "hit_factor", Fix.Zero, Fix.One);
            JsonValue severe = root.Get("severe");
            Keys(severe, new[] { "bleed_hp_per_s", "bleed_out_s" });
            BleedHitPointsPerSecond = Integer(severe, "bleed_hp_per_s", 1, 1000);
            BleedOutSeconds = Integer(severe, "bleed_out_s", 1, 3600);
            JsonValue medic = root.Get("medic");
            Keys(medic, new[] { "role", "treat_s", "range_m" });
            JsonValue role = medic.Get("role");
            try
            {
                MedicRole = roles.RoleIndexOf(role.AsString());
            }
            catch (KeyNotFoundException)
            {
                throw role.Error($"medic.role : rôle « {role.AsString()} » inconnu");
            }
            Fix treat = Number(medic, "treat_s", Fix.FromRatio(1, 20), (Fix)600);
            TreatTicks = Math.Max(1, (int)((treat * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2)));
            MedicRange = Number(medic, "range_m", Fix.FromRatio(1, 10), (Fix)100);
            EvacuationRadius = Number(root, "evacuation_radius_m", Fix.FromRatio(1, 10), (Fix)1000);
        }

        /// <summary>Multiplicateur de la précision d'un blessé léger.</summary>
        public Fix LightHitFactor { get; }

        /// <summary>Points de vie perdus chaque seconde par un blessé grave non soigné.</summary>
        public int BleedHitPointsPerSecond { get; }

        /// <summary>Délai de la mort d'un blessé grave non soigné, en s.</summary>
        public int BleedOutSeconds { get; }

        /// <summary>Points de vie d'un blessé grave au moment de la blessure (au plus) : réserve de <see cref="BleedOutSeconds"/> s.</summary>
        public int SevereHitPoints => BleedOutSeconds * BleedHitPointsPerSecond;

        /// <summary>Durée d'un soin, en ticks.</summary>
        public int TreatTicks { get; }

        /// <summary>Distance maximale entre le médecin et son blessé, en m.</summary>
        public Fix MedicRange { get; }

        /// <summary>Rôle des médecins (rang dans le registre des rôles).</summary>
        public int MedicRole { get; }

        /// <summary>Rayon autour du point d'évacuation d'un camp, en m.</summary>
        public Fix EvacuationRadius { get; }

        public static WoundRules Load(IJsonReader reader, string text, string source, MovementRules roles)
        {
            if (reader == null || roles == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(roles));
            }
            return new WoundRules(reader.Parse(text, source), roles);
        }

        private static void Keys(JsonValue node, string[] keys)
        {
            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(keys, node.NameAt(i)) < 0)
                {
                    throw node.ValueAt(i).Error($"clé « {node.NameAt(i)} » inconnue");
                }
            }
        }

        private static Fix Number(JsonValue parent, string key, Fix min, Fix max)
        {
            JsonValue node = parent.Get(key);
            Fix value = node.AsFix();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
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
