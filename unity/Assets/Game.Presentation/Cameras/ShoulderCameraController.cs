// T-S6-02 : logique de la caméra à la troisième personne, fonctions pures sans UnityEngine (tests/unit/ShoulderCameraTests.cs).
// Elle ne lit ni n'écrit l'état de simulation : l'appelant lui passe la position interpolée du soldat, le lacet et le site voulus
// (flottants, quantifiés par l'appelant avant d'entrer dans une DirectInput) et P_touche lue par FireControl.ReadDirectAim.
using System;

namespace Game.Presentation.Cameras
{
    public static class ShoulderCameraController
    {
        private const float DegToRad = MathF.PI / 180f;
        private const float MinChance = 0.01f; // P nulle (aucune arme) : réticule borné, jamais infini
        private const float MinDistance = 0.1f;

        /// <summary>
        /// Pose épaule : pivot à <paramref name="eyeHeight"/> au-dessus du sol, caméra reculée le long du regard et décalée à
        /// droite. <paramref name="yawDeg"/> au sens de la simulation (0 = est, sens trigonométrique), <paramref name="pitchDeg"/>
        /// positif vers le haut ; pose rendue au sens de <see cref="RtsCameraPose"/> (cap 0 = nord horaire, inclinaison sous l'horizon).
        /// </summary>
        public static RtsCameraPose Pose(float x, float groundY, float z, float eyeHeight, float yawDeg, float pitchDeg, bool aiming,
            ShoulderCameraSettings s)
        {
            float yaw = yawDeg * DegToRad, pitch = pitchDeg * DegToRad;
            float back = aiming ? s.AimDistance : s.Distance, side = aiming ? s.AimShoulderOffset : s.ShoulderOffset;
            float cosPitch = MathF.Cos(pitch);
            float fx = cosPitch * MathF.Cos(yaw), fy = MathF.Sin(pitch), fz = cosPitch * MathF.Sin(yaw);
            float rx = MathF.Sin(yaw), rz = -MathF.Cos(yaw); // droite du regard, à plat
            return new RtsCameraPose(x - (fx * back) + (rx * side), groundY + eyeHeight - (fy * back), z - (fz * back) + (rz * side),
                -pitchDeg, Wrap(90f - yawDeg));
        }

        /// <summary>Champ vertical (degrés) : resserré en visée.</summary>
        public static float Fov(bool aiming, ShoulderCameraSettings s) => aiming ? s.AimFov : s.Fov;

        /// <summary>Site après un mouvement de souris vertical (vers le haut = positif), borné.</summary>
        public static float StepPitch(float pitchDeg, float mouseY, ShoulderCameraSettings s) =>
            Clamp(pitchDeg + (mouseY * s.MouseDegreesPerUnit), s.PitchMin, s.PitchMax);

        /// <summary>Lacet (sens de la simulation) après un mouvement de souris horizontal : vers la droite = sens horaire.</summary>
        public static float StepYaw(float yawDeg, float mouseX, ShoulderCameraSettings s) => Wrap(yawDeg - (mouseX * s.MouseDegreesPerUnit));

        /// <summary>Avancement de la bascule après <paramref name="elapsed"/> s, adouci, 1 à <see cref="ShoulderCameraSettings.BlendSeconds"/>.</summary>
        public static float BlendFraction(float elapsed, ShoulderCameraSettings s)
        {
            float t = Clamp(elapsed / s.BlendSeconds, 0f, 1f);
            return t * t * (3f - (2f * t));
        }

        /// <summary>Pose intermédiaire : position et inclinaison linéaires, cap par le plus court.</summary>
        public static RtsCameraPose Blend(RtsCameraPose from, RtsCameraPose to, float t)
        {
            float turn = ((to.Yaw - from.Yaw) % 360f + 540f) % 360f - 180f;
            return new RtsCameraPose(Lerp(from.X, to.X, t), Lerp(from.Y, to.Y, t), Lerp(from.Z, to.Z, t), Lerp(from.Pitch, to.Pitch, t),
                Wrap(from.Yaw + (turn * t)));
        }

        /// <summary>
        /// Rayon du réticule (pixels) qui montre le cône de dispersion de la simulation : demi-angle tel que la cible de référence
        /// (demi-largeur <see cref="ShoulderCameraSettings.ReticleTargetHalfWidth"/>) occupe la fraction P_touche du cône, soit
        /// tan θ = demi-largeur / (P × distance). P = 1 : le réticule couvre juste la cible ; P = 0,5 : deux fois plus large.
        /// </summary>
        public static float ReticleRadiusPx(float hitChance, float distanceM, float fovDeg, float screenHeightPx, ShoulderCameraSettings s) =>
            Project(s.ReticleTargetHalfWidth / (MathF.Max(hitChance, MinChance) * MathF.Max(distanceM, MinDistance)), fovDeg, screenHeightPx);

        /// <summary>Rayon (pixels) d'un cône de demi-angle donné, centré à l'écran (cône de choix de la cible, T-S6-01).</summary>
        public static float ConeRadiusPx(float halfAngleDeg, float fovDeg, float screenHeightPx) =>
            Project(MathF.Tan(halfAngleDeg * DegToRad), fovDeg, screenHeightPx);

        private static float Project(float tangent, float fovDeg, float screenHeightPx) =>
            tangent / MathF.Tan(fovDeg * 0.5f * DegToRad) * screenHeightPx * 0.5f;

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float Wrap(float degrees)
        {
            float r = degrees % 360f;
            return r < 0f ? r + 360f : r;
        }
    }
}
