#nullable enable
using System;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Instances d'une silhouette (T-S2-05) : position, lacet et échelle de chaque exemplaire, en tableau plat, découpées
    /// en lots de <see cref="MaxBatch"/> au plus pour l'instanciation GPU (<c>DrawMeshInstanced</c>).
    /// </summary>
    public sealed class InstanceSet
    {
        /// <summary>Plafond d'instances par appel de dessin instancié d'Unity.</summary>
        public const int MaxBatch = 1023;

        public const int X = 0, Y = 1, Z = 2, YawDeg = 3, ScaleX = 4, ScaleY = 5, ScaleZ = 6, Stride = 7;

        private float[] _data = new float[Stride * 64];

        public int Count { get; private set; }

        public int BatchCount => (Count + MaxBatch - 1) / MaxBatch;

        public int BatchStart(int batch) => batch * MaxBatch;

        public int BatchLength(int batch) => Math.Min(MaxBatch, Count - batch * MaxBatch);

        public float Get(int instance, int field) => _data[instance * Stride + field];

        public void Clear() => Count = 0;

        public void Add(float x, float y, float z, float yawDeg, float scaleX, float scaleY, float scaleZ)
        {
            if ((Count + 1) * Stride > _data.Length)
            {
                Array.Resize(ref _data, _data.Length * 2);
            }
            int o = Count++ * Stride;
            _data[o + X] = x;
            _data[o + Y] = y;
            _data[o + Z] = z;
            _data[o + YawDeg] = yawDeg;
            _data[o + ScaleX] = scaleX;
            _data[o + ScaleY] = scaleY;
            _data[o + ScaleZ] = scaleZ;
        }
    }
}
