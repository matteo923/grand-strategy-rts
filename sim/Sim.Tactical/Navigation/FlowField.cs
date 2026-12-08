using System;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Champ de flux d'un ordre de groupe (T-S3-03, plus de <see cref="NavigationRules.FlowFieldGroupThreshold"/>
    /// destinations) : distance pondérée de chaque cellule du rectangle aux destinations (Dijkstra à sources multiples,
    /// découpé en tranches, une unité de travail par cellule sortie du tas). Un soldat suit la pente : la cellule voisine
    /// (sans coin coupé) de plus petite distance, à égalité la première dans l'ordre fixe des huit voisins. Une cellule non
    /// atteinte (hors du rectangle, ou séparée des destinations) garde <see cref="Unreached"/>.
    /// </summary>
    public sealed class FlowField
    {
        public const int Unreached = int.MaxValue;

        private static readonly int[] StepX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] StepY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        private readonly NavGrid _grid;
        private readonly int[] _distance;
        private readonly bool[] _closed;
        private readonly NavHeap _heap;

        /// <param name="seeds">Cellules de destination (indices de la carte), dans le rectangle et franchissables ; les autres sont ignorées.</param>
        public FlowField(NavGrid grid, int minX, int minY, int maxX, int maxY, ReadOnlySpan<int> seeds)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            MinX = Math.Max(minX, 0);
            MinY = Math.Max(minY, 0);
            MaxX = Math.Min(maxX, grid.Width - 1);
            MaxY = Math.Min(maxY, grid.Height - 1);
            if (MaxX < MinX || MaxY < MinY)
            {
                throw new ArgumentException("rectangle vide");
            }
            int area = (MaxX - MinX + 1) * (MaxY - MinY + 1);
            _distance = new int[area];
            _distance.AsSpan().Fill(Unreached);
            _closed = new bool[area];
            _heap = new NavHeap(Math.Min(area, 4096));
            for (int i = 0; i < seeds.Length; i++)
            {
                int x = seeds[i] % grid.Width, y = seeds[i] / grid.Width;
                if (Inside(x, y) && grid.IsPassable(x, y) && _distance[Local(x, y)] != 0)
                {
                    _distance[Local(x, y)] = 0;
                    _heap.Push(0, Local(x, y));
                }
            }
            Status = _heap.Count > 0 ? SearchStatus.Running : SearchStatus.NotFound;
        }

        public int MinX { get; }

        public int MinY { get; }

        public int MaxX { get; }

        public int MaxY { get; }

        public SearchStatus Status { get; private set; }

        /// <summary>Unités de travail consommées depuis la création.</summary>
        public int WorkDone { get; private set; }

        /// <summary>Distance pondérée de la cellule aux destinations ; <see cref="Unreached"/> si non atteinte.</summary>
        public int DistanceAt(int x, int y) => Inside(x, y) ? _distance[Local(x, y)] : Unreached;

        /// <summary>Développe au plus <paramref name="budget"/> cellules ; rend le nombre développé.</summary>
        public int Advance(int budget)
        {
            int used = 0, width = MaxX - MinX + 1;
            ReadOnlySpan<int> costs = _grid.Costs;
            while (Status == SearchStatus.Running && used < budget)
            {
                if (_heap.Count == 0)
                {
                    Status = SearchStatus.Found;
                    break;
                }
                int local = _heap.Pop();
                used++;
                if (_closed[local])
                {
                    continue;
                }
                _closed[local] = true;
                int x = MinX + (local % width), y = MinY + (local / width), d = _distance[local];
                int enter = costs[(y * _grid.Width) + x];
                for (int k = 0; k < 8; k++)
                {
                    // Le soldat ira du voisin vers (x, y) : pas autorisé dans ce sens, coût de la cellule d'arrivée.
                    int nx = x + StepX[k], ny = y + StepY[k];
                    if (!Inside(nx, ny) || !_grid.CanStep(nx, ny, -StepX[k], -StepY[k]) || !_grid.IsPassable(nx, ny))
                    {
                        continue;
                    }
                    int n = Local(nx, ny);
                    int nd = d + (enter * (k < 4 ? NavGrid.StraightStep : NavGrid.DiagonalStep));
                    if (_closed[n] || _distance[n] <= nd)
                    {
                        continue;
                    }
                    _distance[n] = nd;
                    _heap.Push(nd, n);
                }
            }
            WorkDone += used;
            return used;
        }

        /// <summary>Cellule voisine qui descend le champ depuis (x, y) ; faux si aucune (destination atteinte, ou non atteinte).</summary>
        public bool Downhill(int x, int y, out int nextX, out int nextY)
        {
            nextX = x;
            nextY = y;
            int best = DistanceAt(x, y);
            if (best == Unreached || best == 0)
            {
                return false;
            }
            for (int k = 0; k < 8; k++)
            {
                int nx = x + StepX[k], ny = y + StepY[k];
                if (!Inside(nx, ny) || !_grid.CanStep(x, y, StepX[k], StepY[k]))
                {
                    continue;
                }
                int d = _distance[Local(nx, ny)];
                if (d < best)
                {
                    best = d;
                    nextX = nx;
                    nextY = ny;
                }
            }
            return nextX != x || nextY != y;
        }

        private bool Inside(int x, int y) => x >= MinX && y >= MinY && x <= MaxX && y <= MaxY;

        private int Local(int x, int y) => ((y - MinY) * (MaxX - MinX + 1)) + (x - MinX);
    }
}
