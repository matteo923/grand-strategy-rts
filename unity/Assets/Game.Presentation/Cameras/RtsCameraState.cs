// T-S2-06 : état de la caméra RTS. Présentation seulement (flottants permis) : jamais lu par la simulation.
namespace Game.Presentation.Cameras
{
    /// <summary>Point visé au sol (X, Z en mètres), distance caméra-focus (m) et cap (degrés, 0 = nord, sens horaire).</summary>
    public readonly struct RtsCameraState
    {
        public readonly float FocusX;
        public readonly float FocusZ;
        public readonly float Distance;
        public readonly float Yaw;

        public RtsCameraState(float focusX, float focusZ, float distance, float yaw)
        {
            FocusX = focusX;
            FocusZ = focusZ;
            Distance = distance;
            Yaw = yaw;
        }

        public override string ToString() => $"focus=({FocusX}, {FocusZ}) distance={Distance} cap={Yaw}";
    }
}
