using System;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Routes par A* entre points d'intérêt (T-S2-03), sur la grille à huit voisins. Coût d'un pas : coût plat du profil
    /// (× √2 en diagonale, arrondi à 1414/1000), plus le dénivelé en centimètres × coût de pente, plus le coût de l'eau
    /// franchie (un pont) ; sur une route existante, un pourcentage du coût plat, pour que les routes se rejoignent.
    /// Heuristique : distance de Tchebychev × coût minimal d'un pas (admissible). Clés du tas départagées par l'indice.
    /// </summary>
    internal sealed class RoadPlanner
    {
        private const int IndexBits = 21;

        private readonly TacticalMap _map;
        private readonly RegionProfile _profile;
        private readonly MinHeap _heap;
        private readonly int[] _cost;
        private readonly int[] _parent;
        private readonly int[] _stamp;
        private readonly bool[] _closed;
        private int _route;

        internal RoadPlanner(TacticalMap map, RegionProfile profile, MinHeap heap)
        {
            _map = map;
            _profile = profile;
            _heap = heap;
            _cost = new int[map.CellCount];
            _parent = new int[map.CellCount];
            _stamp = new int[map.CellCount];
            _closed = new bool[map.CellCount];
        }

        /// <summary>Trace la route la moins chère de <paramref name="from"/> à <paramref name="to"/> et la peint en <see cref="GroundType.Road"/>.</summary>
        internal void Connect(int from, int to)
        {
            int w = _map.Width, h = _map.Height;
            int step = _profile.RoadStepCost, diagonal = step * 1414 / 1000;
            int minStep = Math.Max(1, step * _profile.RoadReusePercent / 100);
            int tx = to % w, ty = to / w;
            Span<int> heights = _map.Heights;
            Span<GroundType> grounds = _map.Grounds;
            _route++;
            Array.Clear(_closed, 0, _closed.Length);
            _heap.Clear();
            Visit(from, -1, 0, minStep, tx, ty);
            while (_heap.Count > 0)
            {
                int c = (int)(_heap.Pop() & ((1L << IndexBits) - 1));
                if (_closed[c])
                {
                    continue;
                }
                _closed[c] = true;
                if (c == to)
                {
                    break;
                }
                int cx = c % w, cy = c / w;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if ((dx == 0 && dy == 0) || (uint)x >= (uint)w || (uint)y >= (uint)h || _closed[y * w + x])
                        {
                            continue;
                        }
                        int nb = y * w + x, flat = dx != 0 && dy != 0 ? diagonal : step, move;
                        GroundType g = grounds[nb];
                        if (g == GroundType.Road)
                        {
                            move = Math.Max(1, flat * _profile.RoadReusePercent / 100);
                        }
                        else
                        {
                            bool water = g == GroundType.ShallowWater || g == GroundType.DeepWater;
                            move = flat + _profile.RoadSlopeCost * Math.Abs(heights[nb] - heights[c]) + (water ? _profile.RoadWaterCost : 0);
                        }
                        Visit(nb, c, _cost[c] + move, minStep, tx, ty);
                    }
                }
            }
            for (int c = to; c >= 0; c = _parent[c])
            {
                Paint(c % w, c / w);
            }
        }

        private void Visit(int cell, int parent, int cost, int minStep, int tx, int ty)
        {
            if (_stamp[cell] == _route && _cost[cell] <= cost)
            {
                return;
            }
            _stamp[cell] = _route;
            _cost[cell] = cost;
            _parent[cell] = parent;
            int w = _map.Width;
            long estimate = cost + (long)minStep * Math.Max(Math.Abs(cell % w - tx), Math.Abs(cell / w - ty));
            _heap.Push((estimate << IndexBits) | (long)cell);
        }

        private void Paint(int cx, int cy)
        {
            int low = -(_profile.RoadWidthM - 1) / 2, high = _profile.RoadWidthM / 2;
            Span<GroundType> grounds = _map.Grounds;
            for (int y = cy + low; y <= cy + high; y++)
            {
                for (int x = cx + low; x <= cx + high; x++)
                {
                    if (_map.InBounds(x, y))
                    {
                        grounds[y * _map.Width + x] = GroundType.Road;
                    }
                }
            }
        }
    }
}
