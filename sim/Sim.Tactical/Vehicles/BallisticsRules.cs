using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles de la balistique (T-S5-03), lues dans <c>data/base/vehicles/ballistics.json</c> (schéma
    /// <c>data/schemas/ballistics.schema.json</c>) : <c>K_mat</c> par acier, seuils de ricochet par type d'obus, surcalibre,
    /// bornes du tirage U, pénétration de l'explosif par mm de calibre, composants et équipiers touchés. Contrôles que le
    /// schéma n'exprime pas : min ≤ max. Immuable.
    /// </summary>
    public sealed class BallisticsRules
    {
        private static readonly string[] RootKeys =
        {
            "materials", "ricochet_deg", "overmatch_ratio", "roll", "high_explosive_mm_per_caliber_mm", "component_hits", "crew_hits",
            "certainty", "sources",
        };

        private static readonly string[] MaterialNames = { "rolled", "cast", "face_hardened" };
        private static readonly string[] KindNames = { "armor_piercing", "hollow_charge", "high_explosive" };
        private static readonly string[] MinMax = { "min", "max" };

        private readonly Fix[] _materials = new Fix[MaterialNames.Length];
        private readonly Fix[] _ricochetDeg = new Fix[KindNames.Length];
        private readonly Fix[] _ricochetCos = new Fix[KindNames.Length];

        private BallisticsRules(JsonValue root)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            JsonValue materials = root.Get("materials");
            VehicleJson.OnlyKeys(materials, MaterialNames);
            for (int i = 0; i < MaterialNames.Length; i++)
            {
                _materials[i] = VehicleJson.Number(materials, MaterialNames[i], Fix.FromRatio(1, 10), (Fix)10);
            }
            JsonValue ricochet = root.Get("ricochet_deg");
            VehicleJson.OnlyKeys(ricochet, KindNames);
            for (int i = 0; i < KindNames.Length; i++)
            {
                _ricochetDeg[i] = VehicleJson.Number(ricochet, KindNames[i], Fix.Zero, (Fix)90);
                _ricochetCos[i] = Ballistics.CosOfDegrees(_ricochetDeg[i]);
            }
            OvermatchRatio = VehicleJson.Number(root, "overmatch_ratio", Fix.One, (Fix)100);
            JsonValue roll = root.Get("roll");
            VehicleJson.OnlyKeys(roll, MinMax);
            RollMin = VehicleJson.Number(roll, "min", Fix.FromRatio(1, 10), (Fix)10);
            RollMax = VehicleJson.Number(roll, "max", RollMin, (Fix)10);
            HighExplosiveMmPerCaliberMm = VehicleJson.Number(root, "high_explosive_mm_per_caliber_mm", Fix.Zero, (Fix)10);
            JsonValue components = root.Get("component_hits");
            VehicleJson.OnlyKeys(components, MinMax);
            MinComponentHits = Integer(components, "min", 0, 16);
            MaxComponentHits = Integer(components, "max", MinComponentHits, 16);
            JsonValue crew = root.Get("crew_hits");
            VehicleJson.OnlyKeys(crew, new[] { "per_margin", "max" });
            CrewHitsPerMargin = VehicleJson.Number(crew, "per_margin", Fix.FromRatio(1, 100), (Fix)16);
            MaxCrewHits = Integer(crew, "max", 1, 16);
        }

        /// <summary>Surcalibre : pas de ricochet si calibre ≥ ce multiple de l'épaisseur.</summary>
        public Fix OvermatchRatio { get; }

        /// <summary>Borne basse du tirage U.</summary>
        public Fix RollMin { get; }

        /// <summary>Borne haute du tirage U.</summary>
        public Fix RollMax { get; }

        /// <summary>Pénétration d'un explosif par mm de calibre, en mm.</summary>
        public Fix HighExplosiveMmPerCaliberMm { get; }

        public int MinComponentHits { get; }

        /// <summary>Taille minimale du tampon de composants de <see cref="Ballistics.ResolveShot"/>.</summary>
        public int MaxComponentHits { get; }

        /// <summary>Équipiers touchés par unité de marge m.</summary>
        public Fix CrewHitsPerMargin { get; }

        /// <summary>Taille minimale du tampon d'équipage de <see cref="Ballistics.ResolveShot"/>.</summary>
        public int MaxCrewHits { get; }

        /// <summary><c>K_mat</c> de l'acier <paramref name="material"/>.</summary>
        public Fix MaterialFactor(ArmorMaterial material) => _materials[(int)material];

        /// <summary>Angle d'impact au-delà duquel un obus de type <paramref name="kind"/> ricoche, en degrés (90 : jamais).</summary>
        public Fix RicochetDeg(ShellKind kind) => _ricochetDeg[(int)kind];

        /// <summary>Cosinus de <see cref="RicochetDeg"/> par <see cref="Ballistics.CosOfDegrees"/> : ricochet si cos θ est en dessous.</summary>
        public Fix RicochetCos(ShellKind kind) => _ricochetCos[(int)kind];

        public static BallisticsRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new BallisticsRules(reader.Parse(text, source));
        }

        private static int Integer(JsonValue parent, string key, int min, int max)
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
