// T-S6-02 : réglages de la caméra à la troisième personne, lus dans data/base/camera/shoulder_camera.json (schéma
// data/schemas/shoulder_camera.schema.json). Aucune valeur par défaut dans le code : un champ absent est une erreur.
using Core.Data;
using Core.Math;

namespace Game.Presentation.Cameras
{
    public sealed class ShoulderCameraSettings
    {
        public const string DefaultId = "camera.shoulder.default";

        /// <summary>Chemin relatif à la racine des données (<c>data/</c>).</summary>
        public const string DataPath = "base/camera/shoulder_camera.json";

        /// <summary>Bascule de vue la plus longue permise (test du sprint S6 : sous 200 ms).</summary>
        public const float MaxBlendSeconds = 0.2f;

        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32

        public float EyeHeightStanding;
        public float EyeHeightCrouched;
        public float EyeHeightProne;
        public float Distance;
        public float ShoulderOffset;
        public float AimDistance;
        public float AimShoulderOffset;
        public float Fov;
        public float AimFov;
        public float PitchMin;
        public float PitchMax;
        public float MouseDegreesPerUnit;
        public float BlendSeconds;
        public float ReticleTargetHalfWidth;
        public float ReticleReferenceDistance;

        /// <summary>Hauteur du pivot selon la posture, dans l'ordre des postures de la simulation (0 debout, 1 accroupi, 2 couché).</summary>
        public float EyeHeight(int posture) => posture == 0 ? EyeHeightStanding : posture == 1 ? EyeHeightCrouched : EyeHeightProne;

        /// <summary>Lit l'entrée <paramref name="id"/> d'un document <c>{"entries": [...]}</c>.</summary>
        public static ShoulderCameraSettings Load(JsonValue document, string id)
        {
            JsonValue entries = document.Get("entries");
            for (int i = 0; i < entries.Count; i++)
            {
                JsonValue e = entries[i];
                if (e.Get("id").AsString() != id)
                {
                    continue;
                }
                JsonValue blend = e.Get("blend_s");
                float blendSeconds = Number(e, "blend_s");
                if (blendSeconds <= 0f || blendSeconds > MaxBlendSeconds)
                {
                    throw blend.Error($"« blend_s » vaut {blendSeconds}, attendu dans ]0 ; {MaxBlendSeconds}]");
                }
                return new ShoulderCameraSettings
                {
                    EyeHeightStanding = Number(e, "eye_height_standing"),
                    EyeHeightCrouched = Number(e, "eye_height_crouched"),
                    EyeHeightProne = Number(e, "eye_height_prone"),
                    Distance = Number(e, "distance"),
                    ShoulderOffset = Number(e, "shoulder_offset"),
                    AimDistance = Number(e, "aim_distance"),
                    AimShoulderOffset = Number(e, "aim_shoulder_offset"),
                    Fov = Number(e, "fov"),
                    AimFov = Number(e, "aim_fov"),
                    PitchMin = Number(e, "pitch_min"),
                    PitchMax = Number(e, "pitch_max"),
                    MouseDegreesPerUnit = Number(e, "mouse_deg_per_unit"),
                    BlendSeconds = blendSeconds,
                    ReticleTargetHalfWidth = Number(e, "reticle_target_half_width_m"),
                    ReticleReferenceDistance = Number(e, "reticle_reference_distance_m"),
                };
            }

            throw document.Error($"réglages de caméra « {id} » absents");
        }

        private static float Number(JsonValue entry, string name) => (float)(entry.Get(name).AsFix().Raw / FixOne);
    }
}
