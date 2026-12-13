using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>Lecture commune des données de véhicules et d'obus (T-S5-01) : énumérations par nom, nombres bornés.</summary>
    internal static class VehicleJson
    {
        /// <summary>Rang de la chaîne <paramref name="node"/> dans <paramref name="names"/> ; erreur localisée sinon.</summary>
        internal static int Enum(JsonValue node, string[] names, string what)
        {
            int i = Array.IndexOf(names, node.AsString());
            if (i < 0)
            {
                throw node.Error($"{what} « {node.AsString()} » inconnu");
            }
            return i;
        }

        internal static Fix Number(JsonValue parent, string key, Fix min, Fix max)
        {
            JsonValue node = parent.Get(key);
            Fix value = node.AsFix();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }

        internal static int Positive(JsonValue parent, string key)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < 1)
            {
                throw node.Error($"« {key} » vaut {value}, attendu au moins 1");
            }
            return value;
        }

        /// <summary>Refuse toute clé de <paramref name="node"/> hors de <paramref name="allowed"/>.</summary>
        internal static void OnlyKeys(JsonValue node, string[] allowed)
        {
            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(allowed, node.NameAt(i)) < 0)
                {
                    throw node.ValueAt(i).Error($"clé « {node.NameAt(i)} » inattendue (attendu : {string.Join(", ", allowed)})");
                }
            }
        }
    }
}
