using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Scénario du banc de duel (T-S4-09), lu dans <c>data/base/units/duels.json</c> (schéma
    /// <c>data/schemas/duels.schema.json</c>) : deux lignes de soldats face à face sur terrain plat, à <see cref="DistanceM"/>.
    /// Immuable.
    /// </summary>
    public sealed class DuelScenario
    {
        /// <summary>Soldats au plus par camp (borne du schéma).</summary>
        public const int MaxSoldiersPerSide = 64;

        private static readonly string[] Keys =
        {
            "id", "distance_m", "spacing_m", "margin_m", "max_duration_s", "hit_points", "attacker", "defender", "certainty", "sources",
        };

        private DuelScenario(JsonValue entry)
        {
            for (int i = 0; i < entry.Count; i++)
            {
                if (Array.IndexOf(Keys, entry.NameAt(i)) < 0)
                {
                    throw entry.ValueAt(i).Error($"clé « {entry.NameAt(i)} » inconnue");
                }
            }
            Id = entry.Get("id").AsString();
            DistanceM = Number(entry, "distance_m", Fix.One, (Fix)1000);
            SpacingM = Number(entry, "spacing_m", Fix.FromRatio(1, 2), (Fix)50);
            MarginM = Number(entry, "margin_m", (Fix)5, (Fix)500);
            Fix duration = Number(entry, "max_duration_s", Fix.One, (Fix)3600);
            MaxTicks = (int)((duration * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2));
            JsonValue hp = entry.Get("hit_points");
            HitPoints = hp.AsInt() >= 1 && hp.AsInt() <= 1000 ? hp.AsInt() : throw hp.Error($"« hit_points » vaut {hp.AsInt()}, attendu entre 1 et 1000");
            Attacker = new DuelSide(entry.Get("attacker"), MaxSoldiersPerSide);
            Defender = new DuelSide(entry.Get("defender"), MaxSoldiersPerSide);
        }

        public string Id { get; }

        /// <summary>Distance entre les deux lignes, en m.</summary>
        public Fix DistanceM { get; }

        /// <summary>Écart entre deux soldats d'une ligne, en m.</summary>
        public Fix SpacingM { get; }

        /// <summary>Bord de carte autour des lignes, en m.</summary>
        public Fix MarginM { get; }

        /// <summary>Durée maximale d'un duel, en ticks : au-delà, duel nul.</summary>
        public int MaxTicks { get; }

        /// <summary>Points de vie de départ de chaque soldat.</summary>
        public int HitPoints { get; }

        /// <summary>Escouade 0, à l'ouest.</summary>
        public DuelSide Attacker { get; }

        /// <summary>Escouade 1, à <see cref="DistanceM"/> à l'est.</summary>
        public DuelSide Defender { get; }

        /// <summary>Lit un document <c>{"entries": [...]}</c> de scénarios ; une valeur invalide lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<DuelScenario> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<DuelScenario>.Load(reader, text, source, Parse);

        public static DuelScenario Parse(JsonValue entry) => new DuelScenario(entry);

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
    }
}
