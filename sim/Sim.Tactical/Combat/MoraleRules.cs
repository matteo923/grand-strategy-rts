using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Règles de la suppression, du moral et de la vétérance (T-S4-05), lues dans <c>data/base/units/morale.json</c> (schéma
    /// <c>data/schemas/morale.schema.json</c>). Durées et vitesses converties en ticks (<see cref="SoldierMovement.TicksPerSecond"/>).
    /// Immuable.
    /// </summary>
    public sealed class MoraleRules
    {
        private static readonly string[] RootKeys = { "suppression", "veterancy_hit", "morale", "certainty", "sources" };

        private static readonly string[] SuppressionKeys =
        {
            "max", "near_miss_radius_m", "miss_spread_m", "hit_weight", "decay_delay_s", "decay_per_s", "decay_per_s_leader",
            "leader_radius_m", "tense", "pinned", "panic_threshold", "squad_pinned_fraction",
        };

        private static readonly string[] MoraleKeys =
        {
            "max", "soldier_killed", "leader_killed", "wounded", "explosion", "max_loss_per_s", "out_of_fire_s", "recovery_per_s",
            "recovery_leader_per_s", "shaken", "broken", "surrender", "surround_radius_m", "surround_quadrants",
        };

        private static readonly string[] ThresholdKeys = { "threshold", "hit_factor" };

        private static readonly Fix Big = (Fix)1000;

        private readonly Fix[] _veterancy;
        private readonly Fix _tenseFactor;
        private readonly Fix _pinnedFactor;
        private readonly Fix _hitWeight;
        private readonly Fix _shaken;
        private readonly Fix _broken;

        private MoraleRules(JsonValue root)
        {
            Keys(root, RootKeys);
            JsonValue s = root.Get("suppression");
            Keys(s, SuppressionKeys);
            MaxSuppression = Number(s, "max", Fix.One, Big);
            NearMissRadius = Number(s, "near_miss_radius_m", Fix.FromRatio(1, 10), (Fix)50);
            MissSpread = Number(s, "miss_spread_m", Fix.Zero, (Fix)50);
            _hitWeight = Number(s, "hit_weight", Fix.Zero, Fix.One);
            DecayDelayTicks = Ticks(Number(s, "decay_delay_s", Fix.Zero, (Fix)60));
            DecayPerTick = PerTick(Number(s, "decay_per_s", Fix.FromRatio(1, 10), Big));
            DecayPerTickLeader = PerTick(Number(s, "decay_per_s_leader", Fix.FromRatio(1, 10), Big));
            LeaderRadius = Number(s, "leader_radius_m", Fix.Zero, (Fix)100);
            JsonValue tense = s.Get("tense"), pinned = s.Get("pinned");
            Keys(tense, ThresholdKeys);
            Keys(pinned, ThresholdKeys);
            TenseThreshold = Number(tense, "threshold", Fix.Zero, Big);
            _tenseFactor = Number(tense, "hit_factor", Fix.Zero, Fix.One);
            PinnedThreshold = Number(pinned, "threshold", Fix.Zero, Big);
            _pinnedFactor = Number(pinned, "hit_factor", Fix.Zero, Fix.One);
            PanicThreshold = Number(s, "panic_threshold", Fix.Zero, Big);
            SquadPinnedFraction = Number(s, "squad_pinned_fraction", Fix.Epsilon, Fix.One);
            if (TenseThreshold > PinnedThreshold || PinnedThreshold > PanicThreshold || PanicThreshold > MaxSuppression)
            {
                throw s.Error("seuils attendus dans l'ordre : tendu ≤ cloué ≤ panique ≤ max");
            }
            JsonValue vet = root.Get("veterancy_hit");
            if (vet.Count < 1 || vet.Count > 10)
            {
                throw vet.Error("de 1 à 10 niveaux de vétérance attendus");
            }
            _veterancy = new Fix[vet.Count];
            for (int k = 0; k < vet.Count; k++)
            {
                _veterancy[k] = vet[k].AsFix();
                if (_veterancy[k] < Fix.Zero || _veterancy[k] > (Fix)10)
                {
                    throw vet[k].Error("multiplicateur de vétérance entre 0 et 10 attendu");
                }
            }
            JsonValue m = root.Get("morale");
            Keys(m, MoraleKeys);
            MaxMorale = Number(m, "max", Fix.One, Big);
            SoldierKilled = Number(m, "soldier_killed", Fix.Zero, Big);
            LeaderKilled = Number(m, "leader_killed", Fix.Zero, Big);
            Wounded = Number(m, "wounded", Fix.Zero, Big);
            Explosion = Number(m, "explosion", Fix.Zero, Big);
            MaxLossPerSecond = Number(m, "max_loss_per_s", Fix.Zero, Big);
            OutOfFireTicks = Ticks(Number(m, "out_of_fire_s", Fix.Zero, (Fix)60));
            RecoveryPerTick = PerTick(Number(m, "recovery_per_s", Fix.Zero, Big));
            RecoveryLeaderPerTick = PerTick(Number(m, "recovery_leader_per_s", Fix.Zero, Big));
            _shaken = Number(m, "shaken", Fix.Zero, Big);
            _broken = Number(m, "broken", Fix.Zero, Big);
            SurrenderMorale = Number(m, "surrender", Fix.Zero, Big);
            if (SurrenderMorale > _broken || _broken > _shaken || _shaken > MaxMorale)
            {
                throw m.Error("seuils attendus dans l'ordre : reddition ≤ rupture ≤ ébranlé ≤ max");
            }
            SurroundRadius = Number(m, "surround_radius_m", Fix.One, Big);
            JsonValue quadrants = m.Get("surround_quadrants");
            SurroundQuadrants = quadrants.AsInt();
            if (SurroundQuadrants < 1 || SurroundQuadrants > 4)
            {
                throw quadrants.Error("surround_quadrants : entier de 1 à 4 attendu");
            }
        }

        /// <summary>Plafond de la suppression d'un soldat.</summary>
        public Fix MaxSuppression { get; }

        /// <summary>Distance en dessous de laquelle une balle supprime un soldat, en m.</summary>
        public Fix NearMissRadius { get; }

        /// <summary>Écart latéral maximal d'une balle manquée par rapport à sa cible, en m.</summary>
        public Fix MissSpread { get; }

        public int DecayDelayTicks { get; }

        public Fix DecayPerTick { get; }

        public Fix DecayPerTickLeader { get; }

        public Fix LeaderRadius { get; }

        public Fix TenseThreshold { get; }

        public Fix PinnedThreshold { get; }

        public Fix PanicThreshold { get; }

        /// <summary>Escouade clouée : au moins cette fraction de ses soldats clouée (ou pire) ou hors de combat (calibrage de T-S4-05).</summary>
        public Fix SquadPinnedFraction { get; }

        public int VeterancyLevels => _veterancy.Length;

        public Fix MaxMorale { get; }

        public Fix SoldierKilled { get; }

        public Fix LeaderKilled { get; }

        public Fix Wounded { get; }

        public Fix Explosion { get; }

        public Fix MaxLossPerSecond { get; }

        public int OutOfFireTicks { get; }

        public Fix RecoveryPerTick { get; }

        public Fix RecoveryLeaderPerTick { get; }

        /// <summary>Au plus ce moral, une escouade encerclée se rend.</summary>
        public Fix SurrenderMorale { get; }

        public Fix SurroundRadius { get; }

        public int SurroundQuadrants { get; }

        /// <summary><c>M_vet</c> du niveau de vétérance <paramref name="level"/>.</summary>
        public Fix VeterancyFactor(int level)
        {
            if ((uint)level >= (uint)_veterancy.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, $"{_veterancy.Length} niveaux de vétérance");
            }
            return _veterancy[level];
        }

        public SuppressionLevel LevelOf(Fix suppression) =>
            suppression >= PanicThreshold ? SuppressionLevel.Panicked
            : suppression >= PinnedThreshold ? SuppressionLevel.Pinned
            : suppression >= TenseThreshold ? SuppressionLevel.Tense : SuppressionLevel.Calm;

        /// <summary>État d'escouade selon le moral (la reddition exige aussi l'encerclement : <see cref="Morale"/>).</summary>
        public MoraleLevel LevelOfMorale(Fix morale) =>
            morale <= _broken ? MoraleLevel.Broken : morale <= _shaken ? MoraleLevel.Shaken : MoraleLevel.Steady;

        /// <summary>Précision du tireur : <c>M_supp</c> = 1 − poids × suppression / max, × facteur du seuil (tendu, cloué).</summary>
        public Fix AccuracyFactor(Fix suppression)
        {
            Fix factor = Fix.One - (_hitWeight * suppression / MaxSuppression);
            SuppressionLevel level = LevelOf(suppression);
            return level >= SuppressionLevel.Pinned ? factor * _pinnedFactor : level == SuppressionLevel.Tense ? factor * _tenseFactor : factor;
        }

        /// <summary>Suppression d'une balle passée à <paramref name="distanceM"/> : arme × (1 − d / rayon), nulle au-delà.</summary>
        public Fix NearMissSuppression(Fix weaponSuppression, Fix distanceM) =>
            distanceM >= NearMissRadius ? Fix.Zero : weaponSuppression * (Fix.One - (distanceM / NearMissRadius));

        public static MoraleRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new MoraleRules(reader.Parse(text, source));
        }

        private static int Ticks(Fix seconds) => (int)((seconds * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2));

        private static Fix PerTick(Fix perSecond) => perSecond / (Fix)SoldierMovement.TicksPerSecond;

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
    }
}
