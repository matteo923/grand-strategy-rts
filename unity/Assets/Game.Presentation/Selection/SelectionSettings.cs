// T-S3-06 : réglages de la sélection, lus dans data/base/ui/selection.json (schéma data/schemas/selection.schema.json).
// Aucune valeur par défaut dans le code : un champ absent est une erreur « fichier:ligne:colonne ».
using Core.Data;
using Core.Math;

namespace Game.Presentation.Selection
{
    public sealed class SelectionSettings
    {
        public const string DefaultId = "ui.selection.default";

        /// <summary>Chemin relatif à la racine des données (<c>data/</c>).</summary>
        public const string DataPath = "base/ui/selection.json";

        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32

        /// <summary>Glissé minimal (pixels) au-delà duquel un appui devient un cadre.</summary>
        public float DragThresholdPx;

        /// <summary>Délai maximal (s, temps réel) entre les deux clics d'un double-clic.</summary>
        public float DoubleClickSeconds;

        /// <summary>Écart maximal (pixels) entre les deux clics d'un double-clic.</summary>
        public float DoubleClickPx;

        /// <summary>Rayon de prise d'un soldat sous le curseur (pixels).</summary>
        public float PickRadiusPx;

        /// <summary>Retrait (m) du point de repli par rapport au bord de carte le plus proche : envoyé à la simulation, donc en <see cref="Fix"/>.</summary>
        public Fix RetreatEdgeInset;

        /// <summary>Lit l'entrée <paramref name="id"/> d'un document <c>{"entries": [...]}</c>.</summary>
        public static SelectionSettings Load(JsonValue document, string id)
        {
            JsonValue entries = document.Get("entries");
            for (int i = 0; i < entries.Count; i++)
            {
                JsonValue e = entries[i];
                if (e.Get("id").AsString() != id)
                {
                    continue;
                }

                return new SelectionSettings
                {
                    DragThresholdPx = Number(e, "drag_threshold_px"),
                    DoubleClickSeconds = Number(e, "double_click_s"),
                    DoubleClickPx = Number(e, "double_click_px"),
                    PickRadiusPx = Number(e, "pick_radius_px"),
                    RetreatEdgeInset = e.Get("retreat_edge_inset_m").AsFix(),
                };
            }

            throw document.Error($"réglages de sélection « {id} » absents");
        }

        // Lecture exacte en Fix (lecteur strict du projet), puis conversion pour la présentation.
        private static float Number(JsonValue entry, string name) => (float)(entry.Get(name).AsFix().Raw / FixOne);
    }
}
