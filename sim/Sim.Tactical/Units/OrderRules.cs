using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Règles des ordres (T-S3-05), lues dans <c>data/base/units/orders.json</c> (schéma
    /// <c>data/schemas/orders.schema.json</c>) : distance de suivi et de recalcul, capacité de la file, écart des
    /// emplacements de garnison.
    /// </summary>
    public sealed class OrderRules
    {
        private static readonly string[] Keys =
            { "follow_distance_m", "follow_repath_m", "queue_capacity", "garrison_spacing_m", "certainty", "sources" };

        private OrderRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            FollowDistance = Number(root, "follow_distance_m", Fix.FromRatio(1, 2), (Fix)50);
            FollowRepath = Number(root, "follow_repath_m", Fix.FromRatio(1, 2), (Fix)50);
            QueueCapacity = Integer(root, "queue_capacity", 2, 64);
            GarrisonSpacing = Integer(root, "garrison_spacing_m", 1, 16);
        }

        /// <summary>Un soldat qui en suit un autre s'arrête à cette distance de lui, en m.</summary>
        public Fix FollowDistance { get; }

        /// <summary>Nouveau chemin quand la cible s'est éloignée de plus de cette distance (m) du dernier but.</summary>
        public Fix FollowRepath { get; }

        /// <summary>Ordres en attente au plus par soldat.</summary>
        public int QueueCapacity { get; }

        /// <summary>Écart entre deux emplacements de garnison, en cellules le long du tour d'une maison.</summary>
        public int GarrisonSpacing { get; }

        public static OrderRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new OrderRules(reader.Parse(text, source));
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
                throw node.Error($"{key} : entier entre {min} et {max} attendu");
            }
            return value;
        }
    }
}
