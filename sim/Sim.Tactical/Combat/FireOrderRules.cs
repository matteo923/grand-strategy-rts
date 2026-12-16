using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Props;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Règles des ordres avancés (T-S6-06), lues dans <c>data/base/units/fire_orders.json</c> (schéma
    /// <c>data/schemas/fire_orders.schema.json</c>) : bornes du demi-angle d'un arc de tir et de la distance d'embuscade,
    /// couverture d'un soldat en garnison, rayon de recherche de la mise à couvert.
    /// </summary>
    public sealed class FireOrderRules
    {
        private static readonly string[] Keys =
            { "arc_half_angle_deg", "ambush_range_m", "garrison_cover", "take_cover_search_m", "default_arc_half_angle_deg",
                "default_ambush_range_m", "certainty", "sources" };

        private static readonly string[] Bounds = { "min", "max" };

        private FireOrderRules(JsonValue root)
        {
            CheckKeys(root, Keys);
            JsonValue arc = root.Get("arc_half_angle_deg");
            CheckKeys(arc, Bounds);
            MinArcDegrees = Int(arc, "min", 1, 180);
            MaxArcDegrees = Int(arc, "max", MinArcDegrees, 180);
            JsonValue ambush = root.Get("ambush_range_m");
            CheckKeys(ambush, Bounds);
            MinAmbushRange = Number(ambush, "min", Fix.One, (Fix)2000);
            MaxAmbushRange = Number(ambush, "max", MinAmbushRange, (Fix)2000);
            GarrisonCover = (CoverLevel)Int(root, "garrison_cover", 0, (int)CoverLevel.Heavy);
            TakeCoverSearch = Number(root, "take_cover_search_m", Fix.One, (Fix)200);
            DefaultArcDegrees = Int(root, "default_arc_half_angle_deg", MinArcDegrees, MaxArcDegrees);
            DefaultAmbushRange = Number(root, "default_ambush_range_m", MinAmbushRange, MaxAmbushRange);
        }

        /// <summary>Plus petit demi-angle d'un arc de tir, en degrés.</summary>
        public int MinArcDegrees { get; }

        /// <summary>Plus grand demi-angle d'un arc de tir, en degrés.</summary>
        public int MaxArcDegrees { get; }

        /// <summary>Plus petite distance d'ouverture du feu d'une embuscade, en m.</summary>
        public Fix MinAmbushRange { get; }

        /// <summary>Plus grande distance d'ouverture du feu d'une embuscade, en m.</summary>
        public Fix MaxAmbushRange { get; }

        /// <summary>Couverture d'un soldat en garnison, contre tout tireur.</summary>
        public CoverLevel GarrisonCover { get; }

        /// <summary>Rayon autour du point visé dans lequel la mise à couvert cherche un point de couverture libre, en m.</summary>
        public Fix TakeCoverSearch { get; }

        /// <summary>Demi-angle de l'arc donné par la barre d'ordres, en degrés (interface).</summary>
        public int DefaultArcDegrees { get; }

        /// <summary>Distance d'embuscade donnée par la barre d'ordres, en m (interface).</summary>
        public Fix DefaultAmbushRange { get; }

        public static FireOrderRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new FireOrderRules(reader.Parse(text, source));
        }

        private static void CheckKeys(JsonValue node, string[] keys)
        {
            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(keys, node.NameAt(i)) < 0)
                {
                    throw node.ValueAt(i).Error($"clé « {node.NameAt(i)} » inconnue");
                }
            }
        }

        private static int Int(JsonValue parent, string name, int min, int max)
        {
            JsonValue node = parent.Get(name);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {name} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }

        private static Fix Number(JsonValue parent, string name, Fix min, Fix max)
        {
            JsonValue node = parent.Get(name);
            Fix value = node.AsFix();
            if (value < min || value > max)
            {
                throw node.Error($"« {name} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
