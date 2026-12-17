// T-S6-03 : logique des vues de tireur, de pilote et de commandant, fonctions pures sans UnityEngine
// (tests/unit/VehicleCameraTests.cs). Elle ne lit ni n'écrit l'état de simulation : l'appelant lui passe la bouche du canon, la
// coque et les angles voulus (flottants, quantifiés par l'appelant avant d'entrer dans une VehicleInput), les grossissements et
// l'angle des repères de chute lus dans la simulation (GunSightRules). Repère de la vue : x est, y haut, z nord ; angles au sens
// de la simulation (0 = est, sens trigonométrique), poses rendues au sens de RtsCameraPose (cap 0 = nord horaire).
using System;

namespace Game.Presentation.Cameras
{
    public static class VehicleCameraController
    {
        private const float DegToRad = MathF.PI / 180f;

        /// <summary>Œil du tireur : en retrait de la bouche le long du canon, un peu au-dessus de l'axe ; regard le long du canon.</summary>
        public static RtsCameraPose GunnerPose(float muzzleX, float muzzleHeight, float muzzleZ, float bearingDeg, float elevationDeg,
            VehicleCameraSettings s)
        {
            float b = bearingDeg * DegToRad, e = elevationDeg * DegToRad;
            float fx = MathF.Cos(e) * MathF.Cos(b), fy = MathF.Sin(e), fz = MathF.Cos(e) * MathF.Sin(b);
            return new RtsCameraPose(muzzleX - (fx * s.GunnerBack), muzzleHeight - (fy * s.GunnerBack) + s.GunnerUp,
                muzzleZ - (fz * s.GunnerBack), -elevationDeg, Wrap(90f - bearingDeg));
        }

        /// <summary>Champ vertical de la lunette (degrés) au grossissement <paramref name="magnification"/>.</summary>
        public static float SightFov(float magnification, VehicleCameraSettings s) => s.SightBaseFov / MathF.Max(1f, magnification);

        /// <summary>Degrés par unité de souris dans la lunette : plus fin à fort grossissement.</summary>
        public static float SightMouseDegrees(float magnification, VehicleCameraSettings s) => s.MouseDegreesPerUnit / MathF.Max(1f, magnification);

        /// <summary>
        /// Écart (pixels, vers le bas) d'un repère de chute sous le centre de la lunette : angle de chute lu dans la simulation
        /// (<c>GunSightRules.DropAngle</c>, radians), projeté dans le champ courant.
        /// </summary>
        public static float DropMarkPx(float dropAngleRad, float fovDeg, float screenHeightPx) =>
            MathF.Tan(dropAngleRad) / MathF.Tan(fovDeg * 0.5f * DegToRad) * screenHeightPx * 0.5f;

        /// <summary>Œil du pilote : à l'avant de la coque, regard borné à ±<see cref="VehicleCameraSettings.DriverLook"/> de l'axe.</summary>
        public static RtsCameraPose DriverPose(float x, float groundY, float z, float hullYawDeg, float lookDeg, float pitchDeg,
            VehicleCameraSettings s)
        {
            float h = hullYawDeg * DegToRad;
            float look = Clamp(lookDeg, -s.DriverLook, s.DriverLook);
            return new RtsCameraPose(x + (MathF.Cos(h) * s.DriverForward), groundY + s.DriverHeight, z + (MathF.Sin(h) * s.DriverForward),
                -Clamp(pitchDeg, s.PitchMin, s.PitchMax), Wrap(90f - hullYawDeg - look));
        }

        /// <summary>Œil du commandant : dans la tourelle, haut, regard libre sur 360°.</summary>
        public static RtsCameraPose CommanderPose(float x, float groundY, float z, float hullYawDeg, float yawDeg, float pitchDeg,
            VehicleCameraSettings s)
        {
            float h = hullYawDeg * DegToRad;
            return new RtsCameraPose(x - (MathF.Cos(h) * s.CommanderBack), groundY + s.CommanderHeight, z - (MathF.Sin(h) * s.CommanderBack),
                -Clamp(pitchDeg, s.PitchMin, s.PitchMax), Wrap(90f - yawDeg));
        }

        /// <summary>Grossissement suivant (en boucle) parmi <paramref name="count"/>.</summary>
        public static int NextMagnification(int index, int count) => count <= 0 ? 0 : (index + 1) % count;

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float Wrap(float degrees)
        {
            float r = degrees % 360f;
            return r < 0f ? r + 360f : r;
        }
    }
}
