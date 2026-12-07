using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Ordres des soldats et des escouades (T-S3-05). Un ordre vise un soldat (<see cref="Order"/>) ; il vaut pour son
    /// unité : sa formation s'il en a une (le chef l'exécute, les membres suivent leurs emplacements), sinon lui seul. Chaque
    /// unité a un ordre en cours et une file (Maj) de <see cref="OrderRules.QueueCapacity"/> ordres au plus ; un ordre sans
    /// Maj vide la file et remplace l'ordre en cours. <c>Hold</c> et <c>Face</c> sont instantanés ; un déplacement finit à
    /// l'arrivée (ou si le but est inaccessible) ; <c>Garrison</c> finit à l'entrée ; <c>Follow</c> dure jusqu'à nouvel
    /// ordre ou la mort de la cible. Si le chef meurt, le suivant reprend l'ordre en cours.
    /// <para>
    /// Garnison : l'exécutant gagne l'entrée du bâtiment (cellule franchissable la plus proche du centre de l'emprise) ; à
    /// son arrivée, chaque membre vivant de l'unité, par indice croissant, prend la première fenêtre libre des segments
    /// intacts (les autres restent dehors) et y est posté, immobile. Tout ordre autre que <c>Hold</c>, <c>Face</c> ou une
    /// garnison dans le même bâtiment fait sortir l'unité par l'entrée.
    /// </para>
    /// <para>
    /// Ordre d'un tick, fixe : <see cref="Apply"/> (commandes du tick, dans l'ordre de la file), <c>Navigator.Step</c>,
    /// <c>Formations.Step</c>, <see cref="Step"/> (fin des ordres et suite de la file, par unité croissante : soldats isolés
    /// puis formations ; soldats en garnison maintenus immobiles), <c>SoldierMovement.Step</c>. Un ordre refusé (soldat
    /// inconnu ou mort, point hors carte, bâtiment inconnu, file pleine, commande mal formée) est compté dans
    /// <see cref="RejectedCount"/>. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class Orders
    {
        private const int NoBuilding = -1;
        private const int Centimetres = 100;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Navigator _navigator;
        private readonly Formations _formations;
        private readonly NavGrid _grid;
        private readonly BuildingLayer _buildings;
        private readonly OrderRules _rules;
        private readonly int _lone;
        private readonly int _cap;
        private readonly OrderKind[] _kind;
        private readonly long[] _b;
        private readonly long[] _c;
        private readonly int[] _executor;
        private readonly FVec2[] _followGoal;
        private readonly int[] _queued;
        private readonly OrderKind[] _queueKind;
        private readonly long[] _queueB;
        private readonly long[] _queueC;
        private readonly int[] _garrison;
        private readonly int[] _window;

        /// <param name="buildings">Bâtiments de la carte, ou <c>null</c> (tout ordre <c>Garrison</c> est alors refusé).</param>
        public Orders(Soldiers soldiers, SoldierMovement movement, Navigator navigator, Formations formations, NavGrid grid,
            BuildingLayer buildings, OrderRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            _formations = formations ?? throw new ArgumentNullException(nameof(formations));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _buildings = buildings;
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _lone = soldiers.Capacity;
            _cap = rules.QueueCapacity;
            int units = _lone + formations.Capacity;
            _kind = new OrderKind[units];
            _b = new long[units];
            _c = new long[units];
            _executor = new int[units];
            _followGoal = new FVec2[units];
            _queued = new int[units];
            _queueKind = new OrderKind[units * _cap];
            _queueB = new long[units * _cap];
            _queueC = new long[units * _cap];
            _garrison = new int[_lone];
            _garrison.AsSpan().Fill(NoBuilding);
            _window = new int[_lone];
        }

        /// <summary>Ordres refusés depuis le début de la bataille.</summary>
        public int RejectedCount { get; private set; }

        /// <summary>Ordre en cours de l'unité du soldat.</summary>
        public OrderKind CurrentOrderOf(int soldier) => _kind[UnitOf(Check(soldier))];

        /// <summary>Ordres en attente (Maj) de l'unité du soldat.</summary>
        public int QueuedCountOf(int soldier) => _queued[UnitOf(Check(soldier))];

        /// <summary>Bâtiment où le soldat est posté, ou -1.</summary>
        public int GarrisonOf(int soldier) => _garrison[Check(soldier)];

        /// <summary>Applique les commandes du tick (déjà triées) ; les commandes d'un autre système sont ignorées.</summary>
        public void Apply(ReadOnlySpan<Command> commands)
        {
            for (int i = 0; i < commands.Length; i++)
            {
                if (!Order.IsOrderType(commands[i].Type))
                {
                    continue;
                }
                if (!Order.TryFrom(commands[i], out Order order) || !Accept(order))
                {
                    RejectedCount++;
                }
            }
        }

        /// <summary>Un tick : fin des ordres et suite de la file, puis soldats en garnison immobiles (ordre sur la classe).</summary>
        public void Step()
        {
            for (int u = 0; u < _kind.Length; u++)
            {
                if (_kind[u] == OrderKind.None)
                {
                    continue;
                }
                int exec = ExecutorOf(u);
                if (exec < 0)
                {
                    _kind[u] = OrderKind.None;
                    _queued[u] = 0;
                    continue;
                }
                if (exec != _executor[u])
                {
                    _executor[u] = exec; // chef tué : le suivant reprend l'ordre en cours
                    Launch(u, exec);
                    continue;
                }
                Progress(u, exec);
            }
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                if (_garrison[s] != NoBuilding && _movement.HasDestination(s))
                {
                    _movement.Stop(s);
                }
            }
        }

        /// <summary>Écrit les ordres en cours, les files, les garnisons et le compte des refus dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(RejectedCount);
            for (int u = 0; u < _kind.Length; u++)
            {
                hasher.Write((byte)_kind[u]);
                if (_kind[u] == OrderKind.None)
                {
                    continue;
                }
                hasher.Write(_b[u]);
                hasher.Write(_c[u]);
                hasher.Write(_executor[u]);
                hasher.Write(_followGoal[u].X);
                hasher.Write(_followGoal[u].Y);
                hasher.Write(_queued[u]);
                for (int k = 0; k < _queued[u]; k++)
                {
                    hasher.Write((byte)_queueKind[(u * _cap) + k]);
                    hasher.Write(_queueB[(u * _cap) + k]);
                    hasher.Write(_queueC[(u * _cap) + k]);
                }
            }
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                hasher.Write(_garrison[s]);
                hasher.Write(_window[s]);
            }
        }

        /// <summary>Écrit l'état dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteInt32(RejectedCount);
            writer.WriteCount(_kind.Length);
            writer.WriteCount(_cap);
            for (int u = 0; u < _kind.Length; u++)
            {
                writer.WriteByte((byte)_kind[u]);
                writer.WriteInt64(_b[u]);
                writer.WriteInt64(_c[u]);
                writer.WriteInt32(_executor[u]);
                writer.WriteFix(_followGoal[u].X);
                writer.WriteFix(_followGoal[u].Y);
                writer.WriteCount(_queued[u]);
                for (int k = 0; k < _queued[u]; k++)
                {
                    writer.WriteByte((byte)_queueKind[(u * _cap) + k]);
                    writer.WriteInt64(_queueB[(u * _cap) + k]);
                    writer.WriteInt64(_queueC[(u * _cap) + k]);
                }
            }
            writer.WriteCount(_lone);
            for (int s = 0; s < _lone; s++)
            {
                writer.WriteInt32(_garrison[s]);
                writer.WriteInt32(_window[s]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/> (mêmes capacités) ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int rejected = reader.ReadInt32();
            if (reader.ReadCount(1) != _kind.Length || reader.ReadCount(1) != _cap || rejected < 0)
            {
                throw new InvalidDataException("ordres : capacités différentes de celles du snapshot");
            }
            var kind = new OrderKind[_kind.Length];
            var b = new long[_b.Length];
            var c = new long[_c.Length];
            var executor = new int[_executor.Length];
            var follow = new FVec2[_followGoal.Length];
            var queued = new int[_queued.Length];
            var qKind = new OrderKind[_queueKind.Length];
            var qB = new long[_queueB.Length];
            var qC = new long[_queueC.Length];
            for (int u = 0; u < kind.Length; u++)
            {
                kind[u] = Kind(reader.ReadByte(), true);
                b[u] = reader.ReadInt64();
                c[u] = reader.ReadInt64();
                executor[u] = reader.ReadInt32();
                follow[u] = new FVec2(reader.ReadFix(), reader.ReadFix());
                queued[u] = reader.ReadCount(17);
                if (queued[u] > _cap)
                {
                    throw new InvalidDataException($"ordres : file de {queued[u]} pour une capacité de {_cap}");
                }
                for (int k = 0; k < queued[u]; k++)
                {
                    qKind[(u * _cap) + k] = Kind(reader.ReadByte(), false);
                    qB[(u * _cap) + k] = reader.ReadInt64();
                    qC[(u * _cap) + k] = reader.ReadInt64();
                }
            }
            if (reader.ReadCount(8) != _lone)
            {
                throw new InvalidDataException("ordres : nombre de soldats différent");
            }
            var garrison = new int[_lone];
            var window = new int[_lone];
            for (int s = 0; s < _lone; s++)
            {
                garrison[s] = reader.ReadInt32();
                window[s] = reader.ReadInt32();
                int buildings = _buildings == null ? 0 : _buildings.Count;
                if (garrison[s] < NoBuilding || garrison[s] >= buildings || window[s] < 0)
                {
                    throw new InvalidDataException($"ordres : garnison du soldat {s} invalide");
                }
            }
            RejectedCount = rejected;
            kind.CopyTo(_kind, 0);
            b.CopyTo(_b, 0);
            c.CopyTo(_c, 0);
            executor.CopyTo(_executor, 0);
            follow.CopyTo(_followGoal, 0);
            queued.CopyTo(_queued, 0);
            qKind.CopyTo(_queueKind, 0);
            qB.CopyTo(_queueB, 0);
            qC.CopyTo(_queueC, 0);
            garrison.CopyTo(_garrison, 0);
            window.CopyTo(_window, 0);
        }

        private static OrderKind Kind(byte value, bool allowNone)
        {
            if (value > (byte)OrderKind.Follow || (!allowNone && value == 0))
            {
                throw new InvalidDataException($"ordres : verbe {value} inconnu");
            }
            return (OrderKind)value;
        }

        // Vérifie la cible et les arguments, puis remplace l'ordre en cours ou l'ajoute à la file.
        private bool Accept(in Order order)
        {
            int s = _soldiers.IndexOf(order.SoldierUid);
            if (s < 0 || _soldiers.IsDead(s))
            {
                return false;
            }
            switch (order.Kind)
            {
                case OrderKind.Move:
                case OrderKind.MoveFast:
                case OrderKind.Sneak:
                case OrderKind.Retreat:
                    FVec2 p = order.Point;
                    if (p.X < Fix.Zero || p.Y < Fix.Zero || p.X >= (Fix)_grid.Width || p.Y >= (Fix)_grid.Height)
                    {
                        return false;
                    }
                    break;
                case OrderKind.Garrison:
                    if (_buildings == null || order.B >= _buildings.Count)
                    {
                        return false;
                    }
                    break;
                case OrderKind.Follow:
                    int target = _soldiers.IndexOf((int)order.B);
                    if (target < 0 || _soldiers.IsDead(target) || UnitOf(target) == UnitOf(s))
                    {
                        return false;
                    }
                    break;
            }
            int u = UnitOf(s);
            if (order.Queued && _kind[u] != OrderKind.None)
            {
                if (_queued[u] == _cap)
                {
                    return false;
                }
                int k = (u * _cap) + _queued[u]++;
                _queueKind[k] = order.Kind;
                _queueB[k] = order.B;
                _queueC[k] = order.C;
                return true;
            }
            _queued[u] = 0;
            Begin(u, order.Kind, order.B, order.C);
            return true;
        }

        // Commence un ordre : sortie de garnison si besoin, posture, puis lancement par l'exécutant.
        private void Begin(int u, OrderKind kind, long b, long c)
        {
            int exec = ExecutorOf(u);
            if (exec < 0)
            {
                _kind[u] = OrderKind.None;
                _queued[u] = 0;
                return;
            }
            _kind[u] = kind;
            _b[u] = b;
            _c[u] = c;
            _executor[u] = exec;
            bool stays = kind == OrderKind.Hold || kind == OrderKind.Face || (kind == OrderKind.Garrison && _garrison[exec] == (int)b);
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                if (_soldiers.IsDead(s) || UnitOf(s) != u)
                {
                    continue;
                }
                if (!stays && _garrison[s] != NoBuilding)
                {
                    Leave(s);
                }
                if (kind == OrderKind.Sneak)
                {
                    _soldiers.SetPosture(s, Posture.Crouched);
                }
                else if (kind != OrderKind.Hold && kind != OrderKind.Face)
                {
                    _soldiers.SetPosture(s, Posture.Standing);
                }
                if (kind == OrderKind.Face)
                {
                    _soldiers.SetFacing(s, Fix.FromRaw(b));
                }
            }
            Launch(u, exec);
        }

        // Donne à l'exécutant ce qu'il doit faire pour l'ordre en cours (au début, ou quand un nouveau chef le reprend).
        private void Launch(int u, int exec)
        {
            switch (_kind[u])
            {
                case OrderKind.Move:
                case OrderKind.Sneak:
                    _navigator.RequestPath(exec, Point(u), Gait.Walk);
                    break;
                case OrderKind.MoveFast:
                case OrderKind.Retreat:
                    _navigator.RequestPath(exec, Point(u), Gait.Run);
                    break;
                case OrderKind.Hold:
                case OrderKind.Face:
                    _navigator.Cancel(exec);
                    Complete(u);
                    break;
                case OrderKind.Garrison:
                    int building = (int)_b[u];
                    if (_garrison[exec] == building)
                    {
                        Enter(u, building);
                        Complete(u);
                    }
                    else if (_buildings.UsableWindowCountOf(building) == 0 || !Entrance(building, out FVec2 entrance))
                    {
                        Complete(u); // rien à occuper ou entrée introuvable : ordre abandonné
                    }
                    else
                    {
                        _navigator.RequestPath(exec, entrance, Gait.Walk);
                    }
                    break;
                case OrderKind.Follow:
                    _followGoal[u] = FVec2.Zero;
                    _navigator.Cancel(exec);
                    Progress(u, exec);
                    break;
            }
        }

        // Suivi d'un ordre en cours : arrivée, échec, ou nouveau chemin vers la cible suivie.
        private void Progress(int u, int exec)
        {
            PathStatus status = _navigator.StatusOf(exec);
            switch (_kind[u])
            {
                case OrderKind.Move:
                case OrderKind.MoveFast:
                case OrderKind.Sneak:
                case OrderKind.Retreat:
                    if (status == PathStatus.NotFound || _navigator.HasArrived(exec))
                    {
                        Complete(u);
                    }
                    break;
                case OrderKind.Garrison:
                    if (status == PathStatus.NotFound)
                    {
                        Complete(u);
                    }
                    else if (_navigator.HasArrived(exec))
                    {
                        Enter(u, (int)_b[u]);
                        Complete(u);
                    }
                    break;
                case OrderKind.Follow:
                    int target = _soldiers.IndexOf((int)_b[u]);
                    if (target < 0 || _soldiers.IsDead(target))
                    {
                        Complete(u);
                        break;
                    }
                    FVec2 there = _soldiers.PositionOf(target);
                    Fix near = _rules.FollowDistance, repath = _rules.FollowRepath;
                    if ((there - _soldiers.PositionOf(exec)).LengthSquared <= near * near)
                    {
                        if (status != PathStatus.None)
                        {
                            _navigator.Cancel(exec);
                        }
                    }
                    else if (status == PathStatus.None || status == PathStatus.NotFound || _navigator.HasArrived(exec)
                        || (there - _followGoal[u]).LengthSquared > repath * repath)
                    {
                        _followGoal[u] = there;
                        _navigator.RequestPath(exec, there, Gait.Walk);
                    }
                    break;
            }
        }

        // Ordre en cours terminé : suivant de la file, ou aucun.
        private void Complete(int u)
        {
            if (_queued[u] == 0)
            {
                _kind[u] = OrderKind.None;
                return;
            }
            int first = u * _cap;
            OrderKind kind = _queueKind[first];
            long b = _queueB[first], c = _queueC[first];
            _queued[u]--;
            Array.Copy(_queueKind, first + 1, _queueKind, first, _queued[u]);
            Array.Copy(_queueB, first + 1, _queueB, first, _queued[u]);
            Array.Copy(_queueC, first + 1, _queueC, first, _queued[u]);
            Begin(u, kind, b, c);
        }

        // Poste chaque membre vivant de l'unité, hors garnison, à la première fenêtre libre d'un segment intact.
        private void Enter(int u, int building)
        {
            BuildingDefinition type = _buildings.DefinitionOf(building);
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                if (_soldiers.IsDead(s) || UnitOf(s) != u || _garrison[s] != NoBuilding)
                {
                    continue;
                }
                int window = 0;
                for (int seg = 0; seg < type.Segments.Count; seg++)
                {
                    int windows = type.Segments[seg].Windows.Count;
                    if (_buildings.IsSegmentDestroyed(building, seg))
                    {
                        window += windows;
                        continue;
                    }
                    for (int k = 0; k < windows; k++, window++)
                    {
                        if (IsTaken(building, window))
                        {
                            continue;
                        }
                        WindowSlot slot = type.Segments[seg].Windows[k];
                        _garrison[s] = building;
                        _window[s] = window;
                        _navigator.Cancel(s);
                        _soldiers.SetPosition(s, Local(building, Fix.FromRatio(slot.XCm, Centimetres), Fix.FromRatio(slot.YCm, Centimetres)));
                        _soldiers.SetVelocity(s, FVec2.Zero);
                        if (_soldiers.StateOf(s) == SoldierState.Moving)
                        {
                            _soldiers.SetState(s, SoldierState.Idle);
                        }
                        seg = type.Segments.Count; // posté : soldat suivant
                        break;
                    }
                }
            }
        }

        private bool IsTaken(int building, int window)
        {
            int count = _soldiers.Count;
            for (int s = 0; s < count; s++)
            {
                if (_garrison[s] == building && _window[s] == window && !_soldiers.IsDead(s))
                {
                    return true;
                }
            }
            return false;
        }

        // Sortie de garnison : le soldat est reposé à l'entrée du bâtiment (ou laissé à sa fenêtre s'il n'y en a pas).
        private void Leave(int s)
        {
            if (Entrance(_garrison[s], out FVec2 entrance))
            {
                _soldiers.SetPosition(s, entrance);
            }
            _garrison[s] = NoBuilding;
            _window[s] = 0;
        }

        /// <summary>Entrée : centre de la cellule franchissable la plus proche du centre de l'emprise, anneau par anneau.</summary>
        private bool Entrance(int building, out FVec2 entrance)
        {
            BuildingDefinition type = _buildings.DefinitionOf(building);
            FVec2 centre = Local(building, Fix.FromRatio(type.WidthCm, 2 * Centimetres), Fix.FromRatio(type.DepthCm, 2 * Centimetres));
            int cx = (int)Fix.Floor(centre.X), cy = (int)Fix.Floor(centre.Y);
            Fix half = Fix.FromRatio(1, 2);
            for (int r = 0; r <= _rules.GarrisonEntranceRadius; r++)
            {
                Fix best = Fix.MaxValue;
                entrance = default;
                for (int y = cy - r; y <= cy + r; y++)
                {
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        bool ring = Math.Abs(x - cx) == r || Math.Abs(y - cy) == r;
                        if (!ring || x < 0 || y < 0 || x >= _grid.Width || y >= _grid.Height
                            || _grid.WeightAt((y * _grid.Width) + x) == 0)
                        {
                            continue;
                        }
                        var cell = new FVec2((Fix)x + half, (Fix)y + half);
                        Fix d = (cell - centre).LengthSquared;
                        if (d < best)
                        {
                            best = d;
                            entrance = cell;
                        }
                    }
                }
                if (best != Fix.MaxValue)
                {
                    return true;
                }
            }
            entrance = default;
            return false;
        }

        // Point du repère local du bâtiment (x le long de la largeur, y de la profondeur, en m) dans le repère de la carte.
        private FVec2 Local(int building, Fix x, Fix y)
        {
            FVec2 origin = _buildings.PositionOf(building);
            Fix angle = _buildings.OrientationOf(building);
            Fix cos = FixMath.Cos(angle), sin = FixMath.Sin(angle);
            return new FVec2(origin.X + (x * cos) - (y * sin), origin.Y + (x * sin) + (y * cos));
        }

        private FVec2 Point(int u) => new FVec2(Fix.FromRaw(_b[u]), Fix.FromRaw(_c[u]));

        // Unité d'un soldat : sa formation (indices après les soldats), sinon lui-même.
        private int UnitOf(int soldier)
        {
            int f = _formations.FormationOf(soldier);
            return f < 0 ? soldier : _lone + f;
        }

        // Exécutant d'une unité : le chef (premier vivant) d'une formation, ou le soldat isolé vivant ; -1 sinon.
        private int ExecutorOf(int u)
        {
            if (u >= _lone)
            {
                return _formations.LeaderOf(u - _lone);
            }
            return _soldiers.IsDead(u) ? -1 : u;
        }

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
