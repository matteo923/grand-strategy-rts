// T-S2-06 : logique de la caméra RTS, fonction pure (état, entrées) → état. Sans UnityEngine pour être testée hors
// éditeur (tests/unit/RtsCameraControllerTests.cs). Elle n'écrit rien d'autre que l'état rendu : la caméra
// n'influence jamais la simulation (aucune commande, aucune lecture d'état de simulation).
using System;

namespace Game.Presentation.Cameras
{
    public static class RtsCameraController
    {
        private const float DegToRad = MathF.PI / 180f;

        /// <summary>État de départ : centre des limites, zoom de départ, cap nord.</summary>
        public static RtsCameraState Initial(RtsCameraSettings settings, RtsCameraBounds bounds) =>
            new RtsCameraState((bounds.MinX + bounds.MaxX) * 0.5f, (bounds.MinZ + bounds.MaxZ) * 0.5f,
                Clamp(settings.ZoomStart, settings.ZoomMin, settings.ZoomMax), 0f);

        /// <summary>Avance d'une image de <paramref name="dt"/> secondes (temps réel, indépendant de la vitesse de jeu).</summary>
        public static RtsCameraState Step(RtsCameraState state, RtsCameraInput input, RtsCameraSettings settings, RtsCameraBounds bounds, float dt)
        {
            // Zoom multiplicatif : un cran change la distance d'une fraction fixe, quel que soit le niveau.
            float distance = Clamp(state.Distance * (1f - settings.ZoomStep * input.Zoom), settings.ZoomMin, settings.ZoomMax);

            float yaw = Wrap(state.Yaw + (input.Rotate * settings.RotateSpeed * dt) + (input.RotateDragPixels * settings.RotateDragPerPixel));

            // Direction voulue dans le repère de la caméra : clavier + bord d'écran, bornée à 1 (pas de diagonale rapide).
            float moveX = input.MoveX + EdgeAxis(input.EdgeScroll && input.MouseInWindow, input.MouseX, input.ScreenWidth, settings.EdgeScrollPixels);
            float moveZ = input.MoveZ + EdgeAxis(input.EdgeScroll && input.MouseInWindow, input.MouseY, input.ScreenHeight, settings.EdgeScrollPixels);
            float length = MathF.Sqrt((moveX * moveX) + (moveZ * moveZ));
            if (length > 1f)
            {
                moveX /= length;
                moveZ /= length;
            }

            // Vitesse croissante avec la distance : on couvre le même nombre d'écrans par seconde à tout zoom.
            float speed = Lerp(settings.PanSpeedNear, settings.PanSpeedFar, ZoomFraction(distance, settings)) * dt;
            float sin = MathF.Sin(yaw * DegToRad);
            float cos = MathF.Cos(yaw * DegToRad);
            float focusX = state.FocusX + (((moveX * cos) + (moveZ * sin)) * speed);
            float focusZ = state.FocusZ + (((moveZ * cos) - (moveX * sin)) * speed);

            return new RtsCameraState(Clamp(focusX, bounds.MinX, bounds.MaxX), Clamp(focusZ, bounds.MinZ, bounds.MaxZ), distance, yaw);
        }

        /// <summary>Pose monde : caméra derrière le focus selon le cap, inclinée selon le zoom, tournée vers le focus.</summary>
        public static RtsCameraPose Pose(RtsCameraState state, RtsCameraSettings settings)
        {
            float pitch = Lerp(settings.PitchNear, settings.PitchFar, ZoomFraction(state.Distance, settings));
            float horizontal = state.Distance * MathF.Cos(pitch * DegToRad);
            float x = state.FocusX - (horizontal * MathF.Sin(state.Yaw * DegToRad));
            float z = state.FocusZ - (horizontal * MathF.Cos(state.Yaw * DegToRad));
            return new RtsCameraPose(x, state.Distance * MathF.Sin(pitch * DegToRad), z, pitch, state.Yaw);
        }

        // -1 dans la bande basse/gauche, 1 dans la bande haute/droite, 0 ailleurs.
        private static float EdgeAxis(bool active, float mouse, int screen, int band)
        {
            if (!active || screen <= 0)
            {
                return 0f;
            }

            if (mouse < band)
            {
                return -1f;
            }

            return mouse >= screen - band ? 1f : 0f;
        }

        private static float ZoomFraction(float distance, RtsCameraSettings settings) =>
            settings.ZoomMax > settings.ZoomMin ? Clamp((distance - settings.ZoomMin) / (settings.ZoomMax - settings.ZoomMin), 0f, 1f) : 0f;

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float Wrap(float degrees)
        {
            float r = degrees % 360f;
            return r < 0f ? r + 360f : r;
        }
    }
}
