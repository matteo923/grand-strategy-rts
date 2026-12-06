// T-S2-06 : pose monde de la caméra RTS calculée depuis son état (appliquée au Transform par RtsCameraRig).
namespace Game.Presentation.Cameras
{
    /// <summary>Position (m) et orientation (degrés) : <see cref="Pitch"/> sous l'horizon, <see cref="Yaw"/> = cap.</summary>
    public readonly struct RtsCameraPose
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float Pitch;
        public readonly float Yaw;

        public RtsCameraPose(float x, float y, float z, float pitch, float yaw)
        {
            X = x;
            Y = y;
            Z = z;
            Pitch = pitch;
            Yaw = yaw;
        }
    }
}
