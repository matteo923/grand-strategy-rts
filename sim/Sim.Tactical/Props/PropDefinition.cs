using Core.Data;
using Sim.Tactical.Map;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Type de décor (T-S2-02), lu dans <c>data/base/props/props.json</c> (schéma <c>data/schemas/props.schema.json</c>) :
    /// points de vie, niveau de couverture, hauteur en centimètres et deux drapeaux, bloque la vue et bloque le passage,
    /// rangés dans un <see cref="BlockerFlags"/> comme les obstacles de <see cref="TacticalMap"/>. Immuable.
    /// Les décors posés sur la carte sont dans <see cref="PropLayer"/>.
    /// </summary>
    public sealed class PropDefinition
    {
        private PropDefinition(string id, string nameKey, int hitPoints, CoverLevel cover, int heightCm, BlockerFlags blockers)
        {
            Id = id;
            NameKey = nameKey;
            HitPoints = hitPoints;
            Cover = cover;
            HeightCm = heightCm;
            Blockers = blockers;
        }

        public string Id { get; }

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameKey { get; }

        /// <summary>Points de vie d'un décor neuf (au moins 1).</summary>
        public int HitPoints { get; }

        public CoverLevel Cover { get; }

        /// <summary>Hauteur au-dessus du sol, en centimètres (comme les hauteurs de <see cref="TacticalMap"/>).</summary>
        public int HeightCm { get; }

        /// <summary><see cref="BlockerFlags.Vision"/> si le décor bloque la vue, <see cref="BlockerFlags.Movement"/> s'il bloque le passage.</summary>
        public BlockerFlags Blockers { get; }

        /// <summary>Lit un document <c>{"entries": [...]}</c> de types de décors ; une valeur hors bornes lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<PropDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<PropDefinition>.Load(reader, text, source, Parse);

        /// <summary>Construit un type depuis une entrée JSON (identifiant compris).</summary>
        public static PropDefinition Parse(JsonValue entry)
        {
            BlockerFlags blockers = BlockerFlags.None;
            if (entry.Get("blocks_vision").AsBool())
            {
                blockers |= BlockerFlags.Vision;
            }
            if (entry.Get("blocks_movement").AsBool())
            {
                blockers |= BlockerFlags.Movement;
            }
            return new PropDefinition(
                entry.Get("id").AsString(),
                entry.Get("name").AsString(),
                PropJson.Int(entry, "hit_points", 1, int.MaxValue),
                (CoverLevel)PropJson.Int(entry, "cover", (int)CoverLevel.None, (int)CoverLevel.Heavy),
                PropJson.Int(entry, "height_cm", 0, int.MaxValue),
                blockers);
        }
    }
}
