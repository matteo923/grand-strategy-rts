// T-S6-03 : réglages des vues de tireur, de pilote et de commandant, lus dans data/base/camera/vehicle_camera.json (schéma
// data/schemas/vehicle_camera.schema.json). Aucune valeur par défaut dans le code : un champ absent est une erreur.
using Core.Data;

namespace Game.Presentation.Cameras
{
    public sealed class VehicleCameraSettings
    {
        public const string DefaultId = "camera.vehicle.default";

        /// <summary>Chemin relatif à la racine des données (<c>data/</c>).</summary>
        public const string DataPath = "base/camera/vehicle_camera.json";

        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32

        public float SightBaseFov;
        public float GunnerBack;
        public float GunnerUp;
        public float DriverForward;
        public float DriverHeight;
        public float DriverFov;
        public float DriverLook;
        public float CommanderHeight;
        public float CommanderBack;
        public float CommanderFov;
        public float PitchMin;
        public float PitchMax;
        public float MouseDegreesPerUnit;

        /// <summary>Lit l'entrée <paramref name="id"/> d'un document <c>{"entries": [...]}</c>.</summary>
        public static VehicleCameraSettings Load(JsonValue document, string id)
        {
            JsonValue entries = document.Get("entries");
            for (int i = 0; i < entries.Count; i++)
            {
                JsonValue e = entries[i];
                if (e.Get("id").AsString() != id)
                {
                    continue;
                }
                return new VehicleCameraSettings
                {
                    SightBaseFov = Number(e, "sight_base_fov"),
                    GunnerBack = Number(e, "gunner_back_m"),
                    GunnerUp = Number(e, "gunner_up_m"),
                    DriverForward = Number(e, "driver_forward_m"),
                    DriverHeight = Number(e, "driver_height_m"),
                    DriverFov = Number(e, "driver_fov"),
                    DriverLook = Number(e, "driver_look_deg"),
                    CommanderHeight = Number(e, "commander_height_m"),
                    CommanderBack = Number(e, "commander_back_m"),
                    CommanderFov = Number(e, "commander_fov"),
                    PitchMin = Number(e, "pitch_min"),
                    PitchMax = Number(e, "pitch_max"),
                    MouseDegreesPerUnit = Number(e, "mouse_deg_per_unit"),
                };
            }

            throw document.Error($"réglages de caméra « {id} » absents");
        }

        private static float Number(JsonValue entry, string name) => (float)(entry.Get(name).AsFix().Raw / FixOne);
    }
}
