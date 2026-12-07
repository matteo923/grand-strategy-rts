using System;
using Sim.Tactical.MapGen;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Recherche sur le graphe des régions de clusters (T-S3-03), d'un seul tenant : au plus
    /// <see cref="NavGrid.RegionCount"/> régions développées. <see cref="Run"/> : A* d'une région vers une autre
    /// (heuristique octile entre centres × poids minimal), ou Dijkstra complet depuis une région si la cible est -1.
    /// <see cref="Parent"/> donne ensuite la région précédente (vers la source) de chaque région atteinte.
    /// Clés du tas : coût &lt;&lt; 24 | région (moins de 2^20 régions, une par cellule au plus).
    /// </summary>
    internal sealed class RegionSearch
    {
        private const int RegionBits = 24;

        private readonly NavGrid _grid;
        private readonly MinHeap _heap = new MinHeap(1024);
        private long[] _g = Array.Empty<long>();
        private int[] _parent = Array.Empty<int>();
        private int[] _seen = Array.Empty<int>();
        private int[] _closed = Array.Empty<int>();
        private int _generation;

        internal RegionSearch(NavGrid grid) => _grid = grid;

        internal bool Reached(int region) => _closed[region] == _generation;

        internal int Parent(int region) => _parent[region];

        /// <summary>Rend vrai si <paramref name="target"/> est atteinte (toujours vrai pour un Dijkstra complet).</summary>
        internal bool Run(int source, int target, ref int budget)
        {
            if (_g.Length != _grid.RegionCount)
            {
                int n = _grid.RegionCount;
                _g = new long[n];
                _parent = new int[n];
                _seen = new int[n];
                _closed = new int[n];
            }
            _generation++;
            _heap.Clear();
            Open(source, 0, -1, 0);
            long minWeight = _grid.MinWeight;
            while (_heap.Count > 0)
            {
                budget--;
                int r = (int)(_heap.Pop() & ((1L << RegionBits) - 1));
                if (_closed[r] == _generation)
                {
                    continue;
                }
                _closed[r] = _generation;
                if (r == target)
                {
                    return true;
                }
                for (int e = _grid.EdgeStart(r); e < _grid.EdgeEnd(r); e++)
                {
                    int t = _grid.EdgeTarget(e);
                    long g = _g[r] + _grid.EdgeCost(e);
                    if (_closed[t] == _generation || (_seen[t] == _generation && _g[t] <= g))
                    {
                        continue;
                    }
                    long h = target < 0 ? 0
                        : NavGrid.Octile(_grid.CentreX(target) - _grid.CentreX(t), _grid.CentreY(target) - _grid.CentreY(t)) * minWeight;
                    Open(t, g, r, h);
                }
            }
            return target < 0;
        }

        private void Open(int region, long g, int parent, long h)
        {
            _seen[region] = _generation;
            _g[region] = g;
            _parent[region] = parent;
            _heap.Push(((g + h) << RegionBits) | (long)region);
        }
    }
}
