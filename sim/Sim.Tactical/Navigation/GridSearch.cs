using System;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// A* sur la grille de <see cref="NavGrid"/>, heuristique octile × <see cref="NavGrid.MinCost"/> (admissible), borné à
    /// un rectangle, découpé en tranches : <see cref="Advance"/> développe au plus <c>budget</c> cellules (une unité de
    /// travail par cellule sortie du tas) et reprend là où il s'était arrêté. Le résultat ne dépend pas du découpage.
    /// Égalités : plus petit f, puis plus petit h (le plus proche du but), puis plus petit indice de cellule. Huit voisins dans
    /// un ordre fixe, jamais de coin coupé. Tableaux réutilisés d'une recherche à l'autre (génération), aucune allocation.
    /// </summary>
    public sealed class GridSearch
    {
        private const int HeuristicBits = 24;
        private const long HeuristicMask = (1L << HeuristicBits) - 1;
        private static readonly int[] StepX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] StepY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        private readonly NavGrid _grid;
        private readonly int[] _g;
        private readonly int[] _parent;
        private readonly int[] _seen;
        private readonly int[] _closed;
        private readonly NavHeap _heap;
        private int _generation;
        private int _goal, _goalX, _goalY, _minX, _minY, _maxX, _maxY;

        public GridSearch(NavGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _g = new int[grid.CellCount];
            _parent = new int[grid.CellCount];
            _seen = new int[grid.CellCount];
            _closed = new int[grid.CellCount];
            _heap = new NavHeap(1024);
        }

        public SearchStatus Status { get; private set; }

        /// <summary>Coût du chemin trouvé (pas pondérés × coût des cellules d'arrivée).</summary>
        public int PathCost { get; private set; }

        /// <summary>Nombre de cellules du chemin trouvé, départ et but compris.</summary>
        public int PathLength { get; private set; }

        /// <summary>
        /// Commence une recherche de (sx, sy) vers (gx, gy) dans le rectangle [minX, maxX] × [minY, maxY] (bornes comprises,
        /// rognées à la carte). But hors du rectangle ou infranchissable : introuvable aussitôt. Départ jamais testé.
        /// </summary>
        public void Begin(int sx, int sy, int gx, int gy, int minX, int minY, int maxX, int maxY)
        {
            _minX = Math.Max(minX, 0);
            _minY = Math.Max(minY, 0);
            _maxX = Math.Min(maxX, _grid.Width - 1);
            _maxY = Math.Min(maxY, _grid.Height - 1);
            PathCost = 0;
            PathLength = 0;
            _heap.Clear();
            if (++_generation == int.MaxValue)
            {
                Array.Clear(_seen, 0, _seen.Length);
                Array.Clear(_closed, 0, _closed.Length);
                _generation = 1;
            }
            if (!Inside(sx, sy) || !Inside(gx, gy) || !_grid.IsPassable(gx, gy))
            {
                Status = SearchStatus.NotFound;
                return;
            }
            int start = (sy * _grid.Width) + sx;
            _goal = (gy * _grid.Width) + gx;
            _goalX = gx;
            _goalY = gy;
            _g[start] = 0;
            _parent[start] = -1;
            _seen[start] = _generation;
            _heap.Push(Key(0, sx, sy), start);
            Status = SearchStatus.Running;
        }

        /// <summary>Développe au plus <paramref name="budget"/> cellules ; rend le nombre développé.</summary>
        public int Advance(int budget)
        {
            int used = 0;
            int width = _grid.Width;
            ReadOnlySpan<int> costs = _grid.Costs;
            while (Status == SearchStatus.Running && used < budget)
            {
                if (_heap.Count == 0)
                {
                    Status = SearchStatus.NotFound;
                    break;
                }
                int cell = _heap.Pop();
                used++;
                if (_closed[cell] == _generation)
                {
                    continue;
                }
                _closed[cell] = _generation;
                if (cell == _goal)
                {
                    Finish();
                    break;
                }
                int x = cell % width, y = cell / width, g = _g[cell];
                for (int k = 0; k < 8; k++)
                {
                    int dx = StepX[k], dy = StepY[k], nx = x + dx, ny = y + dy;
                    if (nx < _minX || ny < _minY || nx > _maxX || ny > _maxY)
                    {
                        continue;
                    }
                    int next = cell + (dy * width) + dx;
                    int enter = costs[next];
                    // Diagonale : les deux cellules orthogonales doivent être franchissables (pas de coin coupé).
                    if (enter == 0 || _closed[next] == _generation || (k >= 4 && (costs[cell + dx] == 0 || costs[cell + (dy * width)] == 0)))
                    {
                        continue;
                    }
                    int ng = g + (enter * (k < 4 ? NavGrid.StraightStep : NavGrid.DiagonalStep));
                    if (_seen[next] == _generation && _g[next] <= ng)
                    {
                        continue;
                    }
                    _seen[next] = _generation;
                    _g[next] = ng;
                    _parent[next] = cell;
                    _heap.Push(Key(ng, nx, ny), next);
                }
            }
            return used;
        }

        /// <summary>Copie les cellules du chemin trouvé (indices y × largeur + x), du départ au but ; rend leur nombre.</summary>
        public int CopyPath(Span<int> destination)
        {
            if (Status != SearchStatus.Found)
            {
                return 0;
            }
            if (destination.Length < PathLength)
            {
                throw new ArgumentException($"chemin de {PathLength} cellules, place pour {destination.Length}", nameof(destination));
            }
            int k = PathLength;
            for (int cell = _goal; cell >= 0; cell = _parent[cell])
            {
                destination[--k] = cell;
            }
            return PathLength;
        }

        private void Finish()
        {
            Status = SearchStatus.Found;
            PathCost = _g[_goal];
            int length = 0;
            for (int cell = _goal; cell >= 0; cell = _parent[cell])
            {
                length++;
            }
            PathLength = length;
        }

        private long Key(int g, int x, int y)
        {
            long h = (long)NavGrid.Octile(x, y, _goalX, _goalY) * _grid.MinCost;
            return ((g + h) << HeuristicBits) | Math.Min(h, HeuristicMask);
        }

        private bool Inside(int x, int y) => x >= _minX && y >= _minY && x <= _maxX && y <= _maxY;
    }
}
