using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Ordres de l'infanterie (T-S3-05) : ordre courant et file d'ordres (Maj) par soldat. <see cref="Accept"/> reçoit les
    /// commandes du tick (<see cref="InfantryCommands"/>) ; <see cref="Step"/>, avant <see cref="Navigator.Step"/>, constate
    /// la fin des ordres, suit les cibles et dépile l'ordre suivant.
    /// <para>
    /// Règles : un ordre sans Maj remplace l'ordre courant et vide la file ; avec Maj, il attend la fin des précédents (ou
    /// s'exécute tout de suite si le soldat n'a rien à faire) ; file pleine = ordre ignoré. <c>Move</c>, <c>MoveFast</c>,
    /// <c>Sneak</c> (accroupi), <c>Retreat</c> (course) finissent à l'arrivée ; <c>Hold</c> (arrêt) et <c>Face</c> (arrêt
    /// et orientation) tout de suite ; <c>Follow</c> jamais (un ordre sans Maj l'arrête, ou la mort de la cible).
    /// <c>Garrison</c> : le soldat court au premier emplacement libre le long des murs de la maison (cellules franchissables
    /// du tour, une sur <see cref="OrderRules.GarrisonSpacing"/>), s'y accroupit tourné vers l'extérieur et le garde jusqu'au
    /// prochain ordre ; maison pleine = ordre ignoré ; donné à un membre d'une escouade formée, il dissout la formation.
    /// Pendant une retraite, le soldat ignore tout ordre jusqu'à l'arrivée. Les autres ordres d'un membre d'une escouade
    /// formée vont à son chef (<see cref="SquadFormations.Redirect"/>). Ordre invalide = ignoré, jamais d'exception.
    /// </para>
    /// Aucune allocation par tick. Hash et snapshot : tout l'état par soldat (ordre courant, point, cible, emplacement,
    /// garnison, file).
    /// </summary>
    public sealed class SoldierOrders
    {
        private const int RecordSize = 1 + 16 + 4 + 4 + 4 + 1 + 4;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Navigator _navigator;
        private readonly SquadFormations _formations;
        private readonly OrderRules _rules;
        private readonly TacticalMap _map;
        private readonly OrderKind[] _current;
        private readonly FVec2[] _point;
        private readonly int[] _target;
        private readonly int[] _house;
        private readonly int[] _spot;
        private readonly bool[] _garrisoned;
        private readonly int[] _queued;
        private readonly OrderKind[] _queueKind;
        private readonly FVec2[] _queuePoint;
        private readonly int[] _queueArg;
        private readonly int[] _spotStart;
        private readonly FVec2[] _spots;
        private readonly Fix[] _spotFacing;
        private readonly Fix _followSquared;
        private readonly Fix _repathSquared;

        /// <param name="houses">Maisons en rectangles de cellules (x, y, largeur, hauteur) à la suite, comme
        /// <c>GeneratedMap.Houses</c> ; vide sans maison.</param>
        public SoldierOrders(Soldiers soldiers, SoldierMovement movement, Navigator navigator, SquadFormations formations,
            OrderRules rules, TacticalMap map, ReadOnlySpan<int> houses)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _navigator = navigator;
            _formations = formations;
            int capacity = soldiers.Capacity;
            _current = new OrderKind[capacity];
            _point = new FVec2[capacity];
            _target = new int[capacity];
            _target.AsSpan().Fill(-1);
            _house = new int[capacity];
            _house.AsSpan().Fill(-1);
            _spot = new int[capacity];
            _spot.AsSpan().Fill(-1);
            _garrisoned = new bool[capacity];
            _queued = new int[capacity];
            _queueKind = new OrderKind[capacity * rules.QueueCapacity];
            _queuePoint = new FVec2[_queueKind.Length];
            _queueArg = new int[_queueKind.Length];
            _followSquared = rules.FollowDistance * rules.FollowDistance;
            _repathSquared = rules.FollowRepath * rules.FollowRepath;
            if (houses.Length % 4 != 0)
            {
                throw new ArgumentException($"maisons : {houses.Length} entiers, multiple de 4 attendu", nameof(houses));
            }
            _spotStart = new int[(houses.Length / 4) + 1];
            int total = 0;
            for (int h = 0; h < houses.Length; h += 4)
            {
                if (houses[h + 2] < 1 || houses[h + 3] < 1)
                {
                    throw new ArgumentException($"maison {h / 4} : taille {houses[h + 2]} × {houses[h + 3]}", nameof(houses));
                }
                total += (2 * (houses[h + 2] + houses[h + 3])) + 4;
            }
            _spots = new FVec2[total];
            _spotFacing = new Fix[total];
            int n = 0;
            for (int h = 0; h < houses.Length; h += 4)
            {
                _spotStart[h / 4] = n;
                n = Ring(houses[h], houses[h + 1], houses[h + 2], houses[h + 3], n);
            }
            _spotStart[_spotStart.Length - 1] = n;
        }

        /// <summary>Nombre de maisons connues (rangs de 0 à <see cref="HouseCount"/> − 1).</summary>
        public int HouseCount => _spotStart.Length - 1;

        public OrderKind CurrentOf(int soldier) => _current[Check(soldier)];

        public int QueuedCount(int soldier) => _queued[Check(soldier)];

        public OrderKind QueuedAt(int soldier, int index)
        {
            if ((uint)index >= (uint)_queued[Check(soldier)])
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "ordre absent de la file");
            }
            return _queueKind[(soldier * _rules.QueueCapacity) + index];
        }

        /// <summary>Vrai si le soldat tient son emplacement de garnison (arrivé, pas d'autre ordre depuis).</summary>
        public bool IsGarrisoned(int soldier) => _garrisoned[Check(soldier)];

        /// <summary>Indice du soldat suivi, ou −1.</summary>
        public int FollowTargetOf(int soldier) => _target[Check(soldier)];

        /// <summary>Nombre d'emplacements de garnison de la maison.</summary>
        public int GarrisonCapacity(int house) => _spotStart[CheckHouse(house) + 1] - _spotStart[house];

        public FVec2 GarrisonSpot(int house, int index)
        {
            if ((uint)index >= (uint)GarrisonCapacity(house))
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "emplacement absent");
            }
            return _spots[_spotStart[house] + index];
        }

        /// <summary>Soldats qui tiennent ou rejoignent un emplacement de la maison.</summary>
        public int GarrisonedCount(int house)
        {
            CheckHouse(house);
            int count = 0;
            for (int i = 0; i < _soldiers.Count; i++)
            {
                count += _house[i] == house ? 1 : 0;
            }
            return count;
        }

        /// <summary>
        /// Reçoit une commande du tick. Rend vrai si c'est un déplacement à exécuter tout de suite, que l'appelant regroupe
        /// et confie à la navigation (l'ordre courant, la posture et le point sont déjà posés ici).
        /// </summary>
        public bool Accept(in Command command)
        {
            OrderKind kind = InfantryCommands.KindOf(command);
            if (kind == OrderKind.None || command.A <= 0 || command.A > int.MaxValue)
            {
                return false;
            }
            int soldier = _soldiers.IndexOf((int)command.A);
            if (soldier < 0 || _soldiers.IsDead(soldier))
            {
                return false;
            }
            FVec2 point = new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C));
            int arg = -1;
            if (kind == OrderKind.Garrison)
            {
                if (command.B < 0 || command.B >= HouseCount)
                {
                    return false;
                }
                arg = (int)command.B;
                int squad = _soldiers.SquadOf(soldier);
                if (_formations != null && (uint)squad < (uint)_formations.SquadCapacity
                    && _formations.ShapeOf(squad) != FormationShape.None)
                {
                    _formations.SetShape(squad, FormationShape.None);
                }
            }
            else
            {
                soldier = _formations?.Redirect(soldier) ?? soldier;
            }
            if (kind == OrderKind.Follow)
            {
                arg = command.B > 0 && command.B <= int.MaxValue ? _soldiers.IndexOf((int)command.B) : -1;
                if (arg < 0 || arg == soldier || _soldiers.IsDead(arg))
                {
                    return false;
                }
            }
            if ((IsMove(kind) && !InMap(point)) || _current[soldier] == OrderKind.Retreat)
            {
                return false;
            }
            if (InfantryCommands.IsQueued(command) && (_current[soldier] != OrderKind.None || _queued[soldier] > 0))
            {
                if (_queued[soldier] < _rules.QueueCapacity)
                {
                    int q = (soldier * _rules.QueueCapacity) + _queued[soldier]++;
                    _queueKind[q] = kind;
                    _queuePoint[q] = point;
                    _queueArg[q] = arg;
                }
                return false;
            }
            if (kind == OrderKind.Garrison && FreeSpot(arg, soldier) < 0)
            {
                return false;
            }
            _queued[soldier] = 0;
            bool grouped = kind == OrderKind.Move || kind == OrderKind.MoveFast || kind == OrderKind.Sneak;
            Execute(soldier, kind, point, arg, !grouped);
            return grouped;
        }

        /// <summary>
        /// Reprise des ordres au relâchement du contrôle direct (T-S6-01) : déplacement ou repli repris vers son point, garnison
        /// reprise vers son emplacement ; le suivi reprend seul au prochain <see cref="Step"/>. Sans ordre : le soldat reste là.
        /// </summary>
        public void Resume(int soldier)
        {
            if (_soldiers.IsDead(Check(soldier)))
            {
                return;
            }
            OrderKind kind = _current[soldier];
            if (IsMove(kind))
            {
                Execute(soldier, kind, _point[soldier], -1, go: true);
            }
            else if (_spot[soldier] >= 0 && (kind == OrderKind.Garrison || _garrisoned[soldier]))
            {
                _current[soldier] = OrderKind.Garrison;
                _garrisoned[soldier] = false;
                _soldiers.SetPosture(soldier, Posture.Standing);
                Go(soldier, _point[soldier], Gait.Run);
            }
        }

        /// <summary>Un tick : fin des ordres, suivi, ordre suivant de la file, par indice croissant.</summary>
        public void Step()
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_soldiers.IsDead(i))
                {
                    _queued[i] = 0;
                    Leave(i);
                    continue;
                }
                if (_movement.IsDirect(i))
                {
                    continue; // contrôlé par un joueur (T-S6-01) : ordres gelés jusqu'à Resume
                }
                switch (_current[i])
                {
                    case OrderKind.Move:
                    case OrderKind.MoveFast:
                    case OrderKind.Sneak:
                    case OrderKind.Retreat:
                        if (!Moving(i))
                        {
                            _current[i] = OrderKind.None;
                        }
                        break;
                    case OrderKind.Garrison:
                        if (!Moving(i))
                        {
                            Arrive(i);
                        }
                        break;
                    case OrderKind.Follow:
                        Track(i);
                        break;
                }
                if (_current[i] == OrderKind.None && _queued[i] > 0)
                {
                    Pop(i);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                hasher.Write((int)_current[i]);
                hasher.Write(_point[i].X.Raw);
                hasher.Write(_point[i].Y.Raw);
                hasher.Write(_target[i]);
                hasher.Write(_house[i]);
                hasher.Write(_spot[i]);
                hasher.Write(_garrisoned[i]);
                hasher.Write(_queued[i]);
                for (int k = 0; k < _queued[i]; k++)
                {
                    int q = (i * _rules.QueueCapacity) + k;
                    hasher.Write((int)_queueKind[q]);
                    hasher.Write(_queuePoint[q].X.Raw);
                    hasher.Write(_queuePoint[q].Y.Raw);
                    hasher.Write(_queueArg[q]);
                }
            }
        }

        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(_soldiers.Count);
            for (int i = 0; i < _soldiers.Count; i++)
            {
                writer.WriteByte((byte)_current[i]);
                writer.WriteFix(_point[i].X);
                writer.WriteFix(_point[i].Y);
                writer.WriteInt32(_target[i]);
                writer.WriteInt32(_house[i]);
                writer.WriteInt32(_spot[i]);
                writer.WriteBool(_garrisoned[i]);
                writer.WriteInt32(_queued[i]);
                for (int k = 0; k < _queued[i]; k++)
                {
                    int q = (i * _rules.QueueCapacity) + k;
                    writer.WriteByte((byte)_queueKind[q]);
                    writer.WriteFix(_queuePoint[q].X);
                    writer.WriteFix(_queuePoint[q].Y);
                    writer.WriteInt32(_queueArg[q]);
                }
            }
        }

        public void Load(SnapshotReader reader)
        {
            if (reader.ReadCount(RecordSize) != _soldiers.Count)
            {
                throw new InvalidDataException("ordres : nombre de soldats différent");
            }
            for (int i = 0; i < _soldiers.Count; i++)
            {
                _current[i] = Kind(reader.ReadByte());
                _point[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _target[i] = Index(reader.ReadInt32(), _soldiers.Count);
                _house[i] = Index(reader.ReadInt32(), HouseCount);
                _spot[i] = reader.ReadInt32();
                if (_spot[i] < -1 || (_house[i] >= 0 && _spot[i] >= _spotStart[_house[i] + 1]))
                {
                    throw new InvalidDataException($"ordres : emplacement {_spot[i]} invalide");
                }
                _garrisoned[i] = reader.ReadBool();
                _queued[i] = reader.ReadInt32();
                if ((uint)_queued[i] > (uint)_rules.QueueCapacity)
                {
                    throw new InvalidDataException($"ordres : file de {_queued[i]} ordres");
                }
                for (int k = 0; k < _queued[i]; k++)
                {
                    int q = (i * _rules.QueueCapacity) + k;
                    _queueKind[q] = Kind(reader.ReadByte());
                    _queuePoint[q] = new FVec2(reader.ReadFix(), reader.ReadFix());
                    _queueArg[q] = reader.ReadInt32();
                }
            }
        }

        private static bool IsMove(OrderKind kind) =>
            kind == OrderKind.Move || kind == OrderKind.MoveFast || kind == OrderKind.Sneak || kind == OrderKind.Retreat;

        /// <summary>Quitte l'ordre courant (suivi, garnison) et pose le nouveau ; <paramref name="go"/> : lance le déplacement.</summary>
        private void Execute(int soldier, OrderKind kind, FVec2 point, int arg, bool go)
        {
            Leave(soldier);
            _current[soldier] = kind;
            _point[soldier] = point;
            switch (kind)
            {
                case OrderKind.Move:
                case OrderKind.MoveFast:
                case OrderKind.Retreat:
                    _soldiers.SetPosture(soldier, Posture.Standing);
                    if (go)
                    {
                        Go(soldier, point, kind == OrderKind.Move ? Gait.Walk : Gait.Run);
                    }
                    break;
                case OrderKind.Sneak:
                    _soldiers.SetPosture(soldier, Posture.Crouched);
                    if (go)
                    {
                        Go(soldier, point, Gait.Walk);
                    }
                    break;
                case OrderKind.Hold:
                    Halt(soldier);
                    _current[soldier] = OrderKind.None;
                    break;
                case OrderKind.Face:
                    Halt(soldier);
                    FVec2 toward = point - _soldiers.PositionOf(soldier);
                    if (toward != FVec2.Zero)
                    {
                        _soldiers.SetFacing(soldier, Angle(toward));
                    }
                    _current[soldier] = OrderKind.None;
                    break;
                case OrderKind.Garrison:
                    int spot = FreeSpot(arg, soldier);
                    if (spot < 0)
                    {
                        _current[soldier] = OrderKind.None;
                        break;
                    }
                    _house[soldier] = arg;
                    _spot[soldier] = spot;
                    _point[soldier] = _spots[spot];
                    _soldiers.SetPosture(soldier, Posture.Standing);
                    Go(soldier, _spots[spot], Gait.Run);
                    break;
                case OrderKind.Follow:
                    _target[soldier] = arg;
                    _soldiers.SetPosture(soldier, Posture.Standing);
                    Halt(soldier);
                    _point[soldier] = _soldiers.PositionOf(arg);
                    Track(soldier);
                    break;
            }
        }

        private void Pop(int soldier)
        {
            int q = soldier * _rules.QueueCapacity;
            OrderKind kind = _queueKind[q];
            FVec2 point = _queuePoint[q];
            int arg = _queueArg[q];
            _queued[soldier]--;
            for (int k = 0; k < _queued[soldier]; k++)
            {
                _queueKind[q + k] = _queueKind[q + k + 1];
                _queuePoint[q + k] = _queuePoint[q + k + 1];
                _queueArg[q + k] = _queueArg[q + k + 1];
            }
            if (kind == OrderKind.Follow && _soldiers.IsDead(arg))
            {
                return; // cible morte entre-temps : ordre sauté
            }
            Execute(soldier, kind, point, arg, true);
        }

        /// <summary>Fin de l'ordre courant : plus de cible suivie, emplacement de garnison libéré, debout.</summary>
        private void Leave(int soldier)
        {
            if (_house[soldier] >= 0 && !_soldiers.IsDead(soldier))
            {
                _soldiers.SetPosture(soldier, Posture.Standing);
            }
            _current[soldier] = OrderKind.None;
            _target[soldier] = -1;
            _house[soldier] = -1;
            _spot[soldier] = -1;
            _garrisoned[soldier] = false;
        }

        private void Arrive(int soldier)
        {
            int spot = _spot[soldier];
            if (FVec2.DistanceSquared(_soldiers.PositionOf(soldier), _spots[spot]) > Fix.One)
            {
                Leave(soldier); // emplacement hors d'atteinte : la navigation a renoncé
                return;
            }
            _current[soldier] = OrderKind.None;
            _garrisoned[soldier] = true;
            _soldiers.SetPosture(soldier, Posture.Crouched);
            _soldiers.SetFacing(soldier, _spotFacing[spot]);
        }

        /// <summary>Suivi : s'arrête à la distance de suivi ; au-delà, un nouveau chemin quand la cible s'est assez éloignée.</summary>
        private void Track(int soldier)
        {
            int target = _target[soldier];
            if (_soldiers.IsDead(target))
            {
                Halt(soldier);
                Leave(soldier);
                return;
            }
            FVec2 at = _soldiers.PositionOf(target);
            if (FVec2.DistanceSquared(_soldiers.PositionOf(soldier), at) <= _followSquared)
            {
                if (Moving(soldier))
                {
                    Halt(soldier);
                }
                return;
            }
            if (!Moving(soldier) || FVec2.DistanceSquared(_point[soldier], at) > _repathSquared)
            {
                _point[soldier] = at;
                Go(soldier, at, _movement.GaitOf(target));
            }
        }

        /// <summary>Premier emplacement libre de la maison (aucun autre soldat ne le tient ni ne le rejoint), ou −1.</summary>
        private int FreeSpot(int house, int self)
        {
            for (int s = _spotStart[house]; s < _spotStart[house + 1]; s++)
            {
                bool taken = false;
                for (int i = 0; i < _soldiers.Count && !taken; i++)
                {
                    taken = i != self && _spot[i] == s;
                }
                if (!taken)
                {
                    return s;
                }
            }
            return -1;
        }

        /// <summary>
        /// Emplacements du tour de la maison, dans le sens trigonométrique depuis le coin sud-ouest (x − 1, y − 1) : une
        /// cellule franchissable sur <see cref="OrderRules.GarrisonSpacing"/>, centre de la cellule, tournée vers l'extérieur.
        /// </summary>
        private int Ring(int x, int y, int w, int h, int n)
        {
            int length = (2 * (w + h)) + 4;
            FVec2 center = new FVec2((Fix)x + ((Fix)w / (Fix)2), (Fix)y + ((Fix)h / (Fix)2));
            for (int k = 0; k < length; k += _rules.GarrisonSpacing)
            {
                int cx, cy;
                if (k <= w + 1)
                {
                    cx = x - 1 + k;
                    cy = y - 1;
                }
                else if (k <= w + h + 2)
                {
                    cx = x + w;
                    cy = y - 1 + (k - (w + 1));
                }
                else if (k <= (2 * w) + h + 3)
                {
                    cx = x + w - (k - (w + h + 2));
                    cy = y + h;
                }
                else
                {
                    cx = x - 1;
                    cy = y + h - (k - ((2 * w) + h + 3));
                }
                FVec2 cell = new FVec2((Fix)cx + Fix.FromRatio(1, 2), (Fix)cy + Fix.FromRatio(1, 2));
                if (_movement.IsPassable(cell))
                {
                    _spots[n] = cell;
                    _spotFacing[n] = Angle(cell - center);
                    n++;
                }
            }
            return n;
        }

        private bool Moving(int soldier) =>
            _movement.HasDestination(soldier) || (_navigator != null && _navigator.HasGoal(soldier));

        private void Go(int soldier, FVec2 goal, Gait gait)
        {
            if (_navigator != null)
            {
                _navigator.RequestMove(soldier, goal, gait);
            }
            else
            {
                _movement.SetDestination(soldier, goal, gait);
            }
        }

        private void Halt(int soldier)
        {
            if (_navigator != null)
            {
                _navigator.Cancel(soldier);
            }
            else
            {
                _movement.Stop(soldier);
            }
        }

        private bool InMap(FVec2 p) =>
            p.X >= Fix.Zero && p.Y >= Fix.Zero && p.X < (Fix)_map.Width && p.Y < (Fix)_map.Height;

        private static Fix Angle(FVec2 direction)
        {
            Fix a = FixMath.Atan2(direction.Y, direction.X);
            if (a < Fix.Zero)
            {
                a += Fix.TwoPi;
            }
            return a >= Fix.TwoPi ? Fix.Zero : a;
        }

        private static OrderKind Kind(byte value) =>
            value <= (byte)OrderKind.Follow ? (OrderKind)value : throw new InvalidDataException($"ordres : genre {value} inconnu");

        private static int Index(int value, int count) =>
            value >= -1 && value < count ? value : throw new InvalidDataException($"ordres : indice {value} hors de [−1, {count})");

        private int CheckHouse(int house) =>
            (uint)house < (uint)HouseCount ? house : throw new ArgumentOutOfRangeException(nameof(house), house, "maison inconnue");

        private int Check(int soldier) =>
            (uint)soldier < (uint)_soldiers.Count ? soldier : throw new ArgumentOutOfRangeException(nameof(soldier), soldier, "soldat inconnu");
    }
}
