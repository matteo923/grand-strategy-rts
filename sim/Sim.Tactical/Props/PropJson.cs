using Core.Data;

namespace Sim.Tactical.Props
{
    /// <summary>Lecture bornée des champs des décors et bâtiments (T-S2-02) : erreur « fichier:ligne:colonne ».</summary>
    internal static class PropJson
    {
        internal static int Int(JsonValue entry, string key, int min, int max)
        {
            JsonValue node = entry.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
