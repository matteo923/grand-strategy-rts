using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Navigation;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Formations d'escouade (T-S3-04). Une formation est une liste ordonnée de soldats : le chef est le premier membre
    /// vivant, les autres prennent les rangs 1, 2… dans l'ordre de la liste (un mort libère son rang, les suivants
    /// remontent). Les emplacements sont calculés autour du chef, dans son repère (avant = son orientation, gauche = un
    /// quart de tour), avec l'espacement de <see cref="FormationRules"/> ; ils sont resserrés d'un même facteur pour tenir
    /// à <see cref="FormationRules.MaxCohesion"/> du chef, et ramenés vers le chef s'ils tombent sur une cellule
    /// infranchissable.
    /// <para>
    /// Ordre d'un tick, fixe : <c>Navigator.Step</c> (le chef suit son chemin), puis <see cref="Step"/>, puis
    /// <c>SoldierMovement.Step</c>. <see cref="Step"/> traite les formations par numéro croissant : 1) colonne imposée si un
    /// passage est étroit sous le chef, jusqu'à <see cref="FormationRules.NarrowLookAhead"/> m devant lui ou sous un membre
    /// (la colonne tient jusqu'à ce que le dernier soit sorti du pont) ; 2) chef réglé sur le membre le plus lent (facteur
    /// de vitesse), ou arrêté si un membre est à plus de la cohésion ; 3) chaque membre reçoit son emplacement pour
    /// destination, au pas de course s'il en est à plus de <see cref="FormationRules.CatchUpRun"/>. Les membres vont en
    /// ligne droite : seul le chef a un chemin. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class Formations
    {
        private const int NoFormation = -1;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly NavGrid _grid;
        private readonly MovementRules _movementRules;
        private readonly FormationRules _rules;
        private readonly FormationKind[] _kind;
        private readonly FormationKind[] _effective;
        private readonly bool[] _holding;
        private readonly int[] _start;
        private readonly int[] _size;
        private readonly int[] _members;
        private readonly int[] _formationOf;
        private int _used;

        public Formations(Soldiers soldiers, SoldierMovement movement, NavGrid grid, MovementRules movementRules,
            FormationRules rules, int capacity)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _movementRules = movementRules ?? throw new ArgumentNullException(nameof(movementRules));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "capacité non positive");
            }
            _kind = new FormationKind[capacity];
            _effective = new FormationKind[capacity];
            _holding = new bool[capacity];
            _start = new int[capacity];
            _size = new int[capacity];
            _members = new int[soldiers.Capacity];
            _formationOf = new int[soldiers.Capacity];
            _formationOf.AsSpan().Fill(NoFormation);
        }

        public int Count { get; private set; }

        public int Capacity => _kind.Length;

        /// <summary>Formation choisie (par l'ordre du joueur).</summary>
        public FormationKind KindOf(int formation) => _kind[Check(formation)];

        /// <summary>Formation appliquée au dernier <see cref="Step"/> : la colonne dans un passage étroit, sinon le choix.</summary>
        public FormationKind EffectiveKindOf(int formation) => _effective[Check(formation)];

        /// <summary>Vrai si, au dernier <see cref="Step"/>, le chef attendait un membre trop éloigné.</summary>
        public bool IsHolding(int formation) => _holding[Check(formation)];

        /// <summary>Formation du soldat, ou -1.</summary>
        public int FormationOf(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return _formationOf[soldier];
        }

        /// <summary>Chef : premier membre vivant, ou -1 si tous sont morts.</summary>
        public int LeaderOf(int formation)
        {
            ReadOnlySpan<int> members = Members(Check(formation));
            for (int i = 0; i < members.Length; i++)
            {
                if (!_soldiers.IsDead(members[i]))
                {
                    return members[i];
                }
            }
            return -1;
        }

        /// <summary>Nombre de membres vivants, chef compris.</summary>
        public int MemberCount(int formation)
        {
            ReadOnlySpan<int> members = Members(Check(formation));
            int alive = 0;
            for (int i = 0; i < members.Length; i++)
            {
                alive += _soldiers.IsDead(members[i]) ? 0 : 1;
            }
            return alive;
        }

        /// <summary>
        /// Crée une formation ; <paramref name="members"/> dans l'ordre des rangs, le chef désigné en premier. Un soldat
        /// appartient à une seule formation, pour toute la bataille.
        /// </summary>
        public int Create(ReadOnlySpan<int> members, FormationKind kind)
        {
            CheckKind(kind);
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"plus de place pour une formation ({Capacity})");
            }
            if (members.Length == 0)
            {
                throw new ArgumentException("formation sans membre", nameof(members));
            }
            for (int i = 0; i < members.Length; i++)
            {
                int s = members[i];
                if (FormationOf(s) != NoFormation || members.Slice(0, i).IndexOf(s) >= 0)
                {
                    throw new ArgumentException($"soldat {s} déjà en formation", nameof(members));
                }
            }
            int f = Count++;
            _kind[f] = kind;
            _effective[f] = kind;
            _holding[f] = false;
            _start[f] = _used;
            _size[f] = members.Length;
            for (int i = 0; i < members.Length; i++)
            {
                _members[_used++] = members[i];
                _formationOf[members[i]] = f;
            }
            return f;
        }

        /// <summary>Change la formation choisie ; prise en compte au prochain <see cref="Step"/>.</summary>
        public void SetKind(int formation, FormationKind kind)
        {
            CheckKind(kind);
            _kind[Check(formation)] = kind;
        }

        /// <summary>
        /// Emplacement du rang <paramref name="rank"/> (0 : le chef, sa position ; puis les membres vivants dans l'ordre), dans
        /// la formation appliquée au dernier <see cref="Step"/>.
        /// </summary>
        public FVec2 SlotOf(int formation, int rank)
        {
            Frame frame = FrameOf(Check(formation));
            if (frame.Leader < 0 || (uint)rank > (uint)frame.Members)
            {
                throw new ArgumentOutOfRangeException(nameof(rank), rank, $"rang inconnu ({frame.Members} membres derrière le chef)");
            }
            return Slot(frame, rank);
        }

        /// <summary>Un tick de toutes les formations (ordre documenté sur la classe).</summary>
        public void Step()
        {
            for (int f = 0; f < Count; f++)
            {
                int leader = LeaderOf(f);
                _holding[f] = false;
                if (leader < 0)
                {
                    continue;
                }
                _effective[f] = Narrow(f, leader) ? FormationKind.Column : _kind[f];
                Frame frame = FrameOf(f);
                Gait gait = _movement.GaitOf(leader);
                Fix slowest = Intrinsic(leader, gait);
                Fix leaderSpeed = slowest;
                Fix cohesion = _rules.MaxCohesion;
                ReadOnlySpan<int> members = Members(f);
                for (int i = 0; i < members.Length; i++)
                {
                    int s = members[i];
                    if (s == leader || _soldiers.IsDead(s))
                    {
                        continue;
                    }
                    slowest = Fix.Min(slowest, Intrinsic(s, gait));
                    _holding[f] |= (_soldiers.PositionOf(s) - frame.Origin).LengthSquared > cohesion * cohesion;
                }
                Fix factor = _holding[f] ? Fix.Zero : leaderSpeed > Fix.Zero ? Fix.Min(Fix.One, slowest / leaderSpeed) : Fix.One;
                _movement.SetSpeedFactor(leader, factor);
                Fix catchUp = _rules.CatchUpRun;
                int rank = 0;
                for (int i = 0; i < members.Length; i++)
                {
                    int s = members[i];
                    if (s == leader || _soldiers.IsDead(s))
                    {
                        continue;
                    }
                    FVec2 slot = Slot(frame, ++rank);
                    FVec2 position = _soldiers.PositionOf(s);
                    _movement.SetSpeedFactor(s, Fix.One);
                    if (position == slot)
                    {
                        continue;
                    }
                    Gait g = (slot - position).LengthSquared > catchUp * catchUp ? Gait.Run : gait;
                    if (!_movement.HasDestination(s) || _movement.DestinationOf(s) != slot || _movement.GaitOf(s) != g)
                    {
                        _movement.SetDestination(s, slot, g);
                    }
                }
            }
        }

        /// <summary>Écrit les formations (choix, formation appliquée, attente, membres) dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int f = 0; f < Count; f++)
            {
                hasher.Write((byte)_kind[f]);
                hasher.Write((byte)_effective[f]);
                hasher.Write(_holding[f]);
                ReadOnlySpan<int> members = Members(f);
                hasher.Write(members.Length);
                for (int i = 0; i < members.Length; i++)
                {
                    hasher.Write(members[i]);
                }
            }
        }

        /// <summary>Écrit l'état dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(Count);
            for (int f = 0; f < Count; f++)
            {
                writer.WriteByte((byte)_kind[f]);
                writer.WriteByte((byte)_effective[f]);
                writer.WriteBool(_holding[f]);
                ReadOnlySpan<int> members = Members(f);
                writer.WriteCount(members.Length);
                for (int i = 0; i < members.Length; i++)
                {
                    writer.WriteInt32(members[i]);
                }
            }
        }

        /// <summary>
        /// Relit ce qu'a écrit <see cref="Save"/> dans un système vide, construit sur les soldats déjà chargés ; tout
        /// invariant violé : <see cref="InvalidDataException"/>, état inchangé.
        /// </summary>
        public void Load(SnapshotReader reader)
        {
            if (Count != 0)
            {
                throw new InvalidOperationException("chargement dans des formations déjà créées");
            }
            int count = reader.ReadCount(1 + 1 + 1 + 4);
            if (count > Capacity)
            {
                throw new InvalidDataException($"formations : {count} pour une capacité de {Capacity}");
            }
            var kind = new FormationKind[count];
            var effective = new FormationKind[count];
            var holding = new bool[count];
            var size = new int[count];
            var members = new int[_members.Length];
            var formationOf = new int[_formationOf.Length];
            formationOf.AsSpan().Fill(NoFormation);
            int used = 0;
            for (int f = 0; f < count; f++)
            {
                kind[f] = (FormationKind)reader.ReadByte();
                effective[f] = (FormationKind)reader.ReadByte();
                holding[f] = reader.ReadBool();
                size[f] = reader.ReadCount(4);
                if (kind[f] > FormationKind.Dispersed || effective[f] > FormationKind.Dispersed || size[f] == 0
                    || size[f] > members.Length - used)
                {
                    throw new InvalidDataException($"formations : enregistrement {f} invalide");
                }
                for (int i = 0; i < size[f]; i++)
                {
                    int s = reader.ReadInt32();
                    if ((uint)s >= (uint)_soldiers.Count || formationOf[s] != NoFormation)
                    {
                        throw new InvalidDataException($"formations : soldat {s} inconnu ou en double (formation {f})");
                    }
                    formationOf[s] = f;
                    members[used++] = s;
                }
            }
            kind.CopyTo(_kind, 0);
            effective.CopyTo(_effective, 0);
            holding.CopyTo(_holding, 0);
            int start = 0;
            for (int f = 0; f < count; f++)
            {
                _start[f] = start;
                _size[f] = size[f];
                start += size[f];
            }
            members.CopyTo(_members, 0);
            formationOf.CopyTo(_formationOf, 0);
            _used = used;
            Count = count;
        }

        /// <summary>Repère d'une formation : chef, orientation, formation appliquée, espacement resserré, rangs vivants.</summary>
        private readonly struct Frame
        {
            public Frame(int leader, FVec2 origin, FVec2 forward, FormationKind kind, Fix spacing, int members)
            {
                Leader = leader;
                Origin = origin;
                Forward = forward;
                Kind = kind;
                Spacing = spacing;
                Members = members;
            }

            public int Leader { get; }

            public FVec2 Origin { get; }

            public FVec2 Forward { get; }

            public FormationKind Kind { get; }

            public Fix Spacing { get; }

            public int Members { get; }
        }

        private Frame FrameOf(int f)
        {
            int leader = LeaderOf(f);
            if (leader < 0)
            {
                return new Frame(-1, FVec2.Zero, FVec2.Zero, _effective[f], Fix.Zero, 0);
            }
            int behind = MemberCount(f) - 1;
            FormationKind kind = _effective[f];
            Fix spacing = _rules.Spacing(kind);
            if (behind > 0)
            {
                // Le dernier rang est le plus éloigné du chef dans toutes les formations : il fixe le resserrement.
                Fix far = Offset(kind, behind, spacing).Length;
                if (far > _rules.MaxCohesion)
                {
                    spacing = spacing * _rules.MaxCohesion / far;
                }
            }
            Fix facing = _soldiers.FacingOf(leader);
            return new Frame(leader, _soldiers.PositionOf(leader), new FVec2(FixMath.Cos(facing), FixMath.Sin(facing)), kind,
                spacing, behind);
        }

        /// <summary>Emplacement du rang : décalage tourné dans le repère du chef, ramené vers le chef s'il est infranchissable.</summary>
        private FVec2 Slot(in Frame frame, int rank)
        {
            if (rank == 0)
            {
                return frame.Origin;
            }
            FVec2 local = Offset(frame.Kind, rank, frame.Spacing);
            FVec2 f = frame.Forward;
            var left = new FVec2(-f.Y, f.X);
            FVec2 slot = frame.Origin + (f * local.X) + (left * local.Y);
            if (Passable(slot))
            {
                return slot;
            }
            FVec2 back = frame.Origin - slot;
            int steps = (int)Fix.Ceiling(back.Length);
            for (int i = 1; i < steps; i++)
            {
                FVec2 p = slot + (back * ((Fix)i / (Fix)steps));
                if (Passable(p))
                {
                    return p;
                }
            }
            return frame.Origin;
        }

        /// <summary>
        /// Décalage du rang <paramref name="rank"/> (≥ 1) dans le repère du chef : X vers l'avant, Y vers la gauche. Rang
        /// impair à gauche, pair à droite, pour la ligne, le coin et la dispersion (r = ⌈rang / 2⌉ de chaque côté).
        /// </summary>
        private static FVec2 Offset(FormationKind kind, int rank, Fix spacing)
        {
            int r = (rank + 1) / 2;
            Fix side = (rank & 1) == 1 ? (Fix)r * spacing : -((Fix)r * spacing);
            Fix k = (Fix)rank * spacing;
            switch (kind)
            {
                case FormationKind.Line:
                    return new FVec2(Fix.Zero, side);
                case FormationKind.Column:
                    return new FVec2(-k, Fix.Zero);
                case FormationKind.Wedge:
                    return new FVec2(-((Fix)r * spacing), side);
                case FormationKind.Echelon:
                    return new FVec2(-k, -k);
                default:
                    return new FVec2((r & 1) == 1 ? -(spacing / (Fix)2) : Fix.Zero, side); // dispersion : rangs décalés
            }
        }

        /// <summary>
        /// Passage étroit : largeur franchissable, perpendiculaire à l'orientation du chef, d'au plus
        /// <see cref="FormationRules.NarrowMaxWidth"/> cellules, sous le chef, devant lui ou sous un membre vivant.
        /// </summary>
        private bool Narrow(int f, int leader)
        {
            Fix facing = _soldiers.FacingOf(leader);
            var forward = new FVec2(FixMath.Cos(facing), FixMath.Sin(facing));
            var left = new FVec2(-forward.Y, forward.X);
            FVec2 origin = _soldiers.PositionOf(leader);
            for (int d = 0; d <= _rules.NarrowLookAhead; d++)
            {
                if (NarrowAt(origin + (forward * (Fix)d), left))
                {
                    return true;
                }
            }
            ReadOnlySpan<int> members = Members(f);
            for (int i = 0; i < members.Length; i++)
            {
                if (members[i] != leader && !_soldiers.IsDead(members[i]) && NarrowAt(_soldiers.PositionOf(members[i]), left))
                {
                    return true;
                }
            }
            return false;
        }

        private bool NarrowAt(FVec2 p, FVec2 left)
        {
            if (!Passable(p))
            {
                return false;
            }
            int max = _rules.NarrowMaxWidth;
            int width = 1;
            for (int side = -1; side <= 1; side += 2)
            {
                FVec2 dir = side < 0 ? -left : left;
                for (int i = 1; i <= max && width <= max && Passable(p + (dir * (Fix)i)); i++)
                {
                    width++;
                }
            }
            return width <= max;
        }

        /// <summary>Vitesse propre (m/s, terrain exclu, commun à toute la formation) : posture, allure, rôle lourd.</summary>
        private Fix Intrinsic(int soldier, Gait gait)
        {
            Fix speed = _movementRules.BaseSpeed(_soldiers.PostureOf(soldier), gait);
            return _movementRules.IsHeavy(_soldiers.RoleOf(soldier)) ? speed * _movementRules.HeavyRoleMultiplier : speed;
        }

        private bool Passable(FVec2 p)
        {
            if (p.X < Fix.Zero || p.Y < Fix.Zero || p.X >= (Fix)_grid.Width || p.Y >= (Fix)_grid.Height)
            {
                return false;
            }
            return _grid.WeightAt(((int)p.Y * _grid.Width) + (int)p.X) > 0;
        }

        private ReadOnlySpan<int> Members(int f) => new ReadOnlySpan<int>(_members, _start[f], _size[f]);

        private static void CheckKind(FormationKind kind)
        {
            if (kind > FormationKind.Dispersed)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "formation inconnue");
            }
        }

        private int Check(int formation)
        {
            if ((uint)formation >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(formation), formation, $"formation inconnue ({Count} créées)");
            }
            return formation;
        }
    }
}
