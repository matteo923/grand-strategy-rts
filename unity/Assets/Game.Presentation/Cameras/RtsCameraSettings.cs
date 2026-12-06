// T-S2-06 : réglages de la caméra RTS, lus dans data/base/camera/rts_camera.json (schéma data/schemas/rts_camera.schema.json).
// Aucune valeur par défaut dans le code : un champ absent est une erreur « fichier:ligne:colonne ».
using Core.Data;
using Core.Math;

namespace Game.Presentation.Cameras
{
    public sealed class RtsCameraSettings
    {
        public const string DefaultId = "camera.rts.default";

        /// <summary>Chemin relatif à la racine des données (<c>data/</c>).</summary>
        public const string DataPath = "base/camera/rts_camera.json";

        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32

        public float PanSpeedNear;
        public float PanSpeedFar;
        public int EdgeScrollPixels;
        public float ZoomMin;
        public float ZoomMax;
        public float ZoomStart;
        public float ZoomStep;
        public float PitchNear;
        public float PitchFar;
        public float RotateSpeed;
        public float RotateDragPerPixel;
        public float MapExtent;

        /// <summary>Lit l'entrée <paramref name="id"/> d'un document <c>{"entries": [...]}</c>.</summary>
        public static RtsCameraSettings Load(JsonValue document, string id)
        {
            JsonValue entries = document.Get("entries");
            for (int i = 0; i < entries.Count; i++)
            {
                JsonValue e = entries[i];
                if (e.Get("id").AsString() != id)
                {
                    continue;
                }

                return new RtsCameraSettings
                {
                    PanSpeedNear = Number(e, "pan_speed_near"),
                    PanSpeedFar = Number(e, "pan_speed_far"),
                    EdgeScrollPixels = e.Get("edge_scroll_px").AsInt(),
                    ZoomMin = Number(e, "zoom_min"),
                    ZoomMax = Number(e, "zoom_max"),
                    ZoomStart = Number(e, "zoom_start"),
                    ZoomStep = Number(e, "zoom_step"),
                    PitchNear = Number(e, "pitch_near"),
                    PitchFar = Number(e, "pitch_far"),
                    RotateSpeed = Number(e, "rotate_speed"),
                    RotateDragPerPixel = Number(e, "rotate_drag_per_px"),
                    MapExtent = Number(e, "map_extent"),
                };
            }

            throw document.Error($"réglages de caméra « {id} » absents");
        }

        // Lecture exacte en Fix (lecteur strict du projet), puis conversion pour la présentation.
        private static float Number(JsonValue entry, string name)
        {
            Fix value = entry.Get(name).AsFix();
            return (float)(value.Raw / FixOne);
        }
    }
}
