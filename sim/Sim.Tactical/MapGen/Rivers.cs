using System;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Rivières par accumulation d'écoulement (T-S2-03). Une inondation prioritaire depuis les bords (« priority flood »
    /// avec pente d'un centimètre) comble les cuvettes et donne à chaque cellule la cellule vers laquelle elle s'écoule ;
    /// la surface drainée s'accumule en remontant l'ordre d'inondation. Une cellule qui draine au moins le seuil du
    /// profil devient un lit de rivière (profonde au-delà du seuil × facteur), élargi et bordé de berges humides.
    /// </summary>
    internal static class Rivers
    {
        private const int IndexBits = 21; // 1 024 × 1 024 = 2^20 cellules au plus

        internal static void Carve(TacticalMap map, RegionProfile profile, MinHeap heap)
        {
            if (profile.RiverThresholdCells == 0)
            {
                return;
            }
            int w = map.Width, h = map.Height, n = map.CellCount;
            Span<int> heights = map.Heights;
            var filled = new int[n];
            heights.CopyTo(filled);
            var closed = new bool[n];
            var receiver = new int[n];
            var order = new int[n];
            heap.Clear();
            for (int i = 0; i < n; i++)
            {
                int x = i % w, y = i / w;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                {
                    closed[i] = true;
                    receiver[i] = -1;
                    heap.Push(((long)filled[i] << IndexBits) | (long)i);
                }
            }
            int popped = 0;
            while (heap.Count > 0)
            {
                int c = (int)(heap.Pop() & ((1L << IndexBits) - 1));
                order[popped++] = c;
                int cx = c % w, cy = c / w;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if ((uint)x >= (uint)w || (uint)y >= (uint)h || closed[y * w + x])
                        {
                            continue;
                        }
                        int nb = y * w + x;
                        closed[nb] = true;
                        receiver[nb] = c;
                        filled[nb] = Math.Max(filled[nb], filled[c] + 1);
                        heap.Push(((long)filled[nb] << IndexBits) | (long)nb);
                    }
                }
            }
            var drained = new int[n];
            for (int k = n - 1; k >= 0; k--)
            {
                int c = order[k];
                drained[c]++;
                if (receiver[c] >= 0)
                {
                    drained[receiver[c]] += drained[c];
                }
            }
            Paint(map, profile, drained);
        }

        private static void Paint(TacticalMap map, RegionProfile profile, int[] drained)
        {
            int w = map.Width, h = map.Height;
            int bed = (profile.RiverWidthM - 1) / 2, reach = bed + profile.RiverBankM;
            long deep = (long)profile.RiverThresholdCells * profile.RiverDeepFactor;
            Span<GroundType> grounds = map.Grounds;
            Span<byte> wetness = map.Wetness;
            for (int c = 0; c < drained.Length; c++)
            {
                if (drained[c] < profile.RiverThresholdCells)
                {
                    continue;
                }
                GroundType water = drained[c] >= deep ? GroundType.DeepWater : GroundType.ShallowWater;
                int cx = c % w, cy = c / w;
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if ((uint)x >= (uint)w || (uint)y >= (uint)h)
                        {
                            continue;
                        }
                        int i = y * w + x;
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) <= bed)
                        {
                            if (grounds[i] != GroundType.DeepWater)
                            {
                                grounds[i] = water;
                            }
                        }
                        else if (wetness[i] < profile.RiverBankWetness)
                        {
                            wetness[i] = (byte)profile.RiverBankWetness;
                        }
                    }
                }
            }
        }
    }
}
