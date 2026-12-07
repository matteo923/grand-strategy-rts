using System;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Navigation des soldats (T-S3-03) : file de demandes de chemin tranchée dans le temps, puis suivi des chemins par
    /// <see cref="SoldierMovement"/>.
    /// <para>
    /// Demande individuelle : recherche sur le graphe des régions de clusters (<see cref="NavGrid"/>), couloir = régions du
    /// chemin abstrait et leurs voisines, A* octile dans le couloir, puis lissage : depuis chaque point retenu, on saute au
    /// plus loin des 8 virages suivants du chemin brut visible en ligne droite, par des cellules franchissables qui ne sont pas plus
    /// chères que la plus chère du tronçon brut remplacé (le lissage ne coupe pas par la boue que l'A* contournait).
    /// Groupe de plus de <see cref="NavigationRules.FlowFieldAboveMembers"/> soldats : un champ de flux commun (Dijkstra
    /// inverse depuis le but, sur l'union des couloirs des membres) ; sinon un chemin par membre.
    /// </para>
    /// <para>
    /// File FIFO, une recherche active à la fois. Budget par tick : <see cref="NavigationRules.ExpansionsPerTick"/> cellules
    /// développées, plus une recherche abstraite au plus (d'un seul tenant, bornée par le nombre de régions) : le coût d'un
    /// tick ne dépend pas du nombre de demandes. Le budget est compté, pas chronométré : déterministe.
    /// </para>
    /// <para>
    /// Ordre d'un tick (<see cref="Step"/>, avant <see cref="SoldierMovement.Step"/>) : 1) file de demandes ; 2) suivi de
    /// chaque soldat par indice croissant : point de passage suivant donné à <see cref="SoldierMovement.SetDestination"/>,
    /// état « débloquer » après <see cref="NavigationRules.StuckTicks"/> ticks sans bouger (nouvelle demande, ou arrivée si
    /// le but est à moins de <see cref="NavigationRules.CrowdArrival"/>). Aucune allocation une fois les tampons à taille.
    /// </para>
    /// </summary>
    public sealed class Navigator
    {
        private const int None = int.MinValue;
        private const int NoField = -1;

        /// <summary>Virages du chemin brut essayés au plus depuis chaque point retenu : borne le lissage à O(8 n).</summary>
        private const int SmoothingLookahead = 8;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly NavGrid _grid;
        private readonly NavigationRules _rules;
        private readonly GridSearch _search;
        private readonly RegionSearch _regions;
        private readonly PathStatus[] _status;
        private readonly FVec2[] _goal;
        private readonly Gait[] _gait;
        private readonly FVec2[][] _waypoints;
        private readonly int[] _count;
        private readonly int[] _current;
        private readonly int[] _field;
        private readonly int[] _stuck;
        private readonly FVec2[] _last;
        private readonly bool[] _queued;
        private readonly int[] _queue;
        private int _head;
        private int _size;
        private int _active = None;
        private int _smoothing = None;
        private int _smoothN;
        private int _smoothA;
        private int _gridVersion;
        private int[] _path = new int[4096];
        private byte[][] _fieldDirs = Array.Empty<byte[]>();
        private int[][] _fieldMembers = Array.Empty<int[]>();
        private int[] _fieldMemberCount = Array.Empty<int>();
        private int[] _fieldRefs = Array.Empty<int>();
        private FVec2[] _fieldGoal = Array.Empty<FVec2>();

        public Navigator(Soldiers soldiers, SoldierMovement movement, NavGrid grid, NavigationRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _search = new GridSearch(grid);
            _regions = new RegionSearch(grid);
            _gridVersion = grid.Version;
            int n = soldiers.Capacity;
            _status = new PathStatus[n];
            _goal = new FVec2[n];
            _gait = new Gait[n];
            _waypoints = new FVec2[n][];
            for (int i = 0; i < n; i++)
            {
                _waypoints[i] = new FVec2[32];
            }
            _count = new int[n];
            _current = new int[n];
            _field = new int[n];
            _field.AsSpan().Fill(NoField);
            _stuck = new int[n];
            _last = new FVec2[n];
            _queued = new bool[n];
            _queue = new int[2 * n];
        }

        /// <summary>Travail du dernier <see cref="Step"/> : cellules développées (A*, champs de flux), régions (recherche abstraite), cellules parcourues par le lissage.</summary>
        public int LastTickExpansions { get; private set; }

        public PathStatus StatusOf(int soldier) => _status[Check(soldier)];

        /// <summary>Vrai si le soldat suit le champ de flux de son groupe.</summary>
        public bool UsesFlowField(int soldier) => _field[Check(soldier)] != NoField;

        /// <summary>Points de passage du chemin lissé (le dernier = but exact) ; zéro pour un champ de flux.</summary>
        public int WaypointCount(int soldier) => _count[Check(soldier)];

        public FVec2 Waypoint(int soldier, int k) =>
            (uint)k < (uint)_count[Check(soldier)] ? _waypoints[soldier][k] : throw new ArgumentOutOfRangeException(nameof(k));

        /// <summary>Rang du prochain point de passage suivi, ou -1 (pas de chemin, champ de flux ou arrivé) ; tracé de l'interface (T-S3-06).</summary>
        public int CurrentWaypoint(int soldier) => _field[Check(soldier)] != NoField ? -1 : _current[soldier];

        /// <summary>Demande un chemin vers <paramref name="goal"/> ; le soldat s'arrête jusqu'à la réponse.</summary>
        public void RequestPath(int soldier, FVec2 goal, Gait gait)
        {
            Reset(soldier, goal, gait);
            if (!_queued[soldier])
            {
                _queued[soldier] = true;
                Enqueue(soldier);
            }
        }

        /// <summary>Vrai si le soldat a fini de suivre son chemin (arrivé au but, ou tenu pour arrivé dans une foule).</summary>
        public bool HasArrived(int soldier) => _status[Check(soldier)] == PathStatus.Found && _current[soldier] < 0;

        /// <summary>
        /// Abandonne la demande ou le chemin du soldat (ordres <c>Hold</c>, <c>Face</c>, garnison, T-S3-05) et l'arrête :
        /// statut <see cref="PathStatus.None"/>, entrée en file caduque, recherche en cours abandonnée.
        /// </summary>
        public void Cancel(int soldier)
        {
            Check(soldier);
            Detach(soldier);
            if (_smoothing == soldier)
            {
                _smoothing = None;
            }
            if (_active == soldier)
            {
                _active = None;
            }
            _queued[soldier] = false;
            _status[soldier] = PathStatus.None;
            _count[soldier] = 0;
            _current[soldier] = -1;
            _stuck[soldier] = 0;
            _movement.Stop(soldier);
        }

        /// <summary>Même but pour tout le groupe : champ de flux commun au-delà du seuil, sinon un chemin chacun.</summary>
        public void RequestGroup(ReadOnlySpan<int> soldiers, FVec2 goal, Gait gait)
        {
            if (soldiers.Length <= _rules.FlowFieldAboveMembers)
            {
                foreach (int s in soldiers)
                {
                    RequestPath(s, goal, gait);
                }
                return;
            }
            int f = FreeFieldSlot(soldiers.Length);
            foreach (int s in soldiers)
            {
                Reset(s, goal, gait);
                _queued[s] = false; // une entrée individuelle déjà en file devient caduque
                _field[s] = f;
                _fieldRefs[f]++;
            }
            soldiers.CopyTo(_fieldMembers[f]);
            _fieldMemberCount[f] = soldiers.Length;
            _fieldGoal[f] = goal;
            Enqueue(-(f + 1));
        }

        /// <summary>Un tick : file de demandes dans le budget, puis suivi (ordre documenté sur la classe).</summary>
        public void Step()
        {
            if (_grid.Version != _gridVersion)
            {
                _gridVersion = _grid.Version;
                if (_active != None)
                {
                    _head = (_head + _queue.Length - 1) % _queue.Length; // reprise en tête de file
                    _queue[_head] = _active;
                    _size++;
                    _active = None;
                }
            }
            int budget = _rules.ExpansionsPerTick;
            while (budget > 0)
            {
                if (_smoothing != None)
                {
                    if (SmoothStep(ref budget))
                    {
                        _status[_smoothing] = PathStatus.Found;
                        _last[_smoothing] = _soldiers.PositionOf(_smoothing);
                        _smoothing = None;
                    }
                    continue;
                }
                if (_active == None)
                {
                    if (_size == 0)
                    {
                        break;
                    }
                    int entry = _queue[_head];
                    _head = (_head + 1) % _queue.Length;
                    _size--;
                    Start(entry, ref budget);
                    continue;
                }
                if (_search.Run(ref budget, out bool found))
                {
                    Finish(found);
                }
            }
            LastTickExpansions = _rules.ExpansionsPerTick - budget;
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                if (_status[s] == PathStatus.Found && _soldiers.StateOf(s) != SoldierState.Dead && _current[s] >= 0)
                {
                    Follow(s);
                }
            }
        }

        /// <summary>Écrit l'état des demandes, des chemins et de la file dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            int count = _soldiers.Count;
            hasher.Write(count);
            for (int s = 0; s < count; s++)
            {
                hasher.Write((byte)_status[s]);
                hasher.Write(_goal[s].X);
                hasher.Write(_goal[s].Y);
                hasher.Write(_field[s]);
                hasher.Write(_current[s]);
                hasher.Write(_stuck[s]);
                hasher.Write(_count[s]);
                for (int k = 0; k < _count[s]; k++)
                {
                    hasher.Write(_waypoints[s][k].X);
                    hasher.Write(_waypoints[s][k].Y);
                }
            }
            hasher.Write(_size);
            for (int i = 0; i < _size; i++)
            {
                hasher.Write(_queue[(_head + i) % _queue.Length]);
            }
            hasher.Write(_active);
            hasher.Write(_smoothing);
            hasher.Write(_smoothA);
            hasher.Write(LastTickExpansions);
        }

        private void Reset(int s, FVec2 goal, Gait gait)
        {
            Check(s);
            if (goal.X < Fix.Zero || goal.Y < Fix.Zero || goal.X >= (Fix)_grid.Width || goal.Y >= (Fix)_grid.Height)
            {
                throw new ArgumentOutOfRangeException(nameof(goal), goal, "but hors de la carte");
            }
            Detach(s);
            if (_smoothing == s)
            {
                _smoothing = None;
            }
            if (_active == s)
            {
                _active = None; // recherche en cours abandonnée, reprise en fin de file
            }
            _status[s] = PathStatus.Pending;
            _goal[s] = goal;
            _gait[s] = gait;
            _count[s] = 0;
            _current[s] = 0;
            _stuck[s] = 0;
            _movement.Stop(s);
        }

        private void Detach(int s)
        {
            if (_field[s] != NoField)
            {
                _fieldRefs[_field[s]]--;
                _field[s] = NoField;
            }
        }

        private int FreeFieldSlot(int members)
        {
            int f = Array.IndexOf(_fieldRefs, 0);
            if (f < 0)
            {
                f = _fieldRefs.Length;
                Array.Resize(ref _fieldDirs, f + 1);
                Array.Resize(ref _fieldMembers, f + 1);
                Array.Resize(ref _fieldMemberCount, f + 1);
                Array.Resize(ref _fieldRefs, f + 1);
                Array.Resize(ref _fieldGoal, f + 1);
                _fieldDirs[f] = new byte[_grid.CellCount];
                _fieldMembers[f] = Array.Empty<int>();
            }
            if (_fieldMembers[f].Length < members)
            {
                _fieldMembers[f] = new int[members];
            }
            if (_active == -(f + 1))
            {
                _active = None;
            }
            return f;
        }

        private void Enqueue(int entry)
        {
            if (_size == _queue.Length)
            {
                throw new InvalidOperationException("file de navigation pleine");
            }
            _queue[(_head + _size) % _queue.Length] = entry;
            _size++;
        }

        private void Start(int entry, ref int budget)
        {
            if (entry >= 0)
            {
                if (!_queued[entry])
                {
                    return; // remplacée par une demande de groupe
                }
                _queued[entry] = false;
                int start = CellOf(_soldiers.PositionOf(entry)), goal = CellOf(_goal[entry]);
                if (_grid.WeightAt(start) == 0 || _grid.WeightAt(goal) == 0
                    || !_regions.Run(_grid.RegionOf(start), _grid.RegionOf(goal), ref budget))
                {
                    _status[entry] = PathStatus.NotFound;
                    return;
                }
                _search.ClearCorridor();
                AllowPath(_grid.RegionOf(goal));
                _search.BeginForward(start, goal, _rules.HeuristicWeight256);
                _active = entry;
                return;
            }
            int f = -entry - 1;
            int goalCell = CellOf(_fieldGoal[f]);
            bool open = _grid.WeightAt(goalCell) != 0;
            if (open)
            {
                _regions.Run(_grid.RegionOf(goalCell), -1, ref budget);
                _search.ClearCorridor();
            }
            bool any = false;
            for (int i = 0; i < _fieldMemberCount[f]; i++)
            {
                int m = _fieldMembers[f][i];
                if (_field[m] != f)
                {
                    continue;
                }
                int cell = CellOf(_soldiers.PositionOf(m));
                if (!open || _grid.WeightAt(cell) == 0 || !_regions.Reached(_grid.RegionOf(cell)))
                {
                    _status[m] = PathStatus.NotFound;
                    Detach(m);
                    continue;
                }
                AllowPath(_grid.RegionOf(cell));
                any = true;
            }
            if (any)
            {
                Array.Clear(_fieldDirs[f], 0, _fieldDirs[f].Length);
                _search.BeginReverse(goalCell, _fieldDirs[f]);
                _active = entry;
            }
        }

        /// <summary>Marque le chemin abstrait qui mène à <paramref name="region"/> et les voisines de chacune de ses régions.</summary>
        private void AllowPath(int region)
        {
            for (int r = region; r >= 0; r = _regions.Parent(r))
            {
                _search.AllowRegion(r);
                for (int e = _grid.EdgeStart(r); e < _grid.EdgeEnd(r); e++)
                {
                    _search.AllowRegion(_grid.EdgeTarget(e));
                }
            }
        }

        private void Finish(bool found)
        {
            int entry = _active;
            _active = None;
            if (entry >= 0)
            {
                if (!found)
                {
                    _status[entry] = PathStatus.NotFound;
                    return;
                }
                _smoothN = _search.CopyPath(ref _path);
                _smoothA = 0;
                _count[entry] = 0;
                _smoothing = entry;
                return;
            }
            int f = -entry - 1;
            for (int i = 0; i < _fieldMemberCount[f]; i++)
            {
                int m = _fieldMembers[f][i];
                if (_field[m] == f && _status[m] == PathStatus.Pending)
                {
                    bool reached = _fieldDirs[f][CellOf(_soldiers.PositionOf(m))] != 0;
                    _status[m] = reached ? PathStatus.Found : PathStatus.NotFound;
                    _last[m] = _soldiers.PositionOf(m);
                    if (!reached)
                    {
                        Detach(m);
                    }
                }
            }
        }

        /// <summary>
        /// Lissage (classe) du chemin brut <c>_path[0.._smoothN)</c>, reprenable : un point retenu par passe, cellules
        /// parcourues décomptées du budget. Rend vrai quand le chemin du soldat <c>_smoothing</c> est complet.
        /// </summary>
        private bool SmoothStep(ref int budget)
        {
            int s = _smoothing, n = _smoothN;
            while (_smoothA < n - 1 && budget > 0)
            {
                int a = _smoothA;
                int best = a + 1;
                int maxWeight = _grid.WeightAt(_path[a]);
                int tries = 0;
                for (int j = a + 1; j < n && tries < SmoothingLookahead; j++)
                {
                    maxWeight = Math.Max(maxWeight, _grid.WeightAt(_path[j]));
                    bool turn = j == n - 1 || _path[j + 1] - _path[j] != _path[j] - _path[j - 1];
                    if (!turn)
                    {
                        continue;
                    }
                    tries++;
                    if (!Visible(Point(s, a, n), Point(s, j, n), maxWeight, ref budget))
                    {
                        break;
                    }
                    best = j;
                }
                if (_count[s] == _waypoints[s].Length)
                {
                    Array.Resize(ref _waypoints[s], _count[s] * 2);
                }
                _waypoints[s][_count[s]++] = Point(s, best, n);
                _smoothA = best;
            }
            if (_smoothA < n - 1)
            {
                return false;
            }
            if (_count[s] == 0)
            {
                _waypoints[s][_count[s]++] = _goal[s]; // départ et but dans la même cellule
            }
            return true;
        }

        private FVec2 Point(int s, int k, int n) =>
            k == 0 ? _soldiers.PositionOf(s) : k == n - 1 ? _goal[s] : Centre(_path[k]);

        private bool Visible(FVec2 from, FVec2 to, int maxWeight, ref int budget)
        {
            var walk = new GridTraversal(from, to, Fix.One);
            while (walk.MoveNext())
            {
                budget--;
                int w = _grid.WeightAt((walk.Y * _grid.Width) + walk.X);
                if (w == 0 || w > maxWeight)
                {
                    return false;
                }
            }
            return true;
        }

        private void Follow(int s)
        {
            FVec2 position = _soldiers.PositionOf(s);
            FVec2 finalGoal = _field[s] != NoField ? _fieldGoal[_field[s]] : _goal[s];
            FVec2 target;
            if (_field[s] != NoField)
            {
                int cell = CellOf(position);
                byte dir = _fieldDirs[_field[s]][cell];
                if (dir == 0)
                {
                    RequestPath(s, finalGoal, _gait[s]); // sorti du champ (poussé hors du couloir) : chemin individuel
                    return;
                }
                target = dir == GridSearch.AtGoal || cell == CellOf(finalGoal)
                    ? finalGoal
                    : Centre(cell + (NavGrid.Dy[dir - 1] * _grid.Width) + NavGrid.Dx[dir - 1]);
            }
            else
            {
                target = _waypoints[s][_current[s]];
                Fix reach = _rules.WaypointReach;
                if (_current[s] < _count[s] - 1 && (position - target).LengthSquared <= reach * reach)
                {
                    target = _waypoints[s][++_current[s]];
                }
            }
            if (target == finalGoal && position == finalGoal && !_movement.HasDestination(s))
            {
                _current[s] = -1; // arrivé : plus de suivi
                return;
            }
            if (!_movement.HasDestination(s) || _movement.DestinationOf(s) != target)
            {
                _movement.SetDestination(s, target, _gait[s]);
            }
            if (position != _last[s] || _movement.SpeedFactorOf(s) == Fix.Zero) // à l'arrêt voulu (formation) : pas bloqué
            {
                _last[s] = position;
                _stuck[s] = 0;
                return;
            }
            if (++_stuck[s] < _rules.StuckTicks)
            {
                return;
            }
            // Débloquer : arrivé si le but est tout proche (foule), sinon nouveau chemin depuis la position courante.
            Fix crowd = _rules.CrowdArrival;
            if ((finalGoal - position).LengthSquared <= crowd * crowd)
            {
                _movement.Stop(s);
                _current[s] = -1;
                return;
            }
            Gait gait = _gait[s];
            RequestPath(s, finalGoal, gait);
        }

        private int CellOf(FVec2 p) => ((int)p.Y * _grid.Width) + (int)p.X;

        private FVec2 Centre(int cell) =>
            new FVec2((Fix)(cell % _grid.Width) + Fix.FromRatio(1, 2), (Fix)(cell / _grid.Width) + Fix.FromRatio(1, 2));

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }
    }
}
