using System;
using System.Collections.Generic;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Graphe abstrait pour les longues distances (T-S3-03, chemin hiérarchique) : la grille est découpée en clusters de
    /// côté <see cref="ClusterSize"/> (32, alignés sur les zones sales de T-S2-04). Dans chaque cluster, les cellules
    /// franchissables sont étiquetées par composante (8-connexe sans coin coupé, sans sortir du cluster). Sur chaque
    /// frontière entre deux clusters voisins, chaque suite de cellules franchissables des deux côtés donne une entrée en son
    /// milieu : deux nœuds (un par côté) reliés par un pas droit. Deux nœuds d'un même cluster et d'une même composante
    /// sont reliés par une arête estimée : distance octile × moyenne des coûts des deux cellules (pas de recherche à la
    /// construction ; le chemin exact vient du raffinement). Complet : un chemin existe sur la grille si et seulement si le
    /// graphe en donne un. Construction en ordre fixe (clusters par lignes, frontières verticales puis horizontales).
    /// </summary>
    public sealed class ClusterGraph
    {
        private readonly NavGrid _grid;
        private readonly int[] _component;
        private readonly int[] _cellNode;
        private readonly int[] _nodeCell;
        private readonly int[] _edgeStart;
        private readonly int[] _edgeTarget;
        private readonly int[] _edgeCost;
        private readonly int[] _clusterNodeStart;
        private readonly int[] _clusterNodes;

        public ClusterGraph(NavGrid grid, int clusterSize)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (clusterSize < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(clusterSize), clusterSize, "cluster de moins de 2 cellules");
            }
            ClusterSize = clusterSize;
            ClustersX = (grid.Width + clusterSize - 1) / clusterSize;
            ClustersY = (grid.Height + clusterSize - 1) / clusterSize;
            _component = new int[grid.CellCount];
            _cellNode = new int[grid.CellCount];
            _cellNode.AsSpan().Fill(-1);
            LabelComponents();

            var cells = new List<int>();
            var links = new List<long>(); // (nœud a << 32) | nœud b, arêtes entre clusters
            FindEntrances(cells, links);
            _nodeCell = cells.ToArray();

            int clusters = ClustersX * ClustersY;
            _clusterNodeStart = new int[clusters + 1];
            for (int n = 0; n < _nodeCell.Length; n++)
            {
                _clusterNodeStart[ClusterOfCell(_nodeCell[n]) + 1]++;
            }
            for (int c = 0; c < clusters; c++)
            {
                _clusterNodeStart[c + 1] += _clusterNodeStart[c];
            }
            _clusterNodes = new int[_nodeCell.Length];
            var fill = new int[clusters];
            for (int n = 0; n < _nodeCell.Length; n++)
            {
                int c = ClusterOfCell(_nodeCell[n]);
                _clusterNodes[_clusterNodeStart[c] + fill[c]++] = n;
            }

            var adjacency = new List<int>[_nodeCell.Length];
            for (int n = 0; n < adjacency.Length; n++)
            {
                adjacency[n] = new List<int>();
            }
            foreach (long link in links)
            {
                adjacency[(int)(link >> 32)].Add((int)link);
            }
            for (int c = 0; c < clusters; c++)
            {
                for (int i = _clusterNodeStart[c]; i < _clusterNodeStart[c + 1]; i++)
                {
                    for (int j = _clusterNodeStart[c]; j < _clusterNodeStart[c + 1]; j++)
                    {
                        int a = _clusterNodes[i], b = _clusterNodes[j];
                        if (a != b && _component[_nodeCell[a]] == _component[_nodeCell[b]])
                        {
                            adjacency[a].Add(b);
                        }
                    }
                }
            }
            _edgeStart = new int[_nodeCell.Length + 1];
            int edges = 0;
            for (int n = 0; n < adjacency.Length; n++)
            {
                _edgeStart[n] = edges;
                edges += adjacency[n].Count;
            }
            _edgeStart[adjacency.Length] = edges;
            _edgeTarget = new int[edges];
            _edgeCost = new int[edges];
            for (int n = 0; n < adjacency.Length; n++)
            {
                for (int k = 0; k < adjacency[n].Count; k++)
                {
                    int target = adjacency[n][k];
                    _edgeTarget[_edgeStart[n] + k] = target;
                    _edgeCost[_edgeStart[n] + k] = EstimateCost(_nodeCell[n], _nodeCell[target]);
                }
            }
        }

        public int ClusterSize { get; }

        public int ClustersX { get; }

        public int ClustersY { get; }

        public int NodeCount => _nodeCell.Length;

        internal NavGrid Grid => _grid;

        /// <summary>Composante de la cellule dans son cluster (identifiant unique sur la carte), 0 si infranchissable.</summary>
        public int ComponentOf(int cell) => _component[cell];

        public int ClusterOf(int x, int y) => (y / ClusterSize * ClustersX) + (x / ClusterSize);

        internal int ClusterOfCell(int cell) => ClusterOf(cell % _grid.Width, cell / _grid.Width);

        internal int NodeCell(int node) => _nodeCell[node];

        internal int EdgeStart(int node) => _edgeStart[node];

        internal int EdgeEnd(int node) => _edgeStart[node + 1];

        internal int EdgeTarget(int edge) => _edgeTarget[edge];

        internal int EdgeCost(int edge) => _edgeCost[edge];

        internal int ClusterNodeStart(int cluster) => _clusterNodeStart[cluster];

        internal int ClusterNodeEnd(int cluster) => _clusterNodeStart[cluster + 1];

        internal int ClusterNode(int index) => _clusterNodes[index];

        /// <summary>Coût estimé entre deux cellules d'une même composante, ou d'un pas entre deux cellules voisines.</summary>
        internal int EstimateCost(int a, int b)
        {
            int w = _grid.Width;
            ReadOnlySpan<int> costs = _grid.Costs;
            int ax = a % w, ay = a / w, bx = b % w, by = b / w;
            if (Math.Abs(ax - bx) <= 1 && Math.Abs(ay - by) <= 1)
            {
                return costs[b] * (ax == bx || ay == by ? NavGrid.StraightStep : NavGrid.DiagonalStep);
            }
            return NavGrid.Octile(ax, ay, bx, by) * ((costs[a] + costs[b]) / 2);
        }

        /// <summary>Rectangle du cluster de la cellule, bornes comprises.</summary>
        internal void ClusterBounds(int cell, out int minX, out int minY, out int maxX, out int maxY)
        {
            int x = cell % _grid.Width, y = cell / _grid.Width;
            minX = x / ClusterSize * ClusterSize;
            minY = y / ClusterSize * ClusterSize;
            maxX = Math.Min(minX + ClusterSize, _grid.Width) - 1;
            maxY = Math.Min(minY + ClusterSize, _grid.Height) - 1;
        }

        private void LabelComponents()
        {
            int w = _grid.Width, h = _grid.Height, next = 0;
            var stack = new int[ClusterSize * ClusterSize];
            for (int cy = 0; cy < ClustersY; cy++)
            {
                for (int cx = 0; cx < ClustersX; cx++)
                {
                    int x0 = cx * ClusterSize, y0 = cy * ClusterSize;
                    int x1 = Math.Min(x0 + ClusterSize, w) - 1, y1 = Math.Min(y0 + ClusterSize, h) - 1;
                    for (int y = y0; y <= y1; y++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int cell = (y * w) + x;
                            if (_component[cell] != 0 || !_grid.IsPassable(x, y))
                            {
                                continue;
                            }
                            int id = ++next, top = 0;
                            _component[cell] = id;
                            stack[top++] = cell;
                            while (top > 0)
                            {
                                int c = stack[--top], px = c % w, py = c / w;
                                for (int dy = -1; dy <= 1; dy++)
                                {
                                    for (int dx = -1; dx <= 1; dx++)
                                    {
                                        int nx = px + dx, ny = py + dy;
                                        if ((dx == 0 && dy == 0) || nx < x0 || ny < y0 || nx > x1 || ny > y1
                                            || _component[(ny * w) + nx] != 0 || !_grid.CanStep(px, py, dx, dy))
                                        {
                                            continue;
                                        }
                                        _component[(ny * w) + nx] = id;
                                        stack[top++] = (ny * w) + nx;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void FindEntrances(List<int> cells, List<long> links)
        {
            int w = _grid.Width, h = _grid.Height;
            // Frontières verticales (entre x0 et x0 + 1), puis horizontales (entre y0 et y0 + 1).
            for (int vertical = 1; vertical >= 0; vertical--)
            {
                int borders = vertical == 1 ? ClustersX - 1 : ClustersY - 1;
                int length = vertical == 1 ? h : w;
                for (int b = 0; b < borders; b++)
                {
                    int edge = ((b + 1) * ClusterSize) - 1;
                    int run = -1;
                    for (int t = 0; t <= length; t++)
                    {
                        bool newSegment = t < length && t % ClusterSize == 0; // une suite ne déborde pas d'un cluster
                        bool both = t < length && (vertical == 1
                            ? _grid.IsPassable(edge, t) && _grid.IsPassable(edge + 1, t)
                            : _grid.IsPassable(t, edge) && _grid.IsPassable(t, edge + 1));
                        if (run >= 0 && (!both || newSegment))
                        {
                            int mid = (run + t - 1) / 2;
                            int a = vertical == 1 ? (mid * w) + edge : (edge * w) + mid;
                            int c = vertical == 1 ? a + 1 : a + w;
                            int na = NodeAt(a, cells), nc = NodeAt(c, cells);
                            links.Add(((long)na << 32) | (uint)nc);
                            links.Add(((long)nc << 32) | (uint)na);
                            run = -1;
                        }
                        if (both && run < 0)
                        {
                            run = t;
                        }
                    }
                }
            }
        }

        private int NodeAt(int cell, List<int> cells)
        {
            if (_cellNode[cell] < 0)
            {
                _cellNode[cell] = cells.Count;
                cells.Add(cell);
            }
            return _cellNode[cell];
        }
    }
}
