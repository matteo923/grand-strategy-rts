using System;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Bois (T-S2-03). Le masque prend, parmi les cellules d'herbe, de boue ou de neige hors des villages, celles où un
    /// bruit fractal est le plus fort, jusqu'à la part de la carte demandée (quantile exact par histogramme, égalités
    /// départagées par l'indice de cellule). Les arbres sont posés dans le masque par échantillonnage de Poisson (tirs
    /// au hasard, un tir par cellule boisée, rejetés à moins de l'espacement minimal d'un arbre déjà posé).
    /// </summary>
    internal static class Woodland
    {
        internal static byte[] Mask(TacticalMap map, RegionProfile profile, byte[] reserved, uint noiseSeed)
        {
            int n = map.CellCount, w = map.Width;
            var value = new int[n];
            var histogram = new int[ValueNoise.One];
            Span<GroundType> grounds = map.Grounds;
            int eligible = 0;
            for (int i = 0; i < n; i++)
            {
                GroundType g = grounds[i];
                bool open = g == GroundType.Grass || g == GroundType.Mud || g == GroundType.Snow;
                if (!open || reserved[i] != 0)
                {
                    value[i] = -1;
                    continue;
                }
                value[i] = ValueNoise.Fractal(i % w, i / w, profile.ReliefWavelengthM, profile.ReliefOctaves, noiseSeed);
                histogram[value[i]]++;
                eligible++;
            }
            int target = (int)Math.Min(eligible, (long)profile.WoodsPercent * n / 100);
            int threshold = ValueNoise.One, above = 0;
            while (threshold > 0 && above + histogram[threshold - 1] <= target)
            {
                above += histogram[--threshold];
            }
            int atThreshold = target - above; // cellules à prendre parmi celles qui valent threshold - 1
            var woods = new byte[n];
            for (int i = 0; i < n; i++)
            {
                if (value[i] >= threshold || (value[i] == threshold - 1 && atThreshold-- > 0))
                {
                    woods[i] = 1;
                }
            }
            return woods;
        }

        internal static int[] Trees(TacticalMap map, byte[] woods, int spacing, Pcg32 rng)
        {
            int n = map.CellCount, w = map.Width, h = map.Height, count = 0;
            for (int i = 0; i < n; i++)
            {
                count += woods[i];
            }
            var cells = new int[count];
            for (int i = 0, k = 0; i < n; i++)
            {
                if (woods[i] != 0)
                {
                    cells[k++] = i;
                }
            }
            var taken = new bool[n];
            var trees = new int[count];
            int placed = 0, r2 = spacing * spacing;
            for (int attempt = 0; attempt < count; attempt++)
            {
                int c = cells[rng.NextUInt((uint)count)], cx = c % w, cy = c / w;
                if (!taken[c] && Free(taken, w, h, cx, cy, spacing, r2))
                {
                    taken[c] = true;
                    trees[placed++] = c;
                }
            }
            Array.Resize(ref trees, placed);
            Array.Sort(trees);
            return trees;
        }

        private static bool Free(bool[] taken, int w, int h, int cx, int cy, int r, int r2)
        {
            for (int y = Math.Max(0, cy - r); y <= Math.Min(h - 1, cy + r); y++)
            {
                for (int x = Math.Max(0, cx - r); x <= Math.Min(w - 1, cx + r); x++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy < r2 && taken[y * w + x])
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
