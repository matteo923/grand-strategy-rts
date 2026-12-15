using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Mouvement des soldats (T-S3-02) : chaque soldat a au plus une destination et une allure ; <see cref="Step"/> le
    /// fait avancer en ligne droite vers elle (le chemin viendra de la navigation, T-S3-03), puis écarte les soldats qui se
    /// chevauchent (pas d'évitement). Vitesses et multiplicateurs : <see cref="MovementRules"/>, lus à la cellule de départ
    /// du pas (sol, masque des bois denses, pente des calques dérivés, rôle). Une cellule infranchissable (sol de
    /// multiplicateur nul, obstacle au passage, hors carte) n'est jamais entrée : le soldat attend devant ; chaque tick de pas
    /// refusé compte (<see cref="BlockedTicksOf"/>, T-S3-08), et la navigation s'en sert pour débloquer le soldat.
    /// <para>
    /// Ordre d'un tick, fixe : 1) avance de chaque soldat vivant, par indice croissant (indépendants ; un soldat à l'état
    /// <see cref="SoldierState.Wounded"/>, blessé grave ou évacué, T-S4-06, n'avance pas et garde sa destination) ; 2) séparation :
    /// poussées de toutes les paires sommées (Jacobi, sommes de <c>Fix</c> exactes, donc indépendantes de l'ordre), puis
    /// appliquées si la cellule d'arrivée est franchissable. Les morts, et les soldats posés hors de la carte, ne bougent pas
    /// et ne repoussent personne.
    /// Aucune allocation par tick (seaux de séparation préalloués, listes chaînées dans des tableaux).
    /// </para>
    /// </summary>
    public sealed class SoldierMovement
    {
        /// <summary>Cadence de la simulation tactique (chapitre 3) : les vitesses en m/s sont divisées par ce nombre.</summary>
        public const int TicksPerSecond = 20;

        /// <summary>Taille d'un enregistrement dans un snapshot, en octets (borne de <see cref="SnapshotReader.ReadCount"/>).</summary>
        private const int RecordSize = 1 + 16 + 1 + 4;

        /// <summary>Plafond du compteur de blocage (aucun débordement, même pour un soldat coincé des heures).</summary>
        private const int MaxBlockedTicks = 65535;

        private readonly Soldiers _soldiers;
        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly MovementRules _rules;
        private readonly byte[] _denseWoods;
        private readonly bool[] _hasDestination;
        private readonly FVec2[] _destination;
        private readonly Gait[] _gait;
        private readonly Fix[] _groundMultiplier;
        private readonly Fix _diameter;
        private readonly Fix _diameterSquared;
        private readonly Fix _halfPush;
        private readonly Fix _sidestep;
        private readonly int _bucketSize;
        private readonly int _bucketsX;
        private readonly int[] _head;
        private readonly int[] _next;
        private readonly int[] _bucketOf;
        private readonly FVec2[] _push;
        private readonly Fix[] _speedLimit;
        private readonly int[] _blocked;
        private readonly bool[] _direct;
        private readonly FVec2[] _directMove;
        private readonly Gait[] _directGait;

        /// <param name="denseWoods">Masque des bois denses (non nul : bois), une valeur par cellule, ou vide.</param>
        public SoldierMovement(Soldiers soldiers, TacticalMap map, DerivedLayers layers, ReadOnlySpan<byte> denseWoods,
            MovementRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (denseWoods.Length != 0 && denseWoods.Length != map.CellCount)
            {
                throw new ArgumentException($"masque des bois : {denseWoods.Length} valeurs pour {map.CellCount} cellules", nameof(denseWoods));
            }
            _denseWoods = denseWoods.ToArray();
            int capacity = soldiers.Capacity;
            _hasDestination = new bool[capacity];
            _destination = new FVec2[capacity];
            _gait = new Gait[capacity];
            _groundMultiplier = new Fix[(int)GroundType.Cobblestone + 1];
            for (int g = 0; g < _groundMultiplier.Length; g++)
            {
                _groundMultiplier[g] = rules.GroundMultiplier((GroundType)g);
            }
            _diameter = rules.SeparationRadius + rules.SeparationRadius;
            _diameterSquared = _diameter * _diameter;
            _halfPush = rules.SeparationPushFraction / (Fix)2;
            _sidestep = rules.SeparationSidestepFraction;
            _bucketSize = (int)Fix.Ceiling(_diameter);
            _bucketsX = (map.Width + _bucketSize - 1) / _bucketSize;
            int bucketsY = (map.Height + _bucketSize - 1) / _bucketSize;
            _head = new int[_bucketsX * bucketsY];
            _head.AsSpan().Fill(-1);
            _next = new int[capacity];
            _bucketOf = new int[capacity];
            _push = new FVec2[capacity];
            _speedLimit = new Fix[capacity];
            _speedLimit.AsSpan().Fill(Fix.MaxValue);
            _blocked = new int[capacity];
            _direct = new bool[capacity];
            _directMove = new FVec2[capacity];
            _directGait = new Gait[capacity];
        }

        /// <summary>
        /// Déplacement direct (T-S6-01, contrôle du joueur) : à chaque <see cref="Step"/>, le soldat avance de
        /// <paramref name="move"/> (longueur au plus 1) × son pas à l'allure <paramref name="gait"/>, sans plafond de formation,
        /// sans toucher à sa destination ni à son orientation (le lacet du joueur). État dérivé, reposé à chaque tick par
        /// <see cref="DirectControl.Push"/> : ni hash ni snapshot.
        /// </summary>
        public void SetDirect(int soldier, FVec2 move, Gait gait)
        {
            _direct[Check(soldier)] = true;
            _directMove[soldier] = move;
            _directGait[soldier] = gait;
        }

        public void ClearDirect(int soldier) => _direct[Check(soldier)] = false;

        /// <summary>Vrai si le soldat est en déplacement direct (contrôlé par un joueur).</summary>
        public bool IsDirect(int soldier) => _direct[Check(soldier)];

        /// <summary>
        /// Plafond de vitesse du soldat, en m par tick (T-S3-04 : chef d'une formation réglé sur le plus lent, 0 = il attend) ;
        /// <see cref="Fix.MaxValue"/> = aucun. État dérivé, reposé à chaque tick par son propriétaire : ni hash ni snapshot.
        /// </summary>
        public void SetSpeedLimit(int soldier, Fix metersPerTick) => _speedLimit[Check(soldier)] = metersPerTick;

        /// <summary>Pas du soldat à l'allure <paramref name="gait"/> depuis sa position, en m par tick, sans plafond.</summary>
        public Fix SpeedOf(int soldier, Gait gait)
        {
            FVec2 position = _soldiers.PositionOf(Check(soldier));
            return InMap(position)
                ? _rules.BaseSpeed(_soldiers.PostureOf(soldier), gait) * Multiplier(position, _soldiers.RoleOf(soldier)) / (Fix)TicksPerSecond
                : Fix.Zero;
        }

        public bool HasDestination(int soldier) => _hasDestination[Check(soldier)];

        /// <summary>
        /// Ticks consécutifs où le pas du soldat vers sa destination a été refusé par le terrain (T-S3-08) ; remis à zéro par
        /// un pas accepté, l'arrivée ou <see cref="Stop"/>, pas par une nouvelle destination. Un plafond de vitesse nul (chef
        /// qui attend) ne compte pas : aucun pas n'est refusé.
        /// </summary>
        public int BlockedTicksOf(int soldier) => _blocked[Check(soldier)];

        public FVec2 DestinationOf(int soldier) => _destination[Check(soldier)];

        public Gait GaitOf(int soldier) => _direct[Check(soldier)] ? _directGait[soldier] : _gait[soldier];

        /// <summary>Donne au soldat une destination dans la carte et une allure ; prise en compte au prochain <see cref="Step"/>.</summary>
        public void SetDestination(int soldier, FVec2 destination, Gait gait)
        {
            Check(soldier);
            if ((byte)gait > (byte)Gait.Run)
            {
                throw new ArgumentOutOfRangeException(nameof(gait), gait, "allure inconnue");
            }
            if (!InMap(destination))
            {
                throw new ArgumentOutOfRangeException(nameof(destination), destination, "destination hors de la carte");
            }
            if ((uint)_soldiers.RoleOf(soldier) >= (uint)_rules.RoleCount)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"rôle {_soldiers.RoleOf(soldier)} inconnu des règles");
            }
            _hasDestination[soldier] = true;
            _destination[soldier] = destination;
            _gait[soldier] = gait;
        }

        /// <summary>Retire la destination : le soldat s'arrête au prochain <see cref="Step"/>.</summary>
        public void Stop(int soldier)
        {
            _hasDestination[Check(soldier)] = false;
            _blocked[soldier] = 0;
        }

        /// <summary>Un tick : avance puis séparation (ordre documenté sur la classe).</summary>
        public void Step()
        {
            int count = _soldiers.Count;
            Span<FVec2> positions = _soldiers.Positions;
            Span<FVec2> velocities = _soldiers.Velocities;
            Fix ticks = (Fix)TicksPerSecond;
            for (int i = 0; i < count; i++)
            {
                SoldierState state = _soldiers.StateOf(i);
                if (state == SoldierState.Dead)
                {
                    continue;
                }
                velocities[i] = FVec2.Zero;
                FVec2 position = positions[i];
                if (_direct[i])
                {
                    StepDirect(i, position, state, positions, velocities);
                    continue;
                }
                if (!_hasDestination[i] || !InMap(position) || state == SoldierState.Wounded)
                {
                    _blocked[i] = 0;
                    continue;
                }
                FVec2 toGoal = _destination[i] - position;
                Fix step = Fix.Min(_rules.BaseSpeed(_soldiers.PostureOf(i), _gait[i]) * Multiplier(position, _soldiers.RoleOf(i)) / ticks,
                    _speedLimit[i]);
                bool arrives = toGoal.LengthSquared <= step * step;
                FVec2 next = arrives ? _destination[i] : position + (toGoal * (step / toGoal.Length));
                bool movable = state == SoldierState.Idle || state == SoldierState.Moving;
                if (Passable(next))
                {
                    _blocked[i] = 0;
                }
                else
                {
                    _blocked[i] = Math.Min(_blocked[i] + 1, MaxBlockedTicks);
                    if (movable)
                    {
                        _soldiers.SetState(i, SoldierState.Moving);
                    }
                    continue;
                }
                positions[i] = next;
                velocities[i] = next - position;
                if (toGoal != FVec2.Zero)
                {
                    _soldiers.SetFacing(i, Angle(toGoal));
                }
                if (arrives)
                {
                    _hasDestination[i] = false;
                }
                if (movable)
                {
                    _soldiers.SetState(i, arrives ? SoldierState.Idle : SoldierState.Moving);
                }
            }
            Separate(count, positions, velocities);
        }

        /// <summary>Pas direct (T-S6-01) : vecteur × pas de l'allure, refusé devant une cellule infranchissable ; destination gardée.</summary>
        private void StepDirect(int i, FVec2 position, SoldierState state, Span<FVec2> positions, Span<FVec2> velocities)
        {
            _blocked[i] = 0;
            bool movable = state == SoldierState.Idle || state == SoldierState.Moving;
            FVec2 next = position;
            if (InMap(position) && state != SoldierState.Wounded && _directMove[i] != FVec2.Zero)
            {
                Fix step = _rules.BaseSpeed(_soldiers.PostureOf(i), _directGait[i]) * Multiplier(position, _soldiers.RoleOf(i))
                    / (Fix)TicksPerSecond;
                FVec2 candidate = position + (_directMove[i] * step);
                if (Passable(candidate))
                {
                    next = candidate;
                }
            }
            positions[i] = next;
            velocities[i] = next - position;
            if (movable)
            {
                _soldiers.SetState(i, next != position ? SoldierState.Moving : SoldierState.Idle);
            }
        }

        /// <summary>Écrit destinations et allures des <see cref="Soldiers.Count"/> soldats dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            int count = _soldiers.Count;
            hasher.Write(count);
            for (int i = 0; i < count; i++)
            {
                hasher.Write(_hasDestination[i]);
                hasher.Write(_destination[i].X);
                hasher.Write(_destination[i].Y);
                hasher.Write((byte)_gait[i]);
                hasher.Write(_blocked[i]);
            }
        }

        /// <summary>Écrit l'état dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            int count = _soldiers.Count;
            writer.WriteCount(count);
            for (int i = 0; i < count; i++)
            {
                writer.WriteBool(_hasDestination[i]);
                writer.WriteFix(_destination[i].X);
                writer.WriteFix(_destination[i].Y);
                writer.WriteByte((byte)_gait[i]);
                writer.WriteInt32(_blocked[i]);
            }
        }

        /// <summary>
        /// Relit ce qu'a écrit <see cref="Save"/> dans ce système, construit sur les soldats déjà chargés (même nombre) ;
        /// tout invariant violé : <see cref="InvalidDataException"/>, état inchangé.
        /// </summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count != _soldiers.Count)
            {
                throw new InvalidDataException($"mouvement : {count} soldats pour {_soldiers.Count} chargés");
            }
            var has = new bool[count];
            var destination = new FVec2[count];
            var gait = new Gait[count];
            var blocked = new int[count];
            for (int i = 0; i < count; i++)
            {
                has[i] = reader.ReadBool();
                destination[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                gait[i] = (Gait)reader.ReadByte();
                blocked[i] = reader.ReadInt32();
                if ((byte)gait[i] > (byte)Gait.Run || (has[i] && !InMap(destination[i])) || blocked[i] < 0 || blocked[i] > MaxBlockedTicks)
                {
                    throw new InvalidDataException($"mouvement : enregistrement {i} invalide");
                }
            }
            has.CopyTo(_hasDestination, 0);
            destination.CopyTo(_destination, 0);
            gait.CopyTo(_gait, 0);
            blocked.CopyTo(_blocked, 0);
        }

        private void Separate(int count, Span<FVec2> positions, Span<FVec2> velocities)
        {
            for (int i = 0; i < count; i++)
            {
                _push[i] = FVec2.Zero;
                if (_soldiers.StateOf(i) == SoldierState.Dead || !InMap(positions[i]))
                {
                    _bucketOf[i] = -1;
                    continue;
                }
                int b = BucketOf(positions[i]);
                _bucketOf[i] = b;
                _next[i] = _head[b];
                _head[b] = i;
            }
            int bucketsY = _head.Length / _bucketsX;
            for (int i = 0; i < count; i++)
            {
                int b = _bucketOf[i];
                if (b < 0)
                {
                    continue;
                }
                int bx = b % _bucketsX;
                int by = b / _bucketsX;
                for (int y = Math.Max(by - 1, 0); y <= Math.Min(by + 1, bucketsY - 1); y++)
                {
                    for (int x = Math.Max(bx - 1, 0); x <= Math.Min(bx + 1, _bucketsX - 1); x++)
                    {
                        for (int j = _head[y * _bucketsX + x]; j >= 0; j = _next[j])
                        {
                            if (j > i)
                            {
                                Pair(i, j, positions);
                            }
                        }
                    }
                }
            }
            for (int i = 0; i < count; i++)
            {
                if (_bucketOf[i] < 0)
                {
                    continue;
                }
                _head[_bucketOf[i]] = -1;
                FVec2 push = _push[i];
                if (push != FVec2.Zero && Passable(positions[i] + push))
                {
                    positions[i] += push;
                    velocities[i] += push;
                }
            }
        }

        /// <summary>
        /// Chevauchement de deux soldats : chacun recule de la moitié de la part corrigée, à l'opposé de l'autre ; si l'un
        /// des deux se déplace, s'y ajoute un pas de côté (<see cref="MovementRules.SeparationSidestepFraction"/>).
        /// </summary>
        private void Pair(int i, int j, Span<FVec2> positions)
        {
            FVec2 delta = positions[j] - positions[i];
            Fix distanceSquared = delta.LengthSquared;
            if (distanceSquared >= _diameterSquared)
            {
                return;
            }
            FVec2 push;
            if (distanceSquared == Fix.Zero)
            {
                push = new FVec2(_diameter * _halfPush, Fix.Zero); // superposés : écart le long de l'axe x, i vers l'ouest
            }
            else
            {
                Fix distance = FixMath.Sqrt(distanceSquared);
                push = delta * ((_diameter - distance) * _halfPush / distance);
            }
            if (_hasDestination[i] || _hasDestination[j])
            {
                // Pas de côté : chacun tient sa droite (rotation d'un quart de tour du recul), pour que deux soldats
                // face à face se contournent au lieu de se bloquer.
                push += new FVec2(-push.Y, push.X) * _sidestep;
            }
            _push[i] -= push;
            _push[j] += push;
        }

        private Fix Multiplier(FVec2 position, int role)
        {
            int x = (int)position.X;
            int y = (int)position.Y;
            int cell = y * _map.Width + x;
            Fix m = _groundMultiplier[(int)_map.Grounds[cell]];
            if (_denseWoods.Length != 0 && _denseWoods[cell] != 0)
            {
                m *= _rules.DenseWoodMultiplier;
            }
            if (_layers.Slopes[cell] > _rules.SteepSlopeAbovePercent)
            {
                m *= _rules.SteepSlopeMultiplier;
            }
            if (_rules.IsHeavy(role))
            {
                m *= _rules.HeavyRoleMultiplier;
            }
            return m;
        }

        /// <summary>Vrai si un soldat peut se tenir en <paramref name="position"/> (sol, obstacles, carte).</summary>
        public bool IsPassable(FVec2 position) => Passable(position);

        private bool Passable(FVec2 position)
        {
            if (!InMap(position))
            {
                return false;
            }
            int cell = (int)position.Y * _map.Width + (int)position.X;
            return _groundMultiplier[(int)_map.Grounds[cell]] > Fix.Zero
                && (_layers.Blockers[cell] & BlockerFlags.Movement) == 0;
        }

        private bool InMap(FVec2 p) =>
            p.X >= Fix.Zero && p.Y >= Fix.Zero && p.X < (Fix)_map.Width && p.Y < (Fix)_map.Height;

        private int BucketOf(FVec2 p) => ((int)p.Y / _bucketSize * _bucketsX) + ((int)p.X / _bucketSize);

        private static Fix Angle(FVec2 direction)
        {
            Fix a = FixMath.Atan2(direction.Y, direction.X);
            if (a < Fix.Zero)
            {
                a += Fix.TwoPi;
            }
            return a >= Fix.TwoPi ? Fix.Zero : a;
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
