#nullable enable
using System;
using Sim.Tactical.Map;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Maillage du terrain par blocs de 64×64 cellules (T-S2-05), en code C# pur, appelable hors du thread principal et
    /// en parallèle (lecture seule de la carte, aucune allocation : les tampons <see cref="ChunkMesh"/> sont fournis).
    /// Niveau de détail <c>k</c> : un sommet tous les <c>2^k</c> m, plus le bord du bloc ; les sommets sont aux coins de
    /// cellule, hauteur et poids de mélange moyennés sur les quatre cellules qui touchent le coin, si bien que deux blocs
    /// voisins de même niveau ont le même bord. Les fissures entre niveaux différents sont cachées par des jupes
    /// (bord dupliqué et abaissé de <see cref="TerrainStyle.SkirtM"/>).
    /// </summary>
    public static class TerrainMesher
    {
        /// <summary>Côté d'un bloc, en cellules (contrainte de rendu, pas une valeur de jeu).</summary>
        public const int ChunkSize = 64;

        /// <summary>Niveau de détail le plus grossier : un sommet tous les 8 m.</summary>
        public const int MaxLod = 3;

        /// <summary>Poids par sommet : 9 sols arrondis à 12 (trois <c>Vector4</c>).</summary>
        public const int WeightStride = 12;

        private const float CmPerM = 100f;

        public static int ChunksAlong(int cells) => (cells + ChunkSize - 1) / ChunkSize;

        public static ChunkMesh CreateGroundBuffer()
        {
            int n = ChunkSize + 1;
            return new ChunkMesh(n * n + 4 * n, ChunkSize * ChunkSize * 6 + 4 * ChunkSize * 6, true, false);
        }

        public static ChunkMesh CreateWaterBuffer() =>
            new ChunkMesh(ChunkSize * ChunkSize * 4, ChunkSize * ChunkSize * 6, false, true);

        public static void BuildGround(TacticalMap map, TerrainStyle style, int cx, int cy, int lod, ChunkMesh into)
        {
            if ((uint)lod > MaxLod)
            {
                throw new ArgumentOutOfRangeException(nameof(lod));
            }
            int x0 = Origin(map.Width, cx), y0 = Origin(map.Height, cy);
            int spanX = Math.Min(ChunkSize, map.Width - x0), spanY = Math.Min(ChunkSize, map.Height - y0);
            int step = 1 << lod;
            int nx = (spanX + step - 1) / step + 1, ny = (spanY + step - 1) / step + 1;
            float[] pos = into.Positions, nrm = into.Normals, w = into.Weights;
            int v = 0;
            for (int j = 0; j < ny; j++)
            {
                int y = y0 + Math.Min(j * step, spanY);
                for (int i = 0; i < nx; i++, v++)
                {
                    int x = x0 + Math.Min(i * step, spanX);
                    pos[v * 3] = x;
                    pos[v * 3 + 1] = CornerHeight(map, x, y);
                    pos[v * 3 + 2] = y;
                    int xl = Math.Max(x - step, 0), xr = Math.Min(x + step, map.Width);
                    int yd = Math.Max(y - step, 0), yu = Math.Min(y + step, map.Height);
                    float gx = (CornerHeight(map, xr, y) - CornerHeight(map, xl, y)) / (xr - xl);
                    float gz = (CornerHeight(map, x, yu) - CornerHeight(map, x, yd)) / (yu - yd);
                    float inv = 1f / MathF.Sqrt(gx * gx + 1f + gz * gz);
                    nrm[v * 3] = -gx * inv;
                    nrm[v * 3 + 1] = inv;
                    nrm[v * 3 + 2] = -gz * inv;
                    CornerWeights(map, x, y, w, v * WeightStride);
                }
            }
            int[] idx = into.Indices;
            int k = 0;
            for (int j = 0; j + 1 < ny; j++)
            {
                for (int i = 0; i + 1 < nx; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    idx[k++] = a; idx[k++] = c; idx[k++] = b; // sens horaire vu du dessus
                    idx[k++] = b; idx[k++] = c; idx[k++] = d;
                }
            }
            Skirt(into, ref v, ref k, 0, 1, nx, style.SkirtM);                // bord sud
            Skirt(into, ref v, ref k, (ny - 1) * nx, 1, nx, style.SkirtM);    // bord nord
            Skirt(into, ref v, ref k, 0, nx, ny, style.SkirtM);               // bord ouest
            Skirt(into, ref v, ref k, nx - 1, nx, ny, style.SkirtM);          // bord est
            into.VertexCount = v;
            into.IndexCount = k;
        }

        /// <summary>Plan d'eau du bloc : un quadrilatère par cellule d'eau, <see cref="TerrainStyle.WaterSurfaceM"/> au-dessus du sol.</summary>
        public static void BuildWater(TacticalMap map, TerrainStyle style, int cx, int cy, ChunkMesh into)
        {
            int x0 = Origin(map.Width, cx), y0 = Origin(map.Height, cy);
            int x1 = Math.Min(x0 + ChunkSize, map.Width), y1 = Math.Min(y0 + ChunkSize, map.Height);
            ReadOnlySpan<GroundType> grounds = map.Grounds;
            ReadOnlySpan<int> heights = map.Heights;
            float[] pos = into.Positions, nrm = into.Normals, col = into.Colors;
            int v = 0, k = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    GroundType g = grounds[y * map.Width + x];
                    if (g != GroundType.ShallowWater && g != GroundType.DeepWater)
                    {
                        continue;
                    }
                    RgbColor c = g == GroundType.DeepWater ? style.DeepWater : style.ShallowWater;
                    float h = heights[y * map.Width + x] / CmPerM + style.WaterSurfaceM;
                    for (int q = 0; q < 4; q++)
                    {
                        int o = (v + q) * 3;
                        pos[o] = x + (q & 1);
                        pos[o + 1] = h;
                        pos[o + 2] = y + (q >> 1);
                        nrm[o] = 0f;
                        nrm[o + 1] = 1f;
                        nrm[o + 2] = 0f;
                        col[o] = c.R / 255f;
                        col[o + 1] = c.G / 255f;
                        col[o + 2] = c.B / 255f;
                    }
                    int[] idx = into.Indices;
                    idx[k++] = v; idx[k++] = v + 2; idx[k++] = v + 1;
                    idx[k++] = v + 1; idx[k++] = v + 2; idx[k++] = v + 3;
                    v += 4;
                }
            }
            into.VertexCount = v;
            into.IndexCount = k;
        }

        private static int Origin(int cells, int chunk)
        {
            if ((uint)chunk >= (uint)ChunksAlong(cells))
            {
                throw new ArgumentOutOfRangeException(nameof(chunk), chunk, "bloc hors de la carte");
            }
            return chunk * ChunkSize;
        }

        /// <summary>Hauteur (m) du coin (x, y) : moyenne des quatre cellules qui le touchent, bornées à la carte.</summary>
        private static float CornerHeight(TacticalMap map, int x, int y)
        {
            ReadOnlySpan<int> h = map.Heights;
            int xa = Math.Max(x - 1, 0), xb = Math.Min(x, map.Width - 1);
            int ya = Math.Max(y - 1, 0) * map.Width, yb = Math.Min(y, map.Height - 1) * map.Width;
            long sum = (long)h[ya + xa] + h[ya + xb] + h[yb + xa] + h[yb + xb];
            return sum / (4 * CmPerM);
        }

        private static void CornerWeights(TacticalMap map, int x, int y, float[] w, int offset)
        {
            ReadOnlySpan<GroundType> g = map.Grounds;
            Array.Clear(w, offset, WeightStride);
            int xa = Math.Max(x - 1, 0), xb = Math.Min(x, map.Width - 1);
            int ya = Math.Max(y - 1, 0) * map.Width, yb = Math.Min(y, map.Height - 1) * map.Width;
            w[offset + (int)g[ya + xa]] += 0.25f;
            w[offset + (int)g[ya + xb]] += 0.25f;
            w[offset + (int)g[yb + xa]] += 0.25f;
            w[offset + (int)g[yb + xb]] += 0.25f;
        }

        /// <summary>Duplique <paramref name="count"/> sommets de bord (pas <paramref name="stride"/>) abaissés, et les relie au bord.</summary>
        private static void Skirt(ChunkMesh m, ref int v, ref int k, int first, int stride, int count, float depth)
        {
            int start = v;
            for (int s = 0; s < count; s++, v++)
            {
                int src = first + s * stride;
                Array.Copy(m.Positions, src * 3, m.Positions, v * 3, 3);
                m.Positions[v * 3 + 1] -= depth;
                Array.Copy(m.Normals, src * 3, m.Normals, v * 3, 3);
                Array.Copy(m.Weights, src * WeightStride, m.Weights, v * WeightStride, WeightStride);
            }
            for (int s = 0; s + 1 < count; s++)
            {
                int top0 = first + s * stride, top1 = top0 + stride, bot0 = start + s, bot1 = bot0 + 1;
                m.Indices[k++] = top0; m.Indices[k++] = bot0; m.Indices[k++] = top1;
                m.Indices[k++] = top1; m.Indices[k++] = bot0; m.Indices[k++] = bot1;
            }
        }
    }
}
