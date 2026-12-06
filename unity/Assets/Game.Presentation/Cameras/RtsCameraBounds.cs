// T-S2-06 : limites du point visé par la caméra RTS (rectangle au sol, en mètres).
namespace Game.Presentation.Cameras
{
    public readonly struct RtsCameraBounds
    {
        public readonly float MinX;
        public readonly float MinZ;
        public readonly float MaxX;
        public readonly float MaxZ;

        public RtsCameraBounds(float minX, float minZ, float maxX, float maxZ)
        {
            MinX = minX;
            MinZ = minZ;
            MaxX = maxX;
            MaxZ = maxZ;
        }

        /// <summary>Carte carrée de côté <paramref name="extent"/> mètres, coin à l'origine.</summary>
        public static RtsCameraBounds Square(float extent) => new RtsCameraBounds(0f, 0f, extent, extent);
    }
}
