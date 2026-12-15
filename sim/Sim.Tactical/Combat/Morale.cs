using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Suppression, moral et vétérance (T-S4-05), selon <see cref="MoraleRules"/>. Tenu par <see cref="FireControl"/>.
    /// <para>
    /// Suppression (0 à <see cref="MoraleRules.MaxSuppression"/> par soldat) : <see cref="NearMiss"/> ajoute à chaque soldat
    /// adverse, en état de combattre, proche du point de passage d'une balle, la suppression de l'arme × (1 − d / rayon) ;
    /// décroissance après <see cref="MoraleRules.DecayDelayTicks"/> ticks sans balle proche, plus rapide si le chef de
    /// l'escouade (autre que le soldat) est proche. Tendu et cloué réduisent la précision (<see cref="AccuracyFactor"/>) ;
    /// cloué force la posture couchée (rampe seulement) ; sous le feu (balle proche depuis moins que le délai de décroissance)
    /// et immobile, un soldat se couche (calibrage, décision du 2026-12-09 : la cible couchée est moins touchée) ; la panique empêche de tirer et lance un repli au point de ralliement.
    /// </para>
    /// <para>
    /// Moral (0 à <see cref="MoraleRules.MaxMorale"/> par escouade, identifiants de 0 à la capacité − 1, les autres sans moral) :
    /// pertes (<see cref="OnKilled"/>, <see cref="OnWounded"/>, <see cref="OnExplosion"/>) plafonnées par seconde de jeu
    /// (tick / 20) ; récupération hors du feu (aucune balle proche ni perte depuis <see cref="MoraleRules.OutOfFireTicks"/>),
    /// plus rapide si le chef est en état de commander. Ébranlée : refuse les déplacements (<see cref="Refuses"/>) ; rupture :
    /// repli de tous au point de ralliement (à l'entrée dans l'état) ; reddition (moral au plus le seuil et ennemis repérés
    /// dans assez de quadrants autour de l'escouade) : définitive, ni tir, ni ordre, ni cible.
    /// </para>
    /// <para>
    /// Chef = soldat en état de combattre de plus petit indice à la première apparition de l'escouade, sans succession ; point
    /// de ralliement par défaut = sa position à ce moment. Repli : ordre <c>Retreat</c> par <see cref="SoldierOrders"/> s'il y
    /// en a (un membre d'escouade formée renvoie au chef : toute l'escouade se replie), sinon course directe. Aucune allocation
    /// par tick.
    /// </para>
    /// </summary>
    public sealed class Morale
    {
        private const long Never = -(1L << 40);

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Visibility _visibility;
        private readonly SoldierOrders _orders;
        private readonly Fix[] _suppression;
        private readonly long[] _lastNear;
        private readonly SuppressionLevel[] _level;
        private readonly int[] _veterancy;
        private readonly Fix[] _morale;
        private readonly MoraleLevel[] _squadLevel;
        private readonly long[] _lastFire;
        private readonly long[] _lossWindow;
        private readonly Fix[] _lost;
        private readonly FVec2[] _rally;
        private readonly bool[] _rallySet;
        private readonly int[] _chief;
        private readonly int[] _anchor; // dérivé : soldat en état de combattre de plus petit indice, recalculé à chaque pas

        public Morale(Soldiers soldiers, SoldierMovement movement, Visibility visibility, MoraleRules rules, SoldierOrders orders = null)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _orders = orders;
            int capacity = soldiers.Capacity;
            _suppression = new Fix[capacity];
            _lastNear = new long[capacity];
            _level = new SuppressionLevel[capacity];
            _veterancy = new int[capacity];
            _morale = new Fix[capacity];
            _squadLevel = new MoraleLevel[capacity];
            _lastFire = new long[capacity];
            _lossWindow = new long[capacity];
            _lost = new Fix[capacity];
            _rally = new FVec2[capacity];
            _rallySet = new bool[capacity];
            _chief = new int[capacity];
            _anchor = new int[capacity];
            for (int k = 0; k < capacity; k++)
            {
                _lastNear[k] = _lastFire[k] = Never;
                _lossWindow[k] = -1;
                _morale[k] = rules.MaxMorale;
                _chief[k] = -1;
            }
        }

        public MoraleRules Rules { get; }

        /// <summary>
        /// Contrôle direct (T-S6-01), posé par <see cref="FireControl.Direct"/>, ou null : un soldat contrôlé en train de viser ne
        /// se couche ni sous le feu ni cloué ; hors visée, il garde ces réflexes.
        /// </summary>
        public DirectControl Direct { get; set; }

        public Fix SuppressionOf(int soldier) => _suppression[Check(soldier)];

        /// <summary>État de suppression au dernier pas.</summary>
        public SuppressionLevel SuppressionLevelOf(int soldier) => _level[Check(soldier)];

        public int VeterancyOf(int soldier) => _veterancy[Check(soldier)];

        public Fix MoraleOf(int squad) => _morale[CheckSquad(squad)];

        public MoraleLevel MoraleLevelOf(int squad) => _squadLevel[CheckSquad(squad)];

        /// <summary>Chef de l'escouade (indice de soldat), ou −1 tant qu'elle n'a pas paru.</summary>
        public int ChiefOf(int squad) => _chief[CheckSquad(squad)];

        public FVec2 RallyPointOf(int squad) => _rally[CheckSquad(squad)];

        /// <summary>Vrai si l'escouade du soldat s'est rendue.</summary>
        public bool HasSurrendered(int soldier)
        {
            int q = _soldiers.SquadOf(Check(soldier));
            return q < _morale.Length && _squadLevel[q] == MoraleLevel.Surrendered;
        }

        /// <summary>Faux si le soldat panique ou si son escouade s'est rendue.</summary>
        /// <summary>
        /// Escouade clouée (calibrage de T-S4-05, décision du 2026-12-09) : au moins <see cref="MoraleRules.SquadPinnedFraction"/> de
        /// ses soldats clouée (ou pire) ou hors de combat (mort, blessé) ; escouade sans soldat : non.
        /// </summary>
        public bool IsSquadPinned(int squad)
        {
            CheckSquad(squad);
            int n = _soldiers.Count, total = 0, down = 0;
            for (int i = 0; i < n; i++)
            {
                if (_soldiers.SquadOf(i) == squad)
                {
                    total++;
                    down += !Active(i) || _level[i] >= SuppressionLevel.Pinned ? 1 : 0;
                }
            }
            return total > 0 && (Fix)down >= Rules.SquadPinnedFraction * (Fix)total;
        }

        public bool CanFire(int soldier) => _level[Check(soldier)] != SuppressionLevel.Panicked && !HasSurrendered(soldier);

        /// <summary>Multiplicateur de précision du tireur : <c>M_supp</c> × facteur du seuil × <c>M_vet</c>.</summary>
        public Fix AccuracyFactor(int soldier) => Rules.AccuracyFactor(_suppression[Check(soldier)]) * Rules.VeterancyFactor(_veterancy[soldier]);

        public void SetVeterancy(int soldier, int level)
        {
            if ((uint)level >= (uint)Rules.VeterancyLevels)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, $"{Rules.VeterancyLevels} niveaux de vétérance");
            }
            _veterancy[Check(soldier)] = level;
        }

        public void SetMorale(int squad, Fix value)
        {
            if (value < Fix.Zero || value > Rules.MaxMorale)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"moral de 0 à {Rules.MaxMorale}");
            }
            _morale[CheckSquad(squad)] = value;
        }

        public void SetRallyPoint(int squad, FVec2 point)
        {
            _rally[CheckSquad(squad)] = point;
            _rallySet[squad] = true;
        }

        /// <summary>Ajoute <paramref name="amount"/> (≥ 0) à la suppression du soldat (plafonnée), comme une balle proche.</summary>
        public void Suppress(int soldier, Fix amount, long tick)
        {
            if (amount < Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "suppression négative");
            }
            Add(Check(soldier), amount, tick);
        }

        /// <summary>Balle de <paramref name="shooter"/> passée en <paramref name="passage"/> : suppression des adversaires proches.</summary>
        public void NearMiss(int shooter, FVec2 passage, Fix weaponSuppression, long tick)
        {
            int side = _visibility.SideOf(Check(shooter));
            Fix radius = Rules.NearMissRadius;
            Fix radiusSquared = radius * radius;
            int n = _soldiers.Count;
            for (int j = 0; j < n; j++)
            {
                if (!Active(j) || _visibility.SideOf(j) == side)
                {
                    continue;
                }
                FVec2 offset = _soldiers.PositionOf(j) - passage;
                if (FVec2.Dot(offset, offset) < radiusSquared)
                {
                    Add(j, Rules.NearMissSuppression(weaponSuppression, offset.Length), tick);
                }
            }
        }

        /// <summary>Mort d'un soldat (avant que l'effet soit appliqué) : perte de moral de son escouade, plus forte pour le chef.</summary>
        public void OnKilled(int soldier, long tick)
        {
            int q = _soldiers.SquadOf(Check(soldier));
            if (q < _morale.Length)
            {
                AssignChief(q);
                Lose(q, _chief[q] == soldier ? Rules.LeaderKilled : Rules.SoldierKilled, tick);
            }
        }

        public void OnWounded(int soldier, long tick)
        {
            int q = _soldiers.SquadOf(Check(soldier));
            if (q < _morale.Length)
            {
                Lose(q, Rules.Wounded, tick);
            }
        }

        public void OnExplosion(int squad, long tick) => Lose(CheckSquad(squad), Rules.Explosion, tick);

        /// <summary>Vrai si l'ordre doit être refusé : tout ordre d'une escouade rendue, un déplacement d'une escouade ébranlée.</summary>
        public bool Refuses(in Command command)
        {
            OrderKind kind = InfantryCommands.KindOf(command);
            if (kind == OrderKind.None || command.A <= 0 || command.A > int.MaxValue)
            {
                return false;
            }
            int soldier = _soldiers.IndexOf((int)command.A);
            int q = soldier < 0 ? int.MaxValue : _soldiers.SquadOf(soldier);
            if (q >= _morale.Length)
            {
                return false;
            }
            return _squadLevel[q] == MoraleLevel.Surrendered
                || (_squadLevel[q] >= MoraleLevel.Shaken && (kind == OrderKind.Move || kind == OrderKind.MoveFast || kind == OrderKind.Sneak));
        }

        /// <summary>Un tick (au début du tir) : chefs, décroissance et seuils de suppression, puis moral des escouades.</summary>
        public void Step(long tick)
        {
            int n = _soldiers.Count;
            Array.Fill(_anchor, -1);
            for (int i = 0; i < n; i++)
            {
                int q = _soldiers.SquadOf(i);
                if (q < _morale.Length && Active(i) && _anchor[q] < 0)
                {
                    _anchor[q] = i;
                    AssignChief(q);
                }
            }
            for (int i = 0; i < n; i++)
            {
                StepSoldier(i, tick);
            }
            for (int q = 0; q < _morale.Length; q++)
            {
                if (_chief[q] >= 0 && _squadLevel[q] != MoraleLevel.Surrendered)
                {
                    StepSquad(q, tick);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            int n = _soldiers.Count;
            hasher.Write(n);
            for (int i = 0; i < n; i++)
            {
                hasher.Write(_suppression[i]);
                hasher.Write(_lastNear[i]);
                hasher.Write((byte)_level[i]);
                hasher.Write(_veterancy[i]);
            }
            for (int q = 0; q < _morale.Length; q++)
            {
                hasher.Write(_morale[q]);
                hasher.Write((byte)_squadLevel[q]);
                hasher.Write(_lastFire[q]);
                hasher.Write(_lossWindow[q]);
                hasher.Write(_lost[q]);
                hasher.Write(_rally[q].X);
                hasher.Write(_rally[q].Y);
                hasher.Write(_rallySet[q] ? 1 : 0);
                hasher.Write(_chief[q]);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int n = _soldiers.Count;
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteFix(_suppression[i]);
                writer.WriteInt64(_lastNear[i]);
                writer.WriteByte((byte)_level[i]);
                writer.WriteInt32(_veterancy[i]);
            }
            writer.WriteCount(_morale.Length);
            for (int q = 0; q < _morale.Length; q++)
            {
                writer.WriteFix(_morale[q]);
                writer.WriteByte((byte)_squadLevel[q]);
                writer.WriteInt64(_lastFire[q]);
                writer.WriteInt64(_lossWindow[q]);
                writer.WriteFix(_lost[q]);
                writer.WriteFix(_rally[q].X);
                writer.WriteFix(_rally[q].Y);
                writer.WriteBool(_rallySet[q]);
                writer.WriteInt32(_chief[q]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int n = reader.ReadCount(4);
            if (n != _soldiers.Count)
            {
                throw new InvalidDataException($"moral : {n} soldats, {_soldiers.Count} attendus");
            }
            for (int i = 0; i < n; i++)
            {
                _suppression[i] = reader.ReadFix();
                _lastNear[i] = reader.ReadInt64();
                _level[i] = (SuppressionLevel)reader.ReadByte();
                _veterancy[i] = reader.ReadInt32();
                if (_suppression[i] < Fix.Zero || _suppression[i] > Rules.MaxSuppression || (byte)_level[i] > (byte)SuppressionLevel.Panicked
                    || (uint)_veterancy[i] >= (uint)Rules.VeterancyLevels)
                {
                    throw new InvalidDataException($"moral : soldat {i} invalide");
                }
            }
            if (reader.ReadCount(4) != _morale.Length)
            {
                throw new InvalidDataException($"moral : {_morale.Length} escouades attendues");
            }
            for (int q = 0; q < _morale.Length; q++)
            {
                _morale[q] = reader.ReadFix();
                _squadLevel[q] = (MoraleLevel)reader.ReadByte();
                _lastFire[q] = reader.ReadInt64();
                _lossWindow[q] = reader.ReadInt64();
                _lost[q] = reader.ReadFix();
                _rally[q] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _rallySet[q] = reader.ReadBool();
                _chief[q] = reader.ReadInt32();
                if (_morale[q] < Fix.Zero || _morale[q] > Rules.MaxMorale || (byte)_squadLevel[q] > (byte)MoraleLevel.Surrendered
                    || _lost[q] < Fix.Zero || _chief[q] < -1 || _chief[q] >= n)
                {
                    throw new InvalidDataException($"moral : escouade {q} invalide");
                }
            }
        }

        private void StepSoldier(int i, long tick)
        {
            if (!Active(i))
            {
                _suppression[i] = Fix.Zero;
                _level[i] = SuppressionLevel.Calm;
                return;
            }
            int q = _soldiers.SquadOf(i);
            if (_suppression[i] > Fix.Zero && tick - _lastNear[i] >= Rules.DecayDelayTicks)
            {
                int chief = q < _morale.Length ? _chief[q] : -1;
                bool leaderNear = chief >= 0 && chief != i && Active(chief)
                    && FVec2.DistanceSquared(_soldiers.PositionOf(i), _soldiers.PositionOf(chief)) <= Rules.LeaderRadius * Rules.LeaderRadius;
                _suppression[i] = Fix.Max(Fix.Zero, _suppression[i] - (leaderNear ? Rules.DecayPerTickLeader : Rules.DecayPerTick));
            }
            SuppressionLevel previous = _level[i];
            SuppressionLevel level = Rules.LevelOf(_suppression[i]);
            _level[i] = level;
            if (q < _morale.Length && _squadLevel[q] == MoraleLevel.Surrendered)
            {
                return;
            }
            if (level == SuppressionLevel.Panicked && previous != SuppressionLevel.Panicked && q < _morale.Length)
            {
                Retreat(i, q, tick);
            }
            else if (Direct != null && Direct.IsAiming(i))
            {
                // contrôlé et en visée (T-S6-01) : ni cloué ni sous le feu ne le couchent
            }
            else if (level == SuppressionLevel.Pinned && _soldiers.PostureOf(i) != Posture.Prone)
            {
                _soldiers.SetPosture(i, Posture.Prone);
            }
            else if (tick - _lastNear[i] < Rules.DecayDelayTicks && _soldiers.PostureOf(i) != Posture.Prone && _soldiers.VelocityOf(i) == FVec2.Zero)
            {
                _soldiers.SetPosture(i, Posture.Prone); // sous le feu et immobile : se couche
            }
        }

        private void StepSquad(int q, long tick)
        {
            int chief = _chief[q];
            if (tick - _lastFire[q] >= Rules.OutOfFireTicks)
            {
                Fix gain = Rules.RecoveryPerTick + (Active(chief) ? Rules.RecoveryLeaderPerTick : Fix.Zero);
                _morale[q] = Fix.Min(Rules.MaxMorale, _morale[q] + gain);
            }
            MoraleLevel previous = _squadLevel[q];
            MoraleLevel level = Rules.LevelOfMorale(_morale[q]);
            if (_morale[q] <= Rules.SurrenderMorale && Encircled(q))
            {
                level = MoraleLevel.Surrendered;
            }
            _squadLevel[q] = level;
            int n = _soldiers.Count;
            for (int i = 0; i < n && level != previous && level >= MoraleLevel.Broken; i++)
            {
                if (_soldiers.SquadOf(i) != q || !Active(i))
                {
                    continue;
                }
                if (level == MoraleLevel.Surrendered)
                {
                    _movement.Stop(i);
                }
                else if (previous < MoraleLevel.Broken)
                {
                    Retreat(i, q, tick);
                }
            }
        }

        /// <summary>Ennemis repérés par le camp de l'escouade, à portée, dans au moins le nombre de quadrants voulu.</summary>
        private bool Encircled(int q)
        {
            int anchor = _anchor[q];
            if (anchor < 0)
            {
                return false;
            }
            int side = _visibility.SideOf(anchor);
            FVec2 center = _soldiers.PositionOf(anchor);
            Fix radiusSquared = Rules.SurroundRadius * Rules.SurroundRadius;
            int quadrants = 0;
            int n = _soldiers.Count;
            for (int j = 0; j < n; j++)
            {
                if (!Active(j) || _visibility.SideOf(j) == side || !_visibility.IsVisibleTo(side, j))
                {
                    continue;
                }
                FVec2 offset = _soldiers.PositionOf(j) - center;
                if (FVec2.Dot(offset, offset) <= radiusSquared)
                {
                    quadrants |= 1 << ((offset.X >= Fix.Zero ? 0 : 1) + (offset.Y >= Fix.Zero ? 0 : 2));
                }
            }
            int count = 0;
            for (; quadrants != 0; quadrants &= quadrants - 1)
            {
                count++;
            }
            return count >= Rules.SurroundQuadrants;
        }

        private void Retreat(int i, int q, long tick)
        {
            FVec2 point = _rally[q];
            if (_orders != null)
            {
                _orders.Accept(InfantryCommands.Retreat(tick, 0, 0, _soldiers.UidOf(i), point));
                return;
            }
            _soldiers.SetPosture(i, Posture.Standing);
            _movement.SetDestination(i, point, Gait.Run);
        }

        private void Add(int soldier, Fix amount, long tick)
        {
            _suppression[soldier] = Fix.Min(Rules.MaxSuppression, _suppression[soldier] + amount);
            _lastNear[soldier] = tick;
            int q = _soldiers.SquadOf(soldier);
            if (q < _morale.Length)
            {
                _lastFire[q] = tick;
            }
        }

        private void Lose(int q, Fix amount, long tick)
        {
            if (_squadLevel[q] == MoraleLevel.Surrendered)
            {
                return;
            }
            long window = tick / SoldierMovement.TicksPerSecond;
            if (_lossWindow[q] != window)
            {
                _lossWindow[q] = window;
                _lost[q] = Fix.Zero;
            }
            Fix loss = Fix.Min(amount, Rules.MaxLossPerSecond - _lost[q]);
            if (loss > Fix.Zero)
            {
                _morale[q] = Fix.Max(Fix.Zero, _morale[q] - loss);
                _lost[q] += loss;
            }
            _lastFire[q] = tick;
        }

        /// <summary>Chef de l'escouade à sa première apparition (plus petit indice en état de combattre) et ralliement par défaut.</summary>
        private void AssignChief(int q)
        {
            if (_chief[q] >= 0)
            {
                return;
            }
            int n = _soldiers.Count;
            for (int i = 0; i < n; i++)
            {
                if (_soldiers.SquadOf(i) == q && Active(i))
                {
                    _chief[q] = i;
                    if (!_rallySet[q])
                    {
                        _rally[q] = _soldiers.PositionOf(i);
                        _rallySet[q] = true;
                    }
                    return;
                }
            }
        }

        private bool Active(int i)
        {
            SoldierState state = _soldiers.StateOf(i);
            return state != SoldierState.Dead && state != SoldierState.Wounded;
        }

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }

        private int CheckSquad(int squad)
        {
            if ((uint)squad >= (uint)_morale.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(squad), squad, $"escouade de 0 à {_morale.Length - 1}");
            }
            return squad;
        }
    }
}
