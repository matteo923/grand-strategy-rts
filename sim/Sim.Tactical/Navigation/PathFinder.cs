using System;
using Core.Math;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Recherche d'un chemin d'un point à un autre (T-S3-03), découpée en tranches, en trois phases :
    /// 1) A* sur le <see cref="ClusterGraph"/> (départ et but ajoutés comme nœuds temporaires, reliés aux nœuds de leur
    /// cluster dans la même composante), heuristique octile ; 2) raffinement : chaque arête du chemin abstrait devient un
    /// chemin de cellules (A* de <see cref="GridSearch"/> borné au cluster, ou pas direct) ; 3) lissage : depuis chaque point
    /// d'ancrage, le chemin vise le plus lointain des points tournants encore visible en ligne droite, sur des cellules
    /// franchissables et pas plus chères que la plus chère des cellules du chemin remplacé (pas de raccourci par la boue).
    /// Résultat : des points de passage, le dernier étant le but exact. Unités de travail : cellule sortie d'un tas, nœud
    /// abstrait (<see cref="AbstractNodeWork"/>), quatre cellules parcourues par le lissage (<see cref="SmoothCellsPerWork"/>) ; <see cref="Advance"/> n'en dépasse jamais le budget et le résultat ne dépend pas
    /// du découpage. Une seule recherche à la fois ; tableaux réutilisés, agrandis au besoin (rare).
    /// </summary>
    public sealed class PathFinder
    {
        private enum Phase : byte { Abstract, Refine, Smooth }

        /// <summary>Unités de travail d'un nœud abstrait développé (mesuré : un peu moins qu'une cellule développée, ~0,24 µs contre ~0,4 µs).</summary>
        public const int AbstractNodeWork = 1;

        /// <summary>Cellules parcourues par le lissage pour une unité de travail (mesuré : ~0,09 µs la cellule lissée).</summary>
        public const int SmoothCellsPerWork = 4;

        private readonly NavGrid _grid;
        private readonly ClusterGraph _graph;
        private readonly GridSearch _search;
        private readonly int[] _ag, _aparent, _aseen, _aclosed;
        private readonly NavHeap _aheap;
        private readonly int _startNode, _goalNode;
        private int _agen;
        private Phase _phase;
        private FVec2 _startPos, _goalPos;
        private int _startCell, _goalCell, _startCluster, _goalCluster, _startComp, _goalComp;
        private int[] _abstract = new int[64];
        private int _abstractCount, _segment;
        private bool _segmentRunning;
        private int[] _cells = new int[256];
        private int _cellCount;
        private FVec2[] _waypoints = new FVec2[16];
        private int _anchor, _candidate, _lastGood, _maxCost, _maxUpTo;
        private FVec2 _anchorPos;
        private bool _losRunning;
        private int _losCells;
        private GridTraversal _los;

        public PathFinder(NavGrid grid, ClusterGraph graph)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            if (graph.Grid != grid)
            {
                throw new ArgumentException("graphe construit sur une autre grille", nameof(graph));
            }
            _search = new GridSearch(grid);
            int nodes = graph.NodeCount + 2;
            _startNode = graph.NodeCount;
            _goalNode = graph.NodeCount + 1;
            _ag = new int[nodes];
            _aparent = new int[nodes];
            _aseen = new int[nodes];
            _aclosed = new int[nodes];
            _aheap = new NavHeap(nodes);
        }

        public SearchStatus Status { get; private set; }

        /// <summary>Unités de travail consommées depuis <see cref="Begin"/>.</summary>
        public int WorkDone { get; private set; }

        public int WaypointCount { get; private set; }

        public FVec2 Waypoint(int index)
        {
            if ((uint)index >= (uint)WaypointCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{WaypointCount} points de passage");
            }
            return _waypoints[index];
        }

        /// <summary>Commence la recherche ; départ ou but hors de la carte, ou sur une cellule infranchissable : introuvable.</summary>
        public void Begin(FVec2 start, FVec2 goal)
        {
            WorkDone = 0;
            WaypointCount = 0;
            _startPos = start;
            _goalPos = goal;
            if (!CellOf(start, out _startCell) || !CellOf(goal, out _goalCell))
            {
                Status = SearchStatus.NotFound;
                return;
            }
            _startComp = _graph.ComponentOf(_startCell);
            _goalComp = _graph.ComponentOf(_goalCell);
            if (_startComp == 0 || _goalComp == 0)
            {
                Status = SearchStatus.NotFound;
                return;
            }
            _startCluster = _graph.ClusterOfCell(_startCell);
            _goalCluster = _graph.ClusterOfCell(_goalCell);
            if (++_agen == int.MaxValue)
            {
                Array.Clear(_aseen, 0, _aseen.Length);
                Array.Clear(_aclosed, 0, _aclosed.Length);
                _agen = 1;
            }
            _aheap.Clear();
            _ag[_startNode] = 0;
            _aparent[_startNode] = -1;
            _aseen[_startNode] = _agen;
            _aheap.Push(Heuristic(_startCell), _startNode);
            _phase = Phase.Abstract;
            Status = SearchStatus.Running;
        }

        /// <summary>Avance d'au plus <paramref name="budget"/> unités de travail ; rend le nombre consommé.</summary>
        public int Advance(int budget)
        {
            int used = 0;
            while (Status == SearchStatus.Running && used < budget)
            {
                int left = budget - used;
                Phase phase = _phase;
                int step = phase == Phase.Abstract ? AdvanceAbstract(left) : phase == Phase.Refine ? AdvanceRefine(left) : AdvanceSmooth(left);
                used += step;
                if (step == 0 && phase == _phase && Status == SearchStatus.Running)
                {
                    break; // budget trop court pour un nœud abstrait : reprise à la tranche suivante
                }
            }
            WorkDone += used;
            return used;
        }

        private int AdvanceAbstract(int budget)
        {
            int used = 0;
            while (used + AbstractNodeWork <= budget)
            {
                if (_aheap.Count == 0)
                {
                    Status = SearchStatus.NotFound;
                    return used;
                }
                int node = _aheap.Pop();
                used += AbstractNodeWork;
                if (_aclosed[node] == _agen)
                {
                    continue;
                }
                _aclosed[node] = _agen;
                if (node == _goalNode)
                {
                    BuildAbstractPath();
                    return used;
                }
                int cell = NodeCell(node);
                if (node == _startNode)
                {
                    for (int i = _graph.ClusterNodeStart(_startCluster); i < _graph.ClusterNodeEnd(_startCluster); i++)
                    {
                        int m = _graph.ClusterNode(i);
                        if (_graph.ComponentOf(_graph.NodeCell(m)) == _startComp)
                        {
                            Relax(node, m, _graph.EstimateCost(cell, _graph.NodeCell(m)));
                        }
                    }
                }
                else
                {
                    for (int e = _graph.EdgeStart(node); e < _graph.EdgeEnd(node); e++)
                    {
                        Relax(node, _graph.EdgeTarget(e), _graph.EdgeCost(e));
                    }
                }
                if (_graph.ClusterOfCell(cell) == _goalCluster && _graph.ComponentOf(cell) == _goalComp)
                {
                    Relax(node, _goalNode, _graph.EstimateCost(cell, _goalCell));
                }
            }
            return used;
        }

        private void Relax(int from, int to, int cost)
        {
            if (_aclosed[to] == _agen)
            {
                return;
            }
            int g = _ag[from] + cost;
            if (_aseen[to] == _agen && _ag[to] <= g)
            {
                return;
            }
            _aseen[to] = _agen;
            _ag[to] = g;
            _aparent[to] = from;
            _aheap.Push(g + Heuristic(NodeCell(to)), to);
        }

        private void BuildAbstractPath()
        {
            int count = 0;
            for (int n = _goalNode; n >= 0; n = _aparent[n])
            {
                count++;
            }
            Ensure(ref _abstract, count);
            _abstractCount = count;
            for (int n = _goalNode; n >= 0; n = _aparent[n])
            {
                _abstract[--count] = NodeCell(n);
            }
            _cells[0] = _startCell;
            _cellCount = 1;
            _segment = 0;
            _segmentRunning = false;
            _phase = Phase.Refine;
        }

        private int AdvanceRefine(int budget)
        {
            int used = 0, w = _grid.Width;
            while (used < budget)
            {
                if (_segment >= _abstractCount - 1)
                {
                    StartSmoothing();
                    return used;
                }
                int a = _abstract[_segment], b = _abstract[_segment + 1];
                int ax = a % w, ay = a / w, bx = b % w, by = b / w;
                if (!_segmentRunning)
                {
                    if (a == b)
                    {
                        _segment++;
                        continue;
                    }
                    if (Math.Abs(ax - bx) <= 1 && Math.Abs(ay - by) <= 1 && _grid.CanStep(ax, ay, bx - ax, by - ay))
                    {
                        Append(b);
                        _segment++;
                        continue;
                    }
                    _graph.ClusterBounds(a, out int minX, out int minY, out int maxX, out int maxY);
                    _search.Begin(ax, ay, bx, by, minX, minY, maxX, maxY);
                    _segmentRunning = true;
                }
                used += _search.Advance(budget - used);
                if (_search.Status == SearchStatus.Running)
                {
                    return used;
                }
                _segmentRunning = false;
                if (_search.Status != SearchStatus.Found)
                {
                    Status = SearchStatus.NotFound;
                    return used;
                }
                Ensure(ref _cells, _cellCount + _search.PathLength);
                _search.CopyPath(_cells.AsSpan(_cellCount - 1)); // le premier recouvre le dernier déjà posé (a)
                _cellCount += _search.PathLength - 1;
                _segment++;
            }
            return used;
        }

        private void StartSmoothing()
        {
            _phase = Phase.Smooth;
            _anchor = 0;
            _anchorPos = _startPos;
            _lastGood = -1;
            _maxCost = _grid.Costs[_cells[0]];
            _maxUpTo = 0;
            _candidate = NextCandidate(1);
            _losRunning = false;
            _losCells = 0;
            if (_cellCount == 1)
            {
                Emit(_goalPos);
                Status = SearchStatus.Found;
            }
        }

        private int AdvanceSmooth(int budget)
        {
            int used = 0;
            ReadOnlySpan<int> costs = _grid.Costs;
            while (used < budget && Status == SearchStatus.Running)
            {
                if (!_losRunning)
                {
                    if (_candidate >= _cellCount)
                    {
                        AcceptLastGood();
                        continue;
                    }
                    while (_maxUpTo < _candidate)
                    {
                        _maxCost = Math.Max(_maxCost, costs[_cells[++_maxUpTo]]);
                    }
                    _los = new GridTraversal(_anchorPos, Target(_candidate), Fix.One);
                    _losRunning = true;
                }
                if (!_los.MoveNext())
                {
                    _losRunning = false; // ligne dégagée jusqu'au candidat
                    _lastGood = _candidate;
                    _candidate = NextCandidate(_candidate + 1);
                    continue;
                }
                if (++_losCells == SmoothCellsPerWork)
                {
                    _losCells = 0;
                    used++;
                }
                int x = _los.X, y = _los.Y;
                if (!_grid.IsPassable(x, y) || costs[(y * _grid.Width) + x] > _maxCost)
                {
                    _losRunning = false;
                    if (_lastGood < 0)
                    {
                        _lastGood = _candidate; // le chemin de cellules lui-même mène au candidat
                    }
                    AcceptLastGood();
                }
            }
            return used;
        }

        private void AcceptLastGood()
        {
            int good = _lastGood < 0 ? _candidate : _lastGood;
            Emit(Target(good));
            if (good >= _cellCount - 1)
            {
                Status = SearchStatus.Found;
                return;
            }
            _anchor = good;
            _anchorPos = Target(good);
            _lastGood = -1;
            _maxCost = _grid.Costs[_cells[good]];
            _maxUpTo = good;
            _candidate = NextCandidate(good + 1);
        }

        /// <summary>Prochain point tournant à partir de <paramref name="from"/> (le dernier point du chemin en est toujours un).</summary>
        private int NextCandidate(int from)
        {
            for (int i = from; i < _cellCount - 1; i++)
            {
                if (_cells[i] - _cells[i - 1] != _cells[i + 1] - _cells[i])
                {
                    return i;
                }
            }
            return from <= _cellCount - 1 ? _cellCount - 1 : _cellCount;
        }

        private FVec2 Target(int index)
        {
            if (index >= _cellCount - 1)
            {
                return _goalPos;
            }
            int cell = _cells[index];
            Fix half = Fix.FromRatio(1, 2);
            return new FVec2((Fix)(cell % _grid.Width) + half, (Fix)(cell / _grid.Width) + half);
        }

        private void Emit(FVec2 point)
        {
            Ensure(ref _waypoints, WaypointCount + 1);
            _waypoints[WaypointCount++] = point;
        }

        private void Append(int cell)
        {
            Ensure(ref _cells, _cellCount + 1);
            _cells[_cellCount++] = cell;
        }

        private int NodeCell(int node) => node == _startNode ? _startCell : node == _goalNode ? _goalCell : _graph.NodeCell(node);

        private long Heuristic(int cell)
        {
            int w = _grid.Width;
            return (long)NavGrid.Octile(cell % w, cell / w, _goalCell % w, _goalCell / w) * _grid.MinCost;
        }

        private bool CellOf(FVec2 p, out int cell)
        {
            cell = -1;
            if (p.X < Fix.Zero || p.Y < Fix.Zero || p.X >= (Fix)_grid.Width || p.Y >= (Fix)_grid.Height)
            {
                return false;
            }
            cell = ((int)p.Y * _grid.Width) + (int)p.X;
            return true;
        }

        private static void Ensure<T>(ref T[] array, int size)
        {
            if (array.Length < size)
            {
                Array.Resize(ref array, Math.Max(size, array.Length * 2));
            }
        }
    }
}
