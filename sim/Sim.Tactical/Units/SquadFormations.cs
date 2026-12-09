using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Navigation;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Formations d'escouade (T-S3-04) : ligne, colonne, coin, échelon, dispersion (<see cref="FormationShape"/>). Le chef
    /// est le soldat vivant de plus petit indice de l'escouade ; lui seul suit les ordres (un ordre donné à un membre lui
    /// est redirigé, <see cref="Redirect"/>) ; les autres, par rang d'indice croissant, vont à leur emplacement, calculé
    /// autour du chef (<see cref="SlotOffset"/>, repère local : X à droite, Y devant) dans le sens de sa marche.
    /// <para>
    /// <see cref="Step"/>, à chaque tick entre <see cref="Navigator.Step"/> et <see cref="SoldierMovement.Step"/> :
    /// 1) par soldat, indice croissant : chef, rang et vitesse du plus lent de chaque escouade formée ; 2) par escouade :
    /// sens de marche (vers la destination du chef), forme effective = colonne si le passage est plus étroit que
    /// <see cref="FormationRules.NarrowPassageWidth"/> au chef ou <see cref="FormationRules.Lookahead"/> devant lui (pont,
    /// route étroite) ; 3) par soldat : emplacement (celui de la colonne s'il est infranchissable, sinon le chef), destination ;
    /// au-delà de <see cref="FormationRules.CohesionMax"/> de son emplacement, il rejoint par un chemin (navigation) et le chef
    /// attend ; 4) plafond de vitesse du chef : le plus lent, ou 0 s'il attend.
    /// Aucune allocation par tick. Hash et snapshot : forme et sens de marche par escouade, rattrapage par soldat (le reste
    /// est recalculé à chaque tick).
    /// </para>
    /// </summary>
    public sealed class SquadFormations
    {
        /// <summary>Type de commande « formation » : A = escouade, B = forme (<see cref="FormationShape"/>).</summary>
        public const int OrderType = 2;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Navigator _navigator;
        private readonly FormationRules _rules;
        private readonly FormationShape[] _shape;
        private readonly FormationShape[] _effective;
        private readonly FVec2[] _heading;
        private readonly int[] _leader;
        private readonly int[] _members;
        private readonly Fix[] _slowest;
        private readonly bool[] _waiting;
        private readonly int[] _rank;
        private readonly FVec2[] _slot;
        private readonly bool[] _catchingUp;
        private readonly Fix _cohesionSquared;
        private readonly Fix _rejoinSquared;
        private readonly Fix _runSquared;

        /// <param name="navigator">Navigation pour rejoindre la formation, ou null (ligne droite).</param>
        public SquadFormations(Soldiers soldiers, SoldierMovement movement, Navigator navigator, FormationRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _navigator = navigator;
            int capacity = soldiers.Capacity;
            _shape = new FormationShape[capacity];
            _effective = new FormationShape[capacity];
            _heading = new FVec2[capacity];
            _heading.AsSpan().Fill(new FVec2(Fix.Zero, Fix.One));
            _leader = new int[capacity];
            _leader.AsSpan().Fill(-1);
            _members = new int[capacity];
            _slowest = new Fix[capacity];
            _waiting = new bool[capacity];
            _rank = new int[capacity];
            _slot = new FVec2[capacity];
            _catchingUp = new bool[capacity];
            _cohesionSquared = rules.CohesionMax * rules.CohesionMax;
            Fix half = rules.CohesionMax / (Fix)2;
            _rejoinSquared = half * half;
            _runSquared = rules.CatchUpRun * rules.CatchUpRun;
        }

        /// <summary>Nombre d'escouades possibles (identifiants de 0 à <see cref="SquadCapacity"/> − 1).</summary>
        public int SquadCapacity => _shape.Length;

        /// <summary>Commande « formation » de l'escouade <paramref name="squad"/>, pour le tick <paramref name="tick"/>.</summary>
        public static Command Order(long tick, int player, int sequence, int squad, FormationShape shape) =>
            new Command(tick, player, sequence, OrderType, squad, (long)shape, 0, 0);

        /// <summary>
        /// Décalage de l'emplacement de rang <paramref name="rank"/> (0 = chef) dans le repère du chef (X à droite, Y devant),
        /// en m. Ligne : alternés à droite puis à gauche ; colonne : à la file ; coin : en V derrière le chef ; échelon : en
        /// diagonale arrière droite ; dispersion : comme la ligne, un sur deux en retrait.
        /// </summary>
        public static FVec2 SlotOffset(FormationShape shape, int rank, Fix spacing)
        {
            if (rank <= 0)
            {
                return FVec2.Zero;
            }
            int n = (rank + 1) / 2;
            Fix side = (rank & 1) == 1 ? spacing * (Fix)n : -(spacing * (Fix)n);
            switch (shape)
            {
                case FormationShape.Line:
                    return new FVec2(side, Fix.Zero);
                case FormationShape.Column:
                    return new FVec2(Fix.Zero, -(spacing * (Fix)rank));
                case FormationShape.Wedge:
                    return new FVec2(side, -(spacing * (Fix)n));
                case FormationShape.Echelon:
                    return new FVec2(spacing * (Fix)rank, -(spacing * (Fix)rank));
                case FormationShape.Dispersed:
                    return new FVec2(side, (n & 1) == 1 ? -spacing : Fix.Zero);
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, "forme sans emplacements");
            }
        }

        public FormationShape ShapeOf(int squad) => _shape[CheckSquad(squad)];

        /// <summary>Forme suivie au dernier tick : la colonne dans un passage étroit, sinon <see cref="ShapeOf"/>.</summary>
        public FormationShape EffectiveShapeOf(int squad) => _effective[CheckSquad(squad)];

        /// <summary>Emplacement du soldat au dernier tick (sa position s'il ne suit pas de formation, ou s'il est le chef).</summary>
        public FVec2 SlotOf(int soldier) => _slot[CheckSoldier(soldier)];

        /// <summary>Vrai si le soldat, trop loin de son emplacement, le rejoint par un chemin.</summary>
        public bool IsCatchingUp(int soldier) => _catchingUp[CheckSoldier(soldier)];

        /// <summary>Change la formation de l'escouade ; ses membres (sauf le chef) quittent leurs ordres pour leur emplacement.</summary>
        public void SetShape(int squad, FormationShape shape)
        {
            CheckSquad(squad);
            if ((byte)shape > (byte)FormationShape.Dispersed)
            {
                throw new ArgumentOutOfRangeException(nameof(shape), shape, "forme inconnue");
            }
            int leader = FindLeader(squad);
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_soldiers.SquadOf(i) != squad || _soldiers.IsDead(i))
                {
                    continue;
                }
                _movement.SetSpeedLimit(i, Fix.MaxValue);
                _catchingUp[i] = false;
                if (i == leader)
                {
                    if (_shape[squad] == FormationShape.None && _movement.HasDestination(i))
                    {
                        _heading[squad] = Heading(i, _heading[squad]);
                    }
                    continue;
                }
                if (_navigator != null)
                {
                    _navigator.Cancel(i);
                }
                else
                {
                    _movement.Stop(i);
                }
            }
            if (shape == FormationShape.None)
            {
                _effective[squad] = FormationShape.None;
            }
            _shape[squad] = shape;
        }

        /// <summary>Soldat qui reçoit un ordre donné à <paramref name="soldier"/> : le chef de sa formation, ou lui-même.</summary>
        public int Redirect(int soldier)
        {
            int squad = _soldiers.SquadOf(CheckSoldier(soldier));
            if ((uint)squad >= (uint)_shape.Length || _shape[squad] == FormationShape.None)
            {
                return soldier;
            }
            int leader = FindLeader(squad);
            return leader < 0 ? soldier : leader;
        }

        /// <summary>Un tick (ordre documenté sur la classe).</summary>
        public void Step()
        {
            int count = _soldiers.Count;
            for (int i = 0; i < count; i++)
            {
                int s = _soldiers.SquadOf(i);
                if ((uint)s < (uint)_shape.Length)
                {
                    _leader[s] = -1;
                    _waiting[s] = false;
                }
            }
            for (int i = 0; i < count; i++)
            {
                _slot[i] = _soldiers.PositionOf(i);
                int s = _soldiers.SquadOf(i);
                if ((uint)s >= (uint)_shape.Length || _shape[s] == FormationShape.None || _soldiers.IsDead(i))
                {
                    _catchingUp[i] = false;
                    continue;
                }
                if (_leader[s] < 0)
                {
                    _leader[s] = i;
                    _members[s] = 0;
                    _slowest[s] = Fix.MaxValue;
                }
                _rank[i] = _members[s]++;
                _slowest[s] = Fix.Min(_slowest[s], _movement.SpeedOf(i, _movement.GaitOf(_leader[s])));
            }
            for (int i = 0; i < count; i++)
            {
                int s = _soldiers.SquadOf(i);
                if ((uint)s < (uint)_shape.Length && _leader[s] == i)
                {
                    _heading[s] = Heading(i, _heading[s]);
                    _effective[s] = Narrow(_soldiers.PositionOf(i), _heading[s]) ? FormationShape.Column : _shape[s];
                }
            }
            for (int i = 0; i < count; i++)
            {
                int s = _soldiers.SquadOf(i);
                if ((uint)s < (uint)_shape.Length && _shape[s] != FormationShape.None && !_soldiers.IsDead(i) && _leader[s] != i)
                {
                    Follow(i, s);
                }
            }
            for (int i = 0; i < count; i++)
            {
                int s = _soldiers.SquadOf(i);
                if ((uint)s < (uint)_shape.Length && _leader[s] == i)
                {
                    _movement.SetSpeedLimit(i, _waiting[s] ? Fix.Zero : _slowest[s] * _rules.LeaderSpeedFraction);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            for (int s = 0; s < _shape.Length; s++)
            {
                if (_shape[s] != FormationShape.None)
                {
                    hasher.Write(s);
                    hasher.Write((int)_shape[s]);
                    hasher.Write(_heading[s].X.Raw);
                    hasher.Write(_heading[s].Y.Raw);
                }
            }
            for (int i = 0; i < _soldiers.Count; i++)
            {
                hasher.Write(_catchingUp[i]);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            writer.WriteInt32(_shape.Length);
            for (int s = 0; s < _shape.Length; s++)
            {
                writer.WriteByte((byte)_shape[s]);
                writer.WriteFix(_heading[s].X);
                writer.WriteFix(_heading[s].Y);
            }
            writer.WriteInt32(_soldiers.Count);
            for (int i = 0; i < _soldiers.Count; i++)
            {
                writer.WriteBool(_catchingUp[i]);
            }
        }

        public void Load(SnapshotReader reader)
        {
            if (reader.ReadInt32() != _shape.Length)
            {
                throw new InvalidDataException("formations : nombre d'escouades différent");
            }
            for (int s = 0; s < _shape.Length; s++)
            {
                byte shape = reader.ReadByte();
                if (shape > (byte)FormationShape.Dispersed)
                {
                    throw new InvalidDataException($"formations : forme {shape} inconnue");
                }
                _shape[s] = (FormationShape)shape;
                _effective[s] = _shape[s];
                _heading[s] = new FVec2(reader.ReadFix(), reader.ReadFix());
            }
            if (reader.ReadInt32() != _soldiers.Count)
            {
                throw new InvalidDataException("formations : nombre de soldats différent");
            }
            for (int i = 0; i < _soldiers.Count; i++)
            {
                _catchingUp[i] = reader.ReadBool();
            }
        }

        private void Follow(int i, int s)
        {
            int leader = _leader[s];
            FVec2 origin = _soldiers.PositionOf(leader);
            FVec2 slot = World(origin, _heading[s], SlotOffset(_effective[s], _rank[i], _rules.Spacing(_effective[s])));
            if (!_movement.IsPassable(slot))
            {
                slot = World(origin, _heading[s], SlotOffset(FormationShape.Column, _rank[i], _rules.Spacing(FormationShape.Column)));
                if (!_movement.IsPassable(slot))
                {
                    slot = origin;
                }
            }
            _slot[i] = slot;
            _movement.SetSpeedLimit(i, Fix.MaxValue);
            FVec2 position = _soldiers.PositionOf(i);
            Fix distance = FVec2.DistanceSquared(position, slot);
            Gait gait = distance > _runSquared ? Gait.Run : _movement.GaitOf(leader);
            if (distance > _cohesionSquared)
            {
                _waiting[s] = true;
            }
            if (_catchingUp[i])
            {
                if (_navigator.HasGoal(i) && (distance > _rejoinSquared || !Clear(position, slot)))
                {
                    return;
                }
                _catchingUp[i] = false;
                _navigator.Cancel(i);
            }
            // Cible en ligne droite : l'emplacement, sinon celui de la colonne, sinon le chef ; sans passage droit (eau, mur
            // entre les deux) ou au-delà de la cohésion, le soldat rejoint par un chemin.
            FVec2 target = slot;
            if (!Clear(position, target))
            {
                target = World(origin, _heading[s], SlotOffset(FormationShape.Column, _rank[i], _rules.Spacing(FormationShape.Column)));
                if (!_movement.IsPassable(target) || !Clear(position, target))
                {
                    target = origin;
                }
            }
            // T-S3-08 : un pas droit refusé par le terrain depuis le seuil de déblocage (soldat poussé contre un obstacle,
            // que le sondage tous les demi-mètres ne voit pas) fait aussi rejoindre par un chemin.
            bool blocked = !Clear(position, target) || (_navigator != null && _movement.BlockedTicksOf(i) >= _navigator.StuckTicks);
            if ((distance > _cohesionSquared || blocked) && _navigator != null)
            {
                _catchingUp[i] = true;
                _navigator.RequestMove(i, slot, gait);
                return;
            }
            if (!_movement.HasDestination(i) || _movement.DestinationOf(i) != target || _movement.GaitOf(i) != gait)
            {
                _movement.SetDestination(i, target, gait);
            }
        }

        /// <summary>
        /// Vrai si le segment de <paramref name="a"/> à <paramref name="b"/> ne traverse que des cellules franchissables
        /// (sondé tous les demi-mètres).
        /// </summary>
        private bool Clear(FVec2 a, FVec2 b)
        {
            FVec2 d = b - a;
            int n = ((int)Fix.Max(Fix.Abs(d.X), Fix.Abs(d.Y)) * 2) + 1;
            for (int k = 1; k <= n; k++)
            {
                if (!_movement.IsPassable(a + (d * Fix.FromRatio(k, n))))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Sens de marche du chef : vers sa destination, sinon le sens précédent.</summary>
        private FVec2 Heading(int leader, FVec2 previous)
        {
            if (!_movement.HasDestination(leader))
            {
                return previous;
            }
            FVec2 toGoal = _movement.DestinationOf(leader) - _soldiers.PositionOf(leader);
            return toGoal.LengthSquared < Fix.FromRatio(1, 100) ? previous : toGoal.Normalized();
        }

        /// <summary>Passage plus étroit que la règle, en travers de la marche, au chef ou à la distance de sondage devant lui.</summary>
        private bool Narrow(FVec2 position, FVec2 heading)
        {
            return NarrowAt(position, heading) || NarrowAt(position + (heading * (Fix)_rules.Lookahead), heading);
        }

        private bool NarrowAt(FVec2 position, FVec2 heading)
        {
            if (!_movement.IsPassable(position))
            {
                return false;
            }
            var across = new FVec2(heading.Y, -heading.X);
            int width = 1, limit = _rules.NarrowPassageWidth;
            for (int k = 1; k < limit && _movement.IsPassable(position + (across * (Fix)k)); k++)
            {
                width++;
            }
            for (int k = 1; k < limit && width < limit && _movement.IsPassable(position - (across * (Fix)k)); k++)
            {
                width++;
            }
            return width < limit;
        }

        private static FVec2 World(FVec2 origin, FVec2 heading, FVec2 offset) =>
            origin + new FVec2(heading.Y, -heading.X) * offset.X + heading * offset.Y;

        private int FindLeader(int squad)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_soldiers.SquadOf(i) == squad && !_soldiers.IsDead(i))
                {
                    return i;
                }
            }
            return -1;
        }

        private int CheckSquad(int squad)
        {
            if ((uint)squad >= (uint)_shape.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(squad), squad, "escouade hors capacité");
            }
            return squad;
        }

        private int CheckSoldier(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, "soldat absent");
            }
            return soldier;
        }
    }
}
