using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Règles des formations (T-S3-04), lues dans <c>data/base/units/formations.json</c> (schéma
    /// <c>data/schemas/formations.schema.json</c>) : écart entre emplacements par forme, cohésion maximale, largeur sous
    /// laquelle un passage est étroit, distance du sondage devant le chef.
    /// </summary>
    public sealed class FormationRules
    {
        private static readonly string[] Keys =
            { "shapes", "cohesion_max_m", "narrow_passage_width_m", "lookahead_m", "leader_speed_fraction", "catch_up_run_m", "certainty", "sources" };

        private static readonly string[] ShapeNames = { "line", "column", "wedge", "echelon", "dispersed" };

        private readonly Fix[] _spacing = new Fix[ShapeNames.Length + 1];

        private FormationRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            JsonValue shapes = root.Get("shapes");
            for (int i = 0; i < shapes.Count; i++)
            {
                JsonValue entry = shapes[i];
                int shape = Array.IndexOf(ShapeNames, entry.Get("shape").AsString()) + 1;
                if (shape == 0 || _spacing[shape] != Fix.Zero)
                {
                    throw entry.Error("forme inconnue ou en double");
                }
                _spacing[shape] = Number(entry, "spacing_m", Fix.FromRatio(1, 2), (Fix)20);
            }
            for (int shape = 1; shape < _spacing.Length; shape++)
            {
                if (_spacing[shape] == Fix.Zero)
                {
                    throw shapes.Error($"forme « {ShapeNames[shape - 1]} » absente");
                }
            }
            CohesionMax = Number(root, "cohesion_max_m", Fix.One, (Fix)100);
            NarrowPassageWidth = Integer(root, "narrow_passage_width_m", 1, 64);
            Lookahead = Integer(root, "lookahead_m", 0, 64);
            LeaderSpeedFraction = Number(root, "leader_speed_fraction", Fix.FromRatio(1, 10), Fix.One);
            CatchUpRun = Number(root, "catch_up_run_m", Fix.Zero, (Fix)100);
        }

        /// <summary>Distance maximale d'un soldat à son emplacement, en m : au-delà, le chef attend.</summary>
        public Fix CohesionMax { get; }

        /// <summary>Un passage franchissable plus étroit que cette largeur (m, en travers de la marche) impose la colonne.</summary>
        public int NarrowPassageWidth { get; }

        /// <summary>Distance devant le chef où le passage est aussi sondé, en m.</summary>
        public int Lookahead { get; }

        /// <summary>Le chef marche à cette fraction de la vitesse du plus lent (marge de rattrapage).</summary>
        public Fix LeaderSpeedFraction { get; }

        /// <summary>Un soldat plus loin que cette distance (m) de son emplacement y court.</summary>
        public Fix CatchUpRun { get; }

        /// <summary>Écart entre deux emplacements voisins de la forme <paramref name="shape"/>, en m.</summary>
        public Fix Spacing(FormationShape shape)
        {
            if (shape == FormationShape.None || (int)shape >= _spacing.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(shape), shape, "forme sans emplacements");
            }
            return _spacing[(int)shape];
        }

        public static FormationRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new FormationRules(reader.Parse(text, source));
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
