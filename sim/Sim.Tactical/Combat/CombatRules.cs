using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Règles du ciblage et du tir (T-S4-03), lues dans <c>data/base/units/combat.json</c> (schéma
    /// <c>data/schemas/combat.schema.json</c>) : cadence du choix de cible, temps de visée selon l'entraînement, score de
    /// menace, multiplicateurs de la probabilité de toucher (posture et mouvement du tireur) et ses bornes, secteur couvert,
    /// mode par défaut. Immuable.
    /// </summary>
    public sealed class CombatRules
    {
        private static readonly string[] Keys =
        {
            "target_update_ticks", "aim_time_s", "default_training", "threat", "hit_posture", "hit_moving", "hit_clamp",
            "sector_half_angle_deg", "default_mode", "certainty", "sources",
        };

        private static readonly string[] ModeNames = { "fire_at_will", "return_fire", "hold_fire" };

        private static readonly Fix MaxFactor = (Fix)10;

        private readonly int _aimUntrained;
        private readonly int _aimTrained;
        private readonly Fix[] _posture;
        private readonly Fix[] _moving;

        private CombatRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            TargetUpdateTicks = Integer(root, "target_update_ticks", 1, 100);
            JsonValue aim = root.Get("aim_time_s");
            _aimUntrained = Ticks(Number(aim, "training_0", Fix.Zero, (Fix)30));
            _aimTrained = Ticks(Number(aim, "training_100", Fix.Zero, (Fix)30));
            if (_aimTrained > _aimUntrained)
            {
                throw aim.Error("la visée doit être plus courte (ou égale) à l'entraînement maximal");
            }
            DefaultTraining = Integer(root, "default_training", 0, 100);
            JsonValue threat = root.Get("threat");
            FiringAtUs = Number(threat, "firing_at_us", Fix.One, (Fix)100);
            SwitchFactor = Number(threat, "switch_factor", Fix.One, (Fix)100);
            MinDistance = Number(threat, "min_distance_m", Fix.FromRatio(1, 100), (Fix)100);
            UnarmedFirepower = Number(threat, "unarmed_firepower", Fix.Zero, (Fix)10000);
            JsonValue posture = root.Get("hit_posture");
            _posture = new[]
            {
                Number(posture, "standing", Fix.Zero, MaxFactor), Number(posture, "crouched", Fix.Zero, MaxFactor),
                Number(posture, "prone", Fix.Zero, MaxFactor),
            };
            JsonValue moving = root.Get("hit_moving");
            _moving = new[] { Number(moving, "walk", Fix.Zero, MaxFactor), Number(moving, "run", Fix.Zero, MaxFactor) };
            JsonValue clamp = root.Get("hit_clamp");
            MinHit = Number(clamp, "min", Fix.Zero, Fix.One);
            MaxHit = Number(clamp, "max", Fix.Zero, Fix.One);
            if (MinHit > MaxHit)
            {
                throw clamp.Error("min doit être au plus max");
            }
            Fix degrees = Number(root, "sector_half_angle_deg", Fix.One, (Fix)180);
            SectorCos = FixMath.Cos(degrees * Fix.Pi / (Fix)180);
            JsonValue mode = root.Get("default_mode");
            int m = Array.IndexOf(ModeNames, mode.AsString());
            if (m < 0)
            {
                throw mode.Error($"mode « {mode.AsString()} » inconnu (cover_sector exige une direction)");
            }
            DefaultMode = (FireMode)m;
        }

        /// <summary>Choix de la cible réévalué tous les <see cref="TargetUpdateTicks"/> ticks.</summary>
        public int TargetUpdateTicks { get; }

        public int DefaultTraining { get; }

        /// <summary>Multiplicateur du score d'une cible qui vise notre escouade.</summary>
        public Fix FiringAtUs { get; }

        /// <summary>Rapport de score minimal pour quitter la cible actuelle.</summary>
        public Fix SwitchFactor { get; }

        /// <summary>Distance plancher du score de menace, en m.</summary>
        public Fix MinDistance { get; }

        /// <summary>Puissance de feu d'une cible sans arme, en coups par minute.</summary>
        public Fix UnarmedFirepower { get; }

        public Fix MinHit { get; }

        public Fix MaxHit { get; }

        /// <summary>Cosinus du demi-angle du secteur couvert.</summary>
        public Fix SectorCos { get; }

        public FireMode DefaultMode { get; }

        /// <summary>Temps de visée en ticks pour un entraînement de 0 à 100, interpolé (arrondi au plus proche).</summary>
        public int AimTicks(int training)
        {
            if ((uint)training > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(training), training, "entraînement de 0 à 100");
            }
            return _aimUntrained - ((((_aimUntrained - _aimTrained) * training) + 50) / 100);
        }

        public Fix PostureFactor(Posture posture) => _posture[(int)posture];

        public Fix MovingFactor(Gait gait) => _moving[(int)gait];

        /// <summary>
        /// <c>P_touche</c> = clamp(P_base(d) × posture du tireur × mouvement du tireur, min, max). Suppression, vétérance et
        /// couverture viendront avec T-S4-04 et T-S4-05.
        /// </summary>
        public Fix HitChance(WeaponDefinition weapon, Fix distanceM, Posture posture, bool moving, Gait gait)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }
            Fix p = weapon.BaseHitChance(distanceM) * _posture[(int)posture];
            if (moving)
            {
                p *= _moving[(int)gait];
            }
            return Fix.Min(MaxHit, Fix.Max(MinHit, p));
        }

        /// <summary>Score de menace : puissance de feu (coups/min) / max(distance, plancher), × prime si la cible nous vise.</summary>
        public Fix Threat(Fix firepowerRpm, Fix distanceM, bool firingAtUs)
        {
            Fix score = firepowerRpm / Fix.Max(distanceM, MinDistance);
            return firingAtUs ? score * FiringAtUs : score;
        }

        public static CombatRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new CombatRules(reader.Parse(text, source));
        }

        private static int Ticks(Fix seconds) => (int)((seconds * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2));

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
