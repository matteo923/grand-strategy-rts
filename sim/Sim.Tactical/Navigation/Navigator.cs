using System;
using System.Collections.Generic;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Navigation des soldats (T-S3-03) : file de requêtes tranchée dans le temps et suivi des chemins. Un ordre
    /// (<see cref="RequestMove"/>) arrête le soldat et met une requête en file ; un ordre de groupe de plus de
    /// <see cref="NavigationRules.FlowFieldGroupThreshold"/> destinations (<see cref="RequestGroupMove"/>) met en file un
    /// seul <see cref="FlowField"/>. <see cref="Step"/>, à chaque tick avant <see cref="SoldierMovement.Step"/> :
    /// 1) sert la file dans l'ordre d'arrivée avec au plus <see cref="NavigationRules.WorkUnitsPerTick"/> unités de travail
    /// (une recherche commencée reprend au tick suivant ; un ordre remplacé est sauté) ; 2) pour chaque soldat, par indice
    /// croissant : arrivé au point de passage courant, il reçoit le suivant (chemin) ou la cellule qui descend le champ
    /// (flux) ; au pied du champ, il demande un court chemin vers sa propre destination ; débloquer (T-S3-08) : un soldat
    /// dont le pas droit est refusé par le terrain depuis <see cref="NavigationRules.StuckTicks"/> ticks redemande un chemin.
    /// Snapshot : chemins, file et progression ; une recherche ou un champ en cours est rejoué au chargement jusqu'au même
    /// nombre d'unités (le découpage ne change pas le résultat), donc la suite est identique.
    /// </summary>
    public sealed class Navigator
    {
        private const byte None = 0, Waiting = 1, Path = 2, Flow = 3;
        private const byte PathRequest = 0, FieldRequest = 1;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly NavGrid _grid;
        private readonly NavigationRules _rules;
        private readonly PathFinder _finder;
        private readonly byte[] _mode;
        private readonly int[] _serial;
        private readonly FVec2[] _goal;
        private readonly Gait[] _gait;
        private readonly int[] _field;
        private readonly FVec2[][] _paths;
        private readonly int[] _pathCount;
        private readonly int[] _pathIndex;
        private readonly bool[] _strict;
        private readonly List<Field> _fields = new List<Field>();
        private Request[] _queue = new Request[64];
        private int _head, _tail, _nextFieldId;
        private bool _activeStarted;
        private int _activeWork;

        public Navigator(Soldiers soldiers, SoldierMovement movement, NavGrid grid, ClusterGraph graph, NavigationRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _finder = new PathFinder(grid, graph ?? throw new ArgumentNullException(nameof(graph)));
            int capacity = soldiers.Capacity;
            _mode = new byte[capacity];
            _serial = new int[capacity];
            _goal = new FVec2[capacity];
            _gait = new Gait[capacity];
            _field = new int[capacity];
            _field.AsSpan().Fill(-1);
            _paths = new FVec2[capacity][];
            _pathCount = new int[capacity];
            _pathIndex = new int[capacity];
            _strict = new bool[capacity];
        }

        /// <summary>Requêtes en file (chemins et champs), ordres remplacés compris.</summary>
        public int PendingCount => _tail - _head;

        /// <summary>Champs de flux encore utilisés par au moins un soldat.</summary>
        public int FlowFieldCount => _fields.Count;

        /// <summary>Unités de travail consommées par la file au dernier <see cref="Step"/>.</summary>
        public int LastTickWork { get; private set; }

        /// <summary>Seuil de l'état « débloquer » (T-S3-08), en ticks de pas droit refusé : <see cref="NavigationRules.StuckTicks"/>.</summary>
        public int StuckTicks => _rules.StuckTicks;

        /// <summary>
        /// Vrai si le soldat suit un chemin demandé par un déblocage (T-S3-08) : chaque point de passage doit être atteint
        /// exactement (sans la validation à moins d'une cellule), car la ligne droite vers le suivant n'est sûre que depuis lui.
        /// </summary>
        public bool IsStrict(int soldier) => _strict[Check(soldier)];

        public bool HasGoal(int soldier) => _mode[Check(soldier)] != None;

        public FVec2 GoalOf(int soldier) => _goal[Check(soldier)];

        /// <summary>Points de passage restants du chemin (le dernier est la destination) ; 0 sans chemin.</summary>
        public int WaypointCount(int soldier) => _mode[Check(soldier)] == Path ? _pathCount[soldier] - _pathIndex[soldier] : 0;

        public FVec2 Waypoint(int soldier, int index)
        {
            if ((uint)index >= (uint)WaypointCount(soldier))
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "point de passage absent");
            }
            return _paths[soldier][_pathIndex[soldier] + index];
        }

        /// <summary>Ordre « aller à » d'un soldat : remplace l'ordre précédent ; la recherche passe par la file.</summary>
        public void RequestMove(int soldier, FVec2 goal, Gait gait)
        {
            Prepare(soldier, goal, gait);
            Enqueue(new Request { Kind = PathRequest, Soldier = soldier, Serial = _serial[soldier], Start = _soldiers.PositionOf(soldier), Goal = goal });
        }

        /// <summary>Retire l'ordre du soldat (T-S3-04 : un membre de formation suit son emplacement) ; sa requête en file est sautée.</summary>
        public void Cancel(int soldier)
        {
            Check(soldier);
            Release(soldier);
            _serial[soldier]++;
            _mode[soldier] = None;
            _pathCount[soldier] = 0;
            _pathIndex[soldier] = 0;
            _movement.Stop(soldier);
        }

        /// <summary>
        /// Ordre de groupe : chaque soldat vers sa destination. Au-delà du seuil des règles, un seul champ de flux (rectangle
        /// englobant soldats et destinations, plus la marge) ; sinon un chemin par soldat.
        /// </summary>
        public void RequestGroupMove(ReadOnlySpan<int> soldiers, ReadOnlySpan<FVec2> goals, Gait gait)
        {
            if (soldiers.Length != goals.Length)
            {
                throw new ArgumentException($"{soldiers.Length} soldats pour {goals.Length} destinations");
            }
            if (soldiers.Length <= _rules.FlowFieldGroupThreshold)
            {
                for (int i = 0; i < soldiers.Length; i++)
                {
                    RequestMove(soldiers[i], goals[i], gait);
                }
                return;
            }
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            var seeds = new int[goals.Length];
            for (int i = 0; i < soldiers.Length; i++)
            {
                Prepare(soldiers[i], goals[i], gait);
                FVec2 p = _soldiers.PositionOf(soldiers[i]);
                int sx = (int)p.X, sy = (int)p.Y, gx = (int)goals[i].X, gy = (int)goals[i].Y;
                minX = Math.Min(minX, Math.Min(sx, gx));
                minY = Math.Min(minY, Math.Min(sy, gy));
                maxX = Math.Max(maxX, Math.Max(sx, gx));
                maxY = Math.Max(maxY, Math.Max(sy, gy));
                seeds[i] = (gy * _grid.Width) + gx;
            }
            int margin = _rules.FlowFieldMargin;
            var field = new Field(_nextFieldId++, minX - margin, minY - margin, maxX + margin, maxY + margin, seeds, _grid);
            _fields.Add(field);
            for (int i = 0; i < soldiers.Length; i++)
            {
                _field[soldiers[i]] = field.Id;
            }
            Enqueue(new Request { Kind = FieldRequest, Soldier = -1, Serial = field.Id });
        }

        /// <summary>Un tick : file de requêtes sous budget, puis suivi des chemins (ordre documenté sur la classe).</summary>
        public void Step()
        {
            ServeQueue();
            int count = _soldiers.Count;
            for (int i = 0; i < count; i++)
            {
                if (_mode[i] == None || _mode[i] == Waiting)
                {
                    continue;
                }
                if (_soldiers.IsDead(i))
                {
                    Release(i);
                    _mode[i] = None;
                    continue;
                }
                if (_movement.BlockedTicksOf(i) >= _rules.StuckTicks)
                {
                    // Débloquer (T-S3-08) : pas droit refusé par le terrain depuis trop longtemps (soldat poussé hors de son
                    // chemin contre un obstacle) : nouveau chemin depuis sa position, vers le même but.
                    RequestMove(i, _goal[i], _gait[i]);
                    _strict[i] = true;
                    continue;
                }
                if (_mode[i] == Path)
                {
                    if (_movement.HasDestination(i) && !NearIntermediate(i))
                    {
                        continue;
                    }
                    if (++_pathIndex[i] >= _pathCount[i])
                    {
                        _mode[i] = None;
                    }
                    else
                    {
                        _movement.SetDestination(i, _paths[i][_pathIndex[i]], _gait[i]);
                    }
                    continue;
                }
                FlowField field = FieldOf(_field[i]).Flow;
                FVec2 p = _soldiers.PositionOf(i);
                int x = (int)p.X, y = (int)p.Y;
                if (field.DistanceAt(x, y) != 0 && field.Downhill(x, y, out int nx, out int ny))
                {
                    // Cible recalculée à chaque tick depuis la cellule courante : un soldat poussé au-delà de sa cible par
                    // ses voisins vise la suivante au lieu de revenir en arrière (sinon les files se bloquent).
                    Fix half = Fix.FromRatio(1, 2);
                    var target = new FVec2((Fix)nx + half, (Fix)ny + half);
                    if (!_movement.HasDestination(i) || _movement.DestinationOf(i) != target)
                    {
                        _movement.SetDestination(i, target, _gait[i]);
                    }
                }
                else
                {
                    RequestMove(i, _goal[i], _gait[i]); // au pied du champ (ou hors de lui) : dernier bout en chemin
                }
            }
        }

        /// <summary>
        /// Point de passage intermédiaire (pas le but) à moins d'une cellule : validé sans y être exactement, pour qu'un
        /// soldat poussé par ses voisins ne revienne pas en arrière. Jamais après un déblocage (<see cref="IsStrict"/>).
        /// </summary>
        private bool NearIntermediate(int i) =>
            !_strict[i] && _pathIndex[i] < _pathCount[i] - 1 && FVec2.DistanceSquared(_soldiers.PositionOf(i), _paths[i][_pathIndex[i]]) < Fix.One;

        public void WriteHash(StateHasher hasher)
        {
            int count = _soldiers.Count;
            hasher.Write(count);
            for (int i = 0; i < count; i++)
            {
                hasher.Write(_mode[i]);
                hasher.Write(_serial[i]);
                hasher.Write(_goal[i].X);
                hasher.Write(_goal[i].Y);
                hasher.Write((byte)_gait[i]);
                hasher.Write(_field[i]);
                hasher.Write(_pathIndex[i]);
                hasher.Write(_strict[i]);
                hasher.Write(_pathCount[i]);
                for (int k = 0; k < _pathCount[i]; k++)
                {
                    hasher.Write(_paths[i][k].X);
                    hasher.Write(_paths[i][k].Y);
                }
            }
            hasher.Write(_fields.Count);
            foreach (Field f in _fields)
            {
                hasher.Write(f.Id);
                hasher.Write(f.Flow.WorkDone);
            }
            hasher.Write(PendingCount);
            for (int q = _head; q < _tail; q++)
            {
                hasher.Write(_queue[q].Kind);
                hasher.Write(_queue[q].Soldier);
                hasher.Write(_queue[q].Serial);
            }
            hasher.Write(_activeStarted);
            hasher.Write(_activeWork);
        }

        public void Save(SnapshotWriter writer)
        {
            int count = _soldiers.Count;
            writer.WriteCount(count);
            for (int i = 0; i < count; i++)
            {
                writer.WriteByte(_mode[i]);
                writer.WriteInt32(_serial[i]);
                WritePoint(writer, _goal[i]);
                writer.WriteByte((byte)_gait[i]);
                writer.WriteInt32(_field[i]);
                writer.WriteInt32(_pathIndex[i]);
                writer.WriteBool(_strict[i]);
                writer.WriteCount(_pathCount[i]);
                for (int k = 0; k < _pathCount[i]; k++)
                {
                    WritePoint(writer, _paths[i][k]);
                }
            }
            writer.WriteInt32(_nextFieldId);
            writer.WriteCount(_fields.Count);
            foreach (Field f in _fields)
            {
                writer.WriteInt32(f.Id);
                writer.WriteInt32(f.Flow.MinX);
                writer.WriteInt32(f.Flow.MinY);
                writer.WriteInt32(f.Flow.MaxX);
                writer.WriteInt32(f.Flow.MaxY);
                writer.WriteCount(f.Seeds.Length);
                foreach (int s in f.Seeds)
                {
                    writer.WriteInt32(s);
                }
                writer.WriteInt32(f.Flow.WorkDone);
            }
            writer.WriteCount(PendingCount);
            for (int q = _head; q < _tail; q++)
            {
                writer.WriteByte(_queue[q].Kind);
                writer.WriteInt32(_queue[q].Soldier);
                writer.WriteInt32(_queue[q].Serial);
                WritePoint(writer, _queue[q].Start);
                WritePoint(writer, _queue[q].Goal);
            }
            writer.WriteBool(_activeStarted);
            writer.WriteInt32(_activeWork);
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, sur un navigateur neuf construit sur les soldats déjà chargés.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(1);
            if (count != _soldiers.Count)
            {
                throw new InvalidDataException($"navigation : {count} soldats pour {_soldiers.Count} chargés");
            }
            for (int i = 0; i < count; i++)
            {
                _mode[i] = reader.ReadByte();
                _serial[i] = reader.ReadInt32();
                _goal[i] = ReadPoint(reader);
                _gait[i] = (Gait)reader.ReadByte();
                _field[i] = reader.ReadInt32();
                _pathIndex[i] = reader.ReadInt32();
                _strict[i] = reader.ReadBool();
                _pathCount[i] = reader.ReadCount(16);
                _paths[i] = new FVec2[Math.Max(_pathCount[i], 1)];
                for (int k = 0; k < _pathCount[i]; k++)
                {
                    _paths[i][k] = ReadPoint(reader);
                }
                if (_mode[i] > Flow || (byte)_gait[i] > (byte)Gait.Run || _pathIndex[i] < 0
                    || (_mode[i] == Path && _pathIndex[i] >= _pathCount[i]))
                {
                    throw new InvalidDataException($"navigation : soldat {i} invalide");
                }
            }
            _nextFieldId = reader.ReadInt32();
            int fields = reader.ReadCount(24);
            _fields.Clear();
            for (int f = 0; f < fields; f++)
            {
                int id = reader.ReadInt32(), minX = reader.ReadInt32(), minY = reader.ReadInt32();
                int maxX = reader.ReadInt32(), maxY = reader.ReadInt32();
                var seeds = new int[reader.ReadCount(4)];
                for (int s = 0; s < seeds.Length; s++)
                {
                    seeds[s] = reader.ReadInt32();
                    if ((uint)seeds[s] >= (uint)_grid.CellCount)
                    {
                        throw new InvalidDataException($"navigation : champ {id}, destination hors de la carte");
                    }
                }
                var field = new Field(id, minX, minY, maxX, maxY, seeds, _grid);
                int work = reader.ReadInt32();
                field.Flow.Advance(work);
                if (work < 0 || field.Flow.WorkDone != work)
                {
                    throw new InvalidDataException($"navigation : champ {id}, progression {work} impossible");
                }
                _fields.Add(field);
            }
            int pending = reader.ReadCount(1);
            _queue = new Request[Math.Max(64, pending)];
            _head = 0;
            _tail = 0;
            for (int q = 0; q < pending; q++)
            {
                _queue[_tail++] = new Request
                {
                    Kind = reader.ReadByte(),
                    Soldier = reader.ReadInt32(),
                    Serial = reader.ReadInt32(),
                    Start = ReadPoint(reader),
                    Goal = ReadPoint(reader),
                };
            }
            _activeStarted = reader.ReadBool();
            _activeWork = reader.ReadInt32();
            if (_activeStarted)
            {
                if (pending == 0 || _queue[0].Kind != PathRequest)
                {
                    throw new InvalidDataException("navigation : recherche en cours sans requête");
                }
                _finder.Begin(_queue[0].Start, _queue[0].Goal);
                _finder.Advance(_activeWork);
            }
        }

        private void ServeQueue()
        {
            int used = 0, budget = _rules.WorkUnitsPerTick;
            while (used < budget && _head < _tail)
            {
                ref Request r = ref _queue[_head];
                if (r.Kind == PathRequest)
                {
                    if (_serial[r.Soldier] != r.Serial || _mode[r.Soldier] != Waiting)
                    {
                        Dequeue();
                        continue;
                    }
                    if (!_activeStarted)
                    {
                        _finder.Begin(r.Start, r.Goal);
                        _activeStarted = true;
                        _activeWork = 0;
                    }
                    int u = _finder.Advance(budget - used);
                    used += u;
                    _activeWork += u;
                    if (_finder.Status == SearchStatus.Running)
                    {
                        break;
                    }
                    Install(r.Soldier);
                    Dequeue();
                    continue;
                }
                Field field = FieldOf(r.Serial);
                if (field == null)
                {
                    Dequeue();
                    continue;
                }
                used += field.Flow.Advance(budget - used);
                if (field.Flow.Status == SearchStatus.Running)
                {
                    break;
                }
                for (int i = 0; i < _soldiers.Count; i++)
                {
                    if (_mode[i] == Waiting && _field[i] == field.Id)
                    {
                        _mode[i] = Flow; // premier pas au suivi
                    }
                }
                Dequeue();
            }
            LastTickWork = used;
        }

        private void Install(int soldier)
        {
            _activeStarted = false;
            _activeWork = 0;
            if (_finder.Status != SearchStatus.Found)
            {
                _mode[soldier] = None;
                _movement.Stop(soldier);
                return;
            }
            int n = _finder.WaypointCount;
            if (_paths[soldier] == null || _paths[soldier].Length < n)
            {
                _paths[soldier] = new FVec2[Math.Max(n, 8)];
            }
            for (int k = 0; k < n; k++)
            {
                _paths[soldier][k] = _finder.Waypoint(k);
            }
            _pathCount[soldier] = n;
            _pathIndex[soldier] = 0;
            _mode[soldier] = Path;
            _movement.SetDestination(soldier, _paths[soldier][0], _gait[soldier]);
        }

        private void Prepare(int soldier, FVec2 goal, Gait gait)
        {
            Check(soldier);
            if (goal.X < Fix.Zero || goal.Y < Fix.Zero || goal.X >= (Fix)_grid.Width || goal.Y >= (Fix)_grid.Height)
            {
                throw new ArgumentOutOfRangeException(nameof(goal), goal, "destination hors de la carte");
            }
            Release(soldier);
            _serial[soldier]++;
            _mode[soldier] = Waiting;
            _strict[soldier] = false;
            _goal[soldier] = goal;
            _gait[soldier] = gait;
            _pathCount[soldier] = 0;
            _pathIndex[soldier] = 0;
            _movement.Stop(soldier);
        }

        /// <summary>Le soldat quitte son champ de flux ; un champ que plus personne ne suit est retiré (et sauté dans la file).</summary>
        private void Release(int soldier)
        {
            int id = _field[soldier];
            _field[soldier] = -1;
            if (id < 0)
            {
                return;
            }
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_field[i] == id)
                {
                    return;
                }
            }
            for (int f = 0; f < _fields.Count; f++)
            {
                if (_fields[f].Id == id)
                {
                    _fields.RemoveAt(f);
                    return;
                }
            }
        }

        private Field FieldOf(int id)
        {
            for (int f = 0; f < _fields.Count; f++)
            {
                if (_fields[f].Id == id)
                {
                    return _fields[f];
                }
            }
            return null;
        }

        private void Enqueue(Request request)
        {
            if (_tail == _queue.Length)
            {
                if (_head > 0)
                {
                    Array.Copy(_queue, _head, _queue, 0, _tail - _head);
                    _tail -= _head;
                    _head = 0;
                }
                else
                {
                    Array.Resize(ref _queue, _queue.Length * 2);
                }
            }
            _queue[_tail++] = request;
        }

        private void Dequeue()
        {
            _activeStarted = false;
            _activeWork = 0;
            if (++_head == _tail)
            {
                _head = 0;
                _tail = 0;
            }
        }

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }

        private static void WritePoint(SnapshotWriter writer, FVec2 p)
        {
            writer.WriteFix(p.X);
            writer.WriteFix(p.Y);
        }

        private static FVec2 ReadPoint(SnapshotReader reader) => new FVec2(reader.ReadFix(), reader.ReadFix());

        private struct Request
        {
            public byte Kind;
            public int Soldier;
            public int Serial; // numéro d'ordre du soldat (chemin) ou identifiant du champ (flux)
            public FVec2 Start;
            public FVec2 Goal;
        }

        private sealed class Field
        {
            public Field(int id, int minX, int minY, int maxX, int maxY, int[] seeds, NavGrid grid)
            {
                Id = id;
                Seeds = seeds;
                Flow = new FlowField(grid, minX, minY, maxX, maxY, seeds);
            }

            public int Id { get; }

            public int[] Seeds { get; }

            public FlowField Flow { get; }
        }
    }
}
