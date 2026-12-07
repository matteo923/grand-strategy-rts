using System;
using Sim.Tactical.MapGen;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Recherche fine sur la grille (T-S3-03), reprenable d'un tick à l'autre : <see cref="Run"/> développe au plus le
    /// budget donné de cellules puis rend la main. Deux modes : A* du départ vers le but (heuristique octile × poids
    /// minimal, admissible) ; Dijkstra inverse depuis le but sans cible, qui écrit dans un champ de flux la direction du pas
    /// suivant de chaque cellule fermée. Seules les cellules des régions marquées (<see cref="AllowRegion"/>) sont
    /// visitées. Clés du tas : coût &lt;&lt; 20 | cellule (au plus 2^20 cellules), ordre total donc déterministe.
    /// Une seule recherche à la fois ; tableaux par cellule marqués par génération (aucun effacement, aucune allocation).
    /// </summary>
    internal sealed class GridSearch
    {
        internal const byte AtGoal = 9;

        /// <summary>Bits des deux voisins droits qu'exige chaque diagonale (SE, SO, NO, NE).</summary>
        private static readonly int[] DiagonalNeeds = { 1 | 2, 4 | 2, 4 | 8, 1 | 8 };

        private const int CellBits = 20;

        private readonly NavGrid _grid;
        private readonly Node[] _nodes;
        private readonly MinHeap _heap;
        private int[] _allowed = Array.Empty<int>();
        private int _generation;
        private int _goal;
        private long _heuristic;
        private byte[] _field = Array.Empty<byte>();

        internal GridSearch(NavGrid grid)
        {
            _grid = grid;
            int n = grid.CellCount;
            if (n > 1 << CellBits)
            {
                throw new ArgumentOutOfRangeException(nameof(grid), n, "trop de cellules pour la clé du tas");
            }
            _nodes = new Node[n];
            _heap = new MinHeap(4096);
        }

        /// <summary>Commence un couloir vide (régions à marquer ensuite).</summary>
        internal void ClearCorridor()
        {
            if (_allowed.Length != _grid.RegionCount)
            {
                _allowed = new int[_grid.RegionCount];
            }
            _generation++;
        }

        internal void AllowRegion(int region) => _allowed[region] = _generation;

        internal bool IsAllowed(int region) => _allowed[region] == _generation;

        /// <summary>
        /// A* de <paramref name="start"/> à <paramref name="goal"/> (cellules franchissables du couloir), heuristique octile ×
        /// poids minimal × <paramref name="heuristicWeight256"/> / 256 (256 : admissible, chemin de coût minimal).
        /// </summary>
        internal void BeginForward(int start, int goal, long heuristicWeight256)
        {
            _heuristic = _grid.MinWeight * heuristicWeight256;
            _field = Array.Empty<byte>();
            _goal = goal;
            _heap.Clear();
            Open(start, 0, -1);
        }

        /// <summary>Dijkstra inverse depuis <paramref name="goal"/> ; écrit les directions dans <paramref name="field"/>.</summary>
        internal void BeginReverse(int goal, byte[] field)
        {
            _field = field;
            _goal = goal;
            _heap.Clear();
            Open(goal, 0, -1);
        }

        /// <summary>
        /// Développe au plus <paramref name="budget"/> cellules (décompté). Rend vrai quand la recherche est finie :
        /// <paramref name="found"/> dit si le but (A*) est atteint ; en mode inverse, fini = couloir épuisé.
        /// </summary>
        internal bool Run(ref int budget, out bool found)
        {
            found = false;
            int width = _grid.Width, height = _grid.Height;
            int[] weights = _grid.WeightArray;
            int[] regions = _grid.RegionArray;
            bool forward = _field.Length == 0;
            int goalX = _goal % width, goalY = _goal / width;
            while (budget > 0)
            {
                if (_heap.Count == 0)
                {
                    return true;
                }
                budget--;
                int c = (int)(_heap.Pop() & ((1L << CellBits) - 1));
                ref Node node = ref _nodes[c];
                if (node.Closed == _generation)
                {
                    continue;
                }
                node.Closed = _generation;
                long gc = node.G;
                if (_field.Length != 0)
                {
                    _field[c] = node.Parent < 0 ? AtGoal : Direction(node.Parent - c, width);
                }
                else if (c == _goal)
                {
                    found = true;
                    return true;
                }
                int cx = c % width, cy = c / width;
                // Voisins droits franchissables (bits 0 à 3, ordre de NavGrid.Dx) ; une diagonale exige ses deux droits.
                int open = (cx + 1 < width && weights[c + 1] != 0 ? 1 : 0)
                    | (cy + 1 < height && weights[c + width] != 0 ? 2 : 0)
                    | (cx > 0 && weights[c - 1] != 0 ? 4 : 0)
                    | (cy > 0 && weights[c - width] != 0 ? 8 : 0);
                for (int d = 0; d < 8; d++)
                {
                    if ((d < 4 && (open & (1 << d)) == 0) || (d >= 4 && (open & DiagonalNeeds[d - 4]) != DiagonalNeeds[d - 4]))
                    {
                        continue;
                    }
                    int n = c + (NavGrid.Dy[d] * width) + NavGrid.Dx[d];
                    ref Node next = ref _nodes[n];
                    if (weights[n] == 0 || next.Closed == _generation || _allowed[regions[n]] != _generation)
                    {
                        continue;
                    }
                    // Avant : on entre dans n ; inverse : n entre dans c (pas symétrique, coût de la cellule d'arrivée).
                    long g = gc + ((long)weights[forward ? n : c] * (d < 4 ? NavGrid.Straight : NavGrid.Diagonal));
                    if (next.Seen == _generation && next.G <= g)
                    {
                        continue;
                    }
                    long h = forward ? NavGrid.Octile(goalX - cx - NavGrid.Dx[d], goalY - cy - NavGrid.Dy[d]) * _heuristic >> 8 : 0;
                    Open(n, g, c, h);
                }
            }
            return false;
        }

        /// <summary>Cellules du chemin trouvé, du départ au but, écrites dans <paramref name="path"/> (agrandi si besoin).</summary>
        internal int CopyPath(ref int[] path)
        {
            int length = 0;
            for (int c = _goal; c >= 0; c = _nodes[c].Parent)
            {
                length++;
            }
            if (path.Length < length)
            {
                Array.Resize(ref path, Math.Max(length, path.Length * 2));
            }
            int i = length;
            for (int c = _goal; c >= 0; c = _nodes[c].Parent)
            {
                path[--i] = c;
            }
            return length;
        }

        private void Open(int cell, long g, int parent, long h = 0)
        {
            ref Node node = ref _nodes[cell];
            node.Seen = _generation;
            node.G = g;
            node.Parent = parent;
            _heap.Push(((g + h) << CellBits) | (long)cell);
        }

        /// <summary>État d'une cellule pour la recherche courante (un seul accès mémoire par cellule).</summary>
        private struct Node
        {
            public long G;
            public int Parent;
            public int Seen;
            public int Closed;
        }

        /// <summary>Code 1 à 8 du pas de décalage <paramref name="delta"/> (indice de voisin + 1).</summary>
        private static byte Direction(int delta, int width)
        {
            for (int d = 0; d < 8; d++)
            {
                if ((NavGrid.Dy[d] * width) + NavGrid.Dx[d] == delta)
                {
                    return (byte)(d + 1);
                }
            }
            throw new InvalidOperationException("pas non voisin");
        }
    }
}
