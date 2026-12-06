using System.Collections.Generic;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Villages par découpage de parcelles (T-S2-03). L'emprise carrée d'un village est coupée récursivement selon son
    /// plus grand côté, à une position tirée entre 2/5 et 3/5, en laissant une rue pavée à chaque coupe, jusqu'à des
    /// parcelles d'au plus la taille du profil. Chaque parcelle reçoit une maison en retrait de la marge, si son
    /// emprise ne touche ni eau ni route. L'emprise est réservée : ni bois ni fortification.
    /// </summary>
    internal static class Settlements
    {
        internal static void Build(TacticalMap map, RegionProfile p, int center, Pcg32 rng, byte[] reserved, List<int> houses)
        {
            int w = map.Width, r = p.TownRadiusM;
            int x0 = System.Math.Max(0, center % w - r), y0 = System.Math.Max(0, center / w - r);
            int x1 = System.Math.Min(w, center % w + r + 1), y1 = System.Math.Min(map.Height, center / w + r + 1);
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    reserved[y * w + x] = 1;
                }
            }
            var pending = new Stack<(int X, int Y, int W, int H)>();
            pending.Push((x0, y0, x1 - x0, y1 - y0));
            while (pending.Count > 0)
            {
                (int x, int y, int lw, int lh) = pending.Pop();
                if (lw <= p.LotSizeM && lh <= p.LotSizeM)
                {
                    House(map, p, x + p.HouseMarginM, y + p.HouseMarginM, lw - 2 * p.HouseMarginM, lh - 2 * p.HouseMarginM, houses);
                    continue;
                }
                bool vertical = lw >= lh;
                int length = vertical ? lw : lh;
                int cut = length * 2 / 5 + rng.NextInt(0, length / 5 + 1);
                int rest = length - cut - p.StreetWidthM;
                if (vertical)
                {
                    Street(map, x + cut, y, p.StreetWidthM, lh);
                    pending.Push((x, y, cut, lh));
                    if (rest > 0)
                    {
                        pending.Push((x + cut + p.StreetWidthM, y, rest, lh));
                    }
                }
                else
                {
                    Street(map, x, y + cut, lw, p.StreetWidthM);
                    pending.Push((x, y, lw, cut));
                    if (rest > 0)
                    {
                        pending.Push((x, y + cut + p.StreetWidthM, lw, rest));
                    }
                }
            }
        }

        private static void Street(TacticalMap map, int x0, int y0, int sw, int sh)
        {
            for (int y = y0; y < y0 + sh; y++)
            {
                for (int x = x0; x < x0 + sw; x++)
                {
                    int i = map.Index(x, y);
                    GroundType g = map.Grounds[i];
                    if (g != GroundType.Road && g != GroundType.ShallowWater && g != GroundType.DeepWater)
                    {
                        map.Grounds[i] = GroundType.Cobblestone;
                    }
                }
            }
        }

        private static void House(TacticalMap map, RegionProfile p, int x0, int y0, int hw, int hh, List<int> houses)
        {
            if (hw < 1 || hh < 1)
            {
                return;
            }
            for (int y = y0; y < y0 + hh; y++)
            {
                for (int x = x0; x < x0 + hw; x++)
                {
                    GroundType g = map.Grounds[map.Index(x, y)];
                    if (g == GroundType.Road || g == GroundType.ShallowWater || g == GroundType.DeepWater)
                    {
                        return;
                    }
                }
            }
            houses.Add(x0);
            houses.Add(y0);
            houses.Add(hw);
            houses.Add(hh);
        }
    }
}
