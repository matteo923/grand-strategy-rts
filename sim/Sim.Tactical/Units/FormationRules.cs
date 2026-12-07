using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Réglages des formations (T-S3-04), lus dans <c>data/base/units/formations.json</c> (schéma
    /// <c>data/schemas/formations.schema.json</c>) : espacement par formation, cohésion maximale, rattrapage au pas de
    /// course, passage étroit (largeur et anticipation, en cellules de 1 m). Immuable.
    /// </summary>
    public sealed class FormationRules
    {
        /// <summary>Noms des formations dans les données, rangés comme les valeurs de <see cref="FormationKind"/>.</summary>
        private static readonly string[] KindNames = { "line", "column", "wedge", "echelon", "dispersed" };

        private readonly Fix[] _spacing = new Fix[KindNames.Length];

        private FormationRules(JsonValue root)
        {
            JsonValue formations = root.Get("formations");
            var seen = new bool[KindNames.Length];
            for (int i = 0; i < formations.Count; i++)
            {
                JsonValue node = formations[i].Get("kind");
                int k = Array.IndexOf(KindNames, node.AsString());
                if (k < 0 || seen[k])
                {
                    throw node.Error($"formation « {node.AsString()} » inconnue ou en double");
                }
                seen[k] = true;
                _spacing[k] = Number(formations[i], "spacing_m", Fix.FromRatio(1, 2), (Fix)20);
            }
            int missing = Array.IndexOf(seen, false);
            if (missing >= 0)
            {
                throw formations.Error($"formation « {KindNames[missing]} » absente");
            }
            MaxCohesion = Number(root, "max_cohesion_m", Fix.One, (Fix)100);
            CatchUpRun = Number(root, "catch_up_run_m", Fix.Zero, (Fix)100);
            JsonValue narrow = root.Get("narrow_passage");
            NarrowMaxWidth = Int(narrow, "max_width_m", 1, 32);
            NarrowLookAhead = Int(narrow, "look_ahead_m", 0, 32);
        }

        /// <summary>Distance maximale (m) entre le chef et un membre.</summary>
        public Fix MaxCohesion { get; }

        /// <summary>Distance (m) à son emplacement au-delà de laquelle un membre court.</summary>
        public Fix CatchUpRun { get; }

        /// <summary>Largeur franchissable (cellules) au plus d'un passage étroit.</summary>
        public int NarrowMaxWidth { get; }

        /// <summary>Anticipation (m) du passage étroit devant le chef.</summary>
        public int NarrowLookAhead { get; }

        public static FormationRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new FormationRules(reader.Parse(text, source));
        }

        /// <summary>Écart (m) entre deux emplacements voisins, avant resserrement par la cohésion.</summary>
        public Fix Spacing(FormationKind kind)
        {
            if ((uint)kind >= (uint)_spacing.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "formation inconnue");
            }
            return _spacing[(int)kind];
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
