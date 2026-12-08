using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Capsule simple des soldats (T-S3-07) : base à y = 0, hauteur 1, diamètre 1, douze côtés, extrémités arrondies par
    /// deux anneaux. Construite une fois ; sans collisionneur (aucun module physique requis, contrairement à
    /// <c>GameObject.CreatePrimitive</c>).
    /// </summary>
    public static class CapsuleMesh
    {
        private const int Sides = 12; // silhouette lisible de près, pas une valeur de jeu
        private static readonly float[] RingY = { 0f, 0.04f, 0.15f, 0.85f, 0.96f, 1f };
        private static readonly float[] RingRadius = { 0f, 0.35f, 0.5f, 0.5f, 0.35f, 0f };

        public static Mesh Build()
        {
            int rings = RingY.Length;
            var v = new Vector3[rings * (Sides + 1)];
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s <= Sides; s++)
                {
                    float a = 2f * Mathf.PI * s / Sides;
                    v[(r * (Sides + 1)) + s] = new Vector3(Mathf.Cos(a) * RingRadius[r], RingY[r], Mathf.Sin(a) * RingRadius[r]);
                }
            }
            var t = new int[(rings - 1) * Sides * 6];
            int k = 0;
            for (int r = 0; r + 1 < rings; r++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = (r * (Sides + 1)) + s, b = a + Sides + 1;
                    t[k++] = a;
                    t[k++] = b;
                    t[k++] = a + 1;
                    t[k++] = a + 1;
                    t[k++] = b;
                    t[k++] = b + 1;
                }
            }
            var mesh = new Mesh { name = "Capsule", vertices = v, triangles = t };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
