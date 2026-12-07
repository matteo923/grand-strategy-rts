using UnityEngine;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Silhouettes simples des décors (T-S2-05), de taille unité, base à y = 0 : un cône (arbre) et une boîte (maison),
    /// faces à normales franches et sommets blancs (la couleur vient du matériau). Construites une fois, instanciées sur GPU.
    /// </summary>
    public static class SilhouetteMeshes
    {
        private const int ConeSides = 8; // assez pour une silhouette lisible de loin, pas une valeur de jeu

        public static Mesh Cone()
        {
            var v = new Vector3[ConeSides * 6];
            var n = new Vector3[v.Length];
            var t = new int[v.Length];
            var apex = new Vector3(0f, 1f, 0f);
            for (int s = 0; s < ConeSides; s++)
            {
                Vector3 a = Rim(s), b = Rim(s + 1);
                int o = s * 6;
                Face(v, n, o, apex, b, a);                  // flanc
                Face(v, n, o + 3, Vector3.zero, a, b);      // fond
            }
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = i;
            }
            return Build("Cone", v, n, t);
        }

        public static Mesh Box()
        {
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                c[i] = new Vector3((i & 1) - 0.5f, (i >> 1) & 1, ((i >> 2) & 1) - 0.5f);
            }
            int[][] quads = { new[] { 0, 2, 3, 1 }, new[] { 5, 7, 6, 4 }, new[] { 4, 6, 2, 0 }, new[] { 1, 3, 7, 5 },
                new[] { 2, 6, 7, 3 }, new[] { 4, 0, 1, 5 } }; // -z, +z, -x, +x, haut, bas
            var v = new Vector3[36];
            var n = new Vector3[36];
            var t = new int[36];
            for (int q = 0; q < 6; q++)
            {
                int[] k = quads[q];
                Face(v, n, q * 6, c[k[0]], c[k[1]], c[k[2]]);
                Face(v, n, q * 6 + 3, c[k[0]], c[k[2]], c[k[3]]);
            }
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = i;
            }
            return Build("Box", v, n, t);
        }

        private static Vector3 Rim(int s)
        {
            float a = s * 2f * Mathf.PI / ConeSides;
            return new Vector3(0.5f * Mathf.Cos(a), 0f, 0.5f * Mathf.Sin(a));
        }

        /// <summary>Triangle (a, b, c) en sens horaire vu de l'extérieur, normale de face.</summary>
        private static void Face(Vector3[] v, Vector3[] n, int o, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            v[o] = a;
            v[o + 1] = b;
            v[o + 2] = c;
            n[o] = n[o + 1] = n[o + 2] = normal;
        }

        private static Mesh Build(string name, Vector3[] v, Vector3[] n, int[] t)
        {
            var colors = new Color[v.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = Color.white;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(colors);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
