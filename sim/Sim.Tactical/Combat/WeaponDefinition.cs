using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Type d'arme (T-S4-01), lu dans <c>data/base/weapons/weapons.json</c> (schéma <c>data/schemas/weapons.schema.json</c>) :
    /// type, calibre, cadence, chargeur, rechargement, courbe de précision, dispersion, suppression et létalité. La courbe
    /// donne la probabilité de toucher <c>P_base(d)</c> à des distances croissantes depuis 0 m ; entre deux points elle est
    /// interpolée linéairement, au-delà du dernier elle garde la dernière valeur. Une balle qui touche tue, blesse
    /// gravement ou blesse légèrement avec les probabilités <see cref="Kill"/>, <see cref="Severe"/>, <see cref="Light"/>
    /// (somme 1). Immuable.
    /// </summary>
    public sealed class WeaponDefinition
    {
        /// <summary>Noms des types dans les données, rangés comme les valeurs de <see cref="WeaponType"/>.</summary>
        private static readonly string[] TypeNames =
        {
            "bolt_action_rifle", "semi_auto_rifle", "submachine_gun", "light_machine_gun", "heavy_machine_gun",
            "pistol", "grenade", "carbine", "sniper_rifle",
        };

        /// <summary>Écart toléré sur la somme des létalités : un demi-pas d'arrondi par probabilité lue.</summary>
        /// <summary>Champs propres aux grenades : obligatoires pour elles, interdits ailleurs.</summary>
        private static readonly string[] GrenadeKeys = { "throw_range_m", "blast_radius_m", "flight_s" };

        private static readonly Fix LethalitySumTolerance = Fix.FromRaw(2);

        private readonly Fix[] _ranges;
        private readonly Fix[] _hits;

        private WeaponDefinition(JsonValue entry)
        {
            Id = entry.Get("id").AsString();
            NameKey = entry.Get("name").AsString();
            JsonValue type = entry.Get("type");
            int t = Array.IndexOf(TypeNames, type.AsString());
            if (t < 0)
            {
                throw type.Error($"type d'arme « {type.AsString()} » inconnu");
            }
            Type = (WeaponType)t;
            JsonValue caliber = entry.Get("caliber");
            Caliber = caliber.AsString();
            if (Caliber.Length == 0)
            {
                throw caliber.Error("calibre vide");
            }
            RateRpm = Int(entry, "rate_rpm", 1);
            Magazine = Int(entry, "magazine", 1);
            ReloadSeconds = Number(entry, "reload_s", Fix.Epsilon, (Fix)600);
            DispersionMrad = Number(entry, "dispersion_mrad", Fix.Epsilon, (Fix)1000);
            Suppression = Number(entry, "suppression", Fix.Zero, (Fix)100);
            SweepRadius = entry.TryGet("sweep_radius_m", out _) ? Number(entry, "sweep_radius_m", Fix.Zero, (Fix)100) : Fix.Zero;
            DeployTicks = entry.TryGet("deploy_s", out _) ? Ticks(Number(entry, "deploy_s", Fix.Zero, (Fix)60)) : 0;
            AimFactor = entry.TryGet("aim_factor", out _) ? Number(entry, "aim_factor", Fix.One, (Fix)10) : Fix.One;
            Concealment = entry.TryGet("concealment", out _) ? Number(entry, "concealment", Fix.FromRatio(1, 100), Fix.One) : Fix.One;
            bool grenade = Type == WeaponType.Grenade;
            foreach (string key in GrenadeKeys)
            {
                if (entry.TryGet(key, out JsonValue node) != grenade)
                {
                    throw (node ?? entry).Error(grenade ? $"grenade sans « {key} »" : $"« {key} » réservé aux grenades");
                }
            }
            if (grenade)
            {
                ThrowRange = Number(entry, "throw_range_m", Fix.One, (Fix)100);
                BlastRadius = Number(entry, "blast_radius_m", Fix.FromRatio(1, 2), (Fix)50);
                FlightTicks = Math.Max(1, Ticks(Number(entry, "flight_s", Fix.FromRatio(1, 20), (Fix)20)));
            }

            JsonValue lethality = entry.Get("lethality");
            Kill = Number(lethality, "kill", Fix.Zero, Fix.One);
            Severe = Number(lethality, "severe", Fix.Zero, Fix.One);
            Light = Number(lethality, "light", Fix.Zero, Fix.One);
            if (Fix.Abs(Kill + Severe + Light - Fix.One) > LethalitySumTolerance)
            {
                throw lethality.Error("kill + severe + light doit valoir 1");
            }

            JsonValue accuracy = entry.Get("accuracy");
            if (accuracy.Count == 0)
            {
                throw accuracy.Error("courbe de précision vide");
            }
            _ranges = new Fix[accuracy.Count];
            _hits = new Fix[accuracy.Count];
            for (int i = 0; i < accuracy.Count; i++)
            {
                JsonValue range = accuracy[i].Get("range_m");
                _ranges[i] = range.AsFix();
                if (i == 0 ? _ranges[0] != Fix.Zero : _ranges[i] <= _ranges[i - 1])
                {
                    throw range.Error("distances attendues croissantes strictement, la première à 0 m");
                }
                _hits[i] = Number(accuracy[i], "p_hit", Fix.Zero, Fix.One);
            }
        }

        public string Id { get; }

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameKey { get; }

        public WeaponType Type { get; }

        /// <summary>Désignation de la munition (texte, sans effet de jeu), par exemple <c>7.92x57mm</c>.</summary>
        public string Caliber { get; }

        /// <summary>Cadence en coups par minute : cyclique pour une arme automatique, pratique sinon.</summary>
        public int RateRpm { get; }

        /// <summary>Coups par chargeur (bande, lame, tambour ; 1 pour une grenade).</summary>
        public int Magazine { get; }

        /// <summary>Durée d'un rechargement complet, en secondes.</summary>
        public Fix ReloadSeconds { get; }

        /// <summary>Écart angulaire des coups manqués, en milliradians (écart latéral = distance × dispersion / 1 000).</summary>
        public Fix DispersionMrad { get; }

        /// <summary>Suppression d'une balle passée au plus près (<c>supp_arme</c> de la roadmap, S4).</summary>
        public Fix Suppression { get; }

        /// <summary>
        /// Balayage (calibrage de T-S4-05, décision du 2026-12-09) : chaque coup vise un ennemi tiré au hasard parmi ceux à moins
        /// de ce rayon de la cible, en m ; 0 (champ absent) : chaque coup vise la cible.
        /// </summary>
        public Fix SweepRadius { get; }

        /// <summary>Mise en batterie (T-S4-07), en ticks : immobile ce temps avant de tirer, remise à plein dès qu'il bouge ; 0 : aucune.</summary>
        public int DeployTicks { get; }

        /// <summary>Multiplicateur du temps de visée d'une nouvelle cible (tireur d'élite, T-S4-07), au moins 1.</summary>
        public Fix AimFactor { get; }

        /// <summary>Camouflage du porteur (T-S4-07) : multiplicateur de la vitesse de repérage par l'ennemi, dans ]0, 1].</summary>
        public Fix Concealment { get; }

        /// <summary>Grenade : portée maximale du jet en arc, en m ; 0 pour une autre arme.</summary>
        public Fix ThrowRange { get; }

        /// <summary>Grenade : rayon d'effet de l'explosion, en m ; 0 pour une autre arme.</summary>
        public Fix BlastRadius { get; }

        /// <summary>Grenade : ticks du jet à l'explosion ; 0 pour une autre arme.</summary>
        public int FlightTicks { get; }

        /// <summary>Probabilité qu'une balle qui touche tue.</summary>
        public Fix Kill { get; }

        /// <summary>Probabilité qu'une balle qui touche cause une blessure grave.</summary>
        public Fix Severe { get; }

        /// <summary>Probabilité qu'une balle qui touche cause une blessure légère.</summary>
        public Fix Light { get; }

        /// <summary>Nombre de points de la courbe de précision.</summary>
        public int AccuracyPointCount => _ranges.Length;

        /// <summary>Distance du point <paramref name="index"/> de la courbe, en mètres.</summary>
        public Fix AccuracyRange(int index) => _ranges[index];

        /// <summary>Probabilité de toucher au point <paramref name="index"/> de la courbe.</summary>
        public Fix AccuracyAt(int index) => _hits[index];

        /// <summary>
        /// <c>P_base(d)</c> : probabilité de toucher à <paramref name="distanceM"/> mètres, interpolée linéairement entre
        /// deux points de la courbe ; premier point en deçà de 0 m, dernier point au-delà du dernier. Sans allocation.
        /// </summary>
        public Fix BaseHitChance(Fix distanceM)
        {
            if (distanceM <= _ranges[0])
            {
                return _hits[0];
            }
            for (int i = 1; i < _ranges.Length; i++)
            {
                if (distanceM <= _ranges[i])
                {
                    Fix t = (distanceM - _ranges[i - 1]) / (_ranges[i] - _ranges[i - 1]);
                    return _hits[i - 1] + (_hits[i] - _hits[i - 1]) * t;
                }
            }
            return _hits[_hits.Length - 1];
        }

        /// <summary>Lit un document <c>{"entries": [...]}</c> d'armes ; une valeur hors bornes lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<WeaponDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<WeaponDefinition>.Load(reader, text, source, Parse);

        /// <summary>Construit une arme depuis une entrée JSON (identifiant compris).</summary>
        public static WeaponDefinition Parse(JsonValue entry) => new WeaponDefinition(entry);

        private static int Ticks(Fix seconds) => (int)((seconds * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2));

        private static int Int(JsonValue parent, string key, int min)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < min)
            {
                throw node.Error($"« {key} » vaut {value}, attendu au moins {min}");
            }
            return value;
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
