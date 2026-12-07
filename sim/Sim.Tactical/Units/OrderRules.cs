using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Réglages des ordres (T-S3-05), lus dans <c>data/base/units/orders.json</c> (schéma
    /// <c>data/schemas/orders.schema.json</c>) : taille de la file d'ordres (Maj), distances de suivi, rayon de recherche
    /// de l'entrée d'un bâtiment. Lecture stricte (clé absente ou hors bornes : <see cref="JsonDataException"/>). Immuable.
    /// </summary>
    public sealed class OrderRules
    {
        private OrderRules(JsonValue root)
        {
            QueueCapacity = Int(root, "queue_capacity", 1, 64);
            FollowDistance = Number(root, "follow_distance_m", Fix.FromRatio(1, 2), (Fix)50);
            FollowRepath = Number(root, "follow_repath_m", Fix.FromRatio(1, 10), (Fix)50);
            GarrisonEntranceRadius = Int(root, "garrison_entrance_radius_m", 1, 64);
        }

        /// <summary>Ordres en attente au plus par unité, derrière l'ordre en cours.</summary>
        public int QueueCapacity { get; }

        /// <summary>Distance (m) à laquelle l'unité qui suit s'arrête derrière sa cible.</summary>
        public Fix FollowDistance { get; }

        /// <summary>Déplacement (m) de la cible au-delà duquel l'unité qui suit redemande un chemin.</summary>
        public Fix FollowRepath { get; }

        /// <summary>Rayon (en anneaux de cellules de 1 m) de la recherche de l'entrée d'un bâtiment.</summary>
        public int GarrisonEntranceRadius { get; }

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

        private static int Int(JsonValue parent, string key, int min, int max)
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
