using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Ordres avancés de l'infanterie (T-S6-06), par soldat, consultés par <see cref="FireControl"/> (hors contrôle direct) :
    /// <list type="bullet">
    /// <item>arc de tir (commande 12) : seules les cibles dans le demi-angle autour de la direction d'un point sont possibles, quel
    /// que soit le mode de tir ; D = demi-angle en degrés, ramené dans les bornes des données, 0 = effacé ;</item>
    /// <item>tir de suppression au sol (commande 13) : le soldat tire sur un point de la carte, sans cible ni coup au but (chaque
    /// coup supprime autour de son passage, <see cref="Morale.NearMiss"/>), mode de tir passé outre, jusqu'à l'arrêt (D = 0) ;
    /// rien si le point est hors de portée (au-delà du dernier point de la courbe de précision de l'arme) ;</item>
    /// <item>embuscade (commande 14) : aucune cible tant que l'embuscade n'est pas déclenchée, soit par un ennemi vu par notre camp
    /// à moins de la distance (B = distance brute en m, bornée par les données), soit quand un camp ennemi repère le soldat ; un
    /// soldat déclenché déclenche toute son escouade (soldats en embuscade du même camp) ; D = 0 efface ;</item>
    /// <item>garnison : un soldat en garnison (<see cref="SoldierOrders.IsGarrisoned"/>) a au moins la couverture des données
    /// contre tout tireur ;</item>
    /// <item>mise à couvert (commande 15, appliquée par <see cref="InfantrySimulation"/>) : point de couverture le plus proche du
    /// point visé, dans le rayon des données, de niveau non nul et libre (non réservé par un autre soldat vivant) ; le soldat s'y
    /// rend accroupi (<c>Sneak</c>). La réservation tombe à la mort, ou quand le soldat n'a plus d'ordre <c>Sneak</c> et se trouve
    /// hors du rayon de couverture du point.</item>
    /// </list>
    /// Hash : seuls les soldats qui ont un ordre avancé sont écrits (aucun : hash inchangé).
    /// </summary>
    public sealed class FireOrders
    {
        public const int ArcType = 12;

        public const int GroundFireType = 13;

        public const int AmbushType = 14;

        public const int TakeCoverType = 15;

        private readonly Soldiers _soldiers;
        private readonly Visibility _visibility;
        private readonly SoldierOrders _orders;
        private readonly CoverPoints _cover;
        private readonly Fix _coverRadius;
        private readonly int[] _arcDegrees;
        private readonly Fix[] _arcCos; // dérivé de _arcDegrees
        private readonly FVec2[] _arcPoint;
        private readonly bool[] _ground;
        private readonly FVec2[] _groundPoint;
        private readonly Fix[] _ambushRange;
        private readonly bool[] _sprung;
        private readonly int[] _coverPoint;

        /// <param name="orders">Ordres (garnison, mise à couvert accroupie) ; null : ni l'une ni l'autre.</param>
        /// <param name="cover">Points de couverture de la mise à couvert ; null : mise à couvert refusée.</param>
        public FireOrders(Soldiers soldiers, Visibility visibility, FireOrderRules rules, CombatRules combat, SoldierOrders orders = null,
            CoverPoints cover = null)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _coverRadius = (combat ?? throw new ArgumentNullException(nameof(combat))).CoverRadius;
            _orders = orders;
            _cover = cover;
            int capacity = soldiers.Capacity;
            _arcDegrees = new int[capacity];
            _arcCos = new Fix[capacity];
            _arcPoint = new FVec2[capacity];
            _ground = new bool[capacity];
            _groundPoint = new FVec2[capacity];
            _ambushRange = new Fix[capacity];
            _sprung = new bool[capacity];
            _coverPoint = new int[capacity];
            _coverPoint.AsSpan().Fill(-1);
        }

        public FireOrderRules Rules { get; }

        /// <summary>Demi-angle de l'arc de tir en degrés, 0 sans arc.</summary>
        public int ArcDegreesOf(int soldier) => _arcDegrees[Check(soldier)];

        public FVec2 ArcPointOf(int soldier) => _arcPoint[Check(soldier)];

        /// <summary>Vrai si le soldat a un ordre de tir au sol ; rend le point visé.</summary>
        public bool GroundPointOf(int soldier, out FVec2 point)
        {
            point = _groundPoint[Check(soldier)];
            return _ground[soldier];
        }

        /// <summary>Distance d'ouverture du feu de l'embuscade, zéro sans embuscade.</summary>
        public Fix AmbushRangeOf(int soldier) => _ambushRange[Check(soldier)];

        public bool IsAmbushSprung(int soldier) => _sprung[Check(soldier)];

        /// <summary>Point de couverture réservé par la mise à couvert, −1 sans.</summary>
        public int CoverPointOf(int soldier) => _coverPoint[Check(soldier)];

        public static Command Arc(long tick, int player, int sequence, int soldierUid, FVec2 point, int halfAngleDegrees) =>
            new Command(tick, player, sequence, ArcType, soldierUid, point.X.Raw, point.Y.Raw, halfAngleDegrees);

        public static Command ClearArc(long tick, int player, int sequence, int soldierUid) =>
            new Command(tick, player, sequence, ArcType, soldierUid, 0, 0, 0);

        public static Command GroundFire(long tick, int player, int sequence, int soldierUid, FVec2 point) =>
            new Command(tick, player, sequence, GroundFireType, soldierUid, point.X.Raw, point.Y.Raw, 1);

        public static Command StopGroundFire(long tick, int player, int sequence, int soldierUid) =>
            new Command(tick, player, sequence, GroundFireType, soldierUid, 0, 0, 0);

        public static Command Ambush(long tick, int player, int sequence, int soldierUid, Fix rangeM) =>
            new Command(tick, player, sequence, AmbushType, soldierUid, rangeM.Raw, 0, 1);

        public static Command ClearAmbush(long tick, int player, int sequence, int soldierUid) =>
            new Command(tick, player, sequence, AmbushType, soldierUid, 0, 0, 0);

        public static Command TakeCover(long tick, int player, int sequence, int soldierUid, FVec2 point) =>
            new Command(tick, player, sequence, TakeCoverType, soldierUid, point.X.Raw, point.Y.Raw, 0);

        /// <summary>Applique une commande 12 à 14 ; autre type, uid inconnu ou mort : ignorée.</summary>
        public void Apply(in Command command)
        {
            if (command.Type < ArcType || command.Type > AmbushType || !Living(command, out int i))
            {
                return;
            }
            var point = new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C));
            if (command.Type == ArcType)
            {
                int degrees = command.D <= 0 ? 0 : (int)Math.Min(Math.Max(command.D, Rules.MinArcDegrees), Rules.MaxArcDegrees);
                _arcDegrees[i] = degrees;
                _arcPoint[i] = degrees == 0 ? FVec2.Zero : point;
                _arcCos[i] = ArcCos(degrees);
            }
            else if (command.Type == GroundFireType)
            {
                _ground[i] = command.D != 0;
                _groundPoint[i] = _ground[i] ? point : FVec2.Zero;
            }
            else
            {
                Fix range = Fix.FromRaw(command.B);
                _ambushRange[i] = command.D == 0 ? Fix.Zero
                    : range < Rules.MinAmbushRange ? Rules.MinAmbushRange : range > Rules.MaxAmbushRange ? Rules.MaxAmbushRange : range;
                _sprung[i] = false;
            }
        }

        /// <summary>
        /// Commande 15 : réserve le point de couverture libre le plus proche du point visé et rend sa position (destination accroupie).
        /// Faux (rien de réservé) si la commande n'en est pas une, si le soldat est inconnu ou mort, ou si aucun point ne convient.
        /// </summary>
        public bool TryTakeCover(in Command command, out int soldier, out FVec2 destination)
        {
            destination = FVec2.Zero;
            if (command.Type != TakeCoverType || !Living(command, out soldier) || _cover == null || _orders == null)
            {
                soldier = -1;
                return false;
            }
            var point = new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C));
            Fix limit = Rules.TakeCoverSearch * Rules.TakeCoverSearch;
            int best = -1;
            Fix bestSquared = Fix.Zero;
            for (int p = 0; p < _cover.Count; p++)
            {
                Fix squared = FVec2.DistanceSquared(_cover.PositionOf(p), point);
                if (squared <= limit && (best < 0 || squared < bestSquared) && _cover.LevelOf(p) != CoverLevel.None && !Claimed(p, soldier))
                {
                    best = p;
                    bestSquared = squared;
                }
            }
            if (best < 0)
            {
                return false;
            }
            _coverPoint[soldier] = best;
            destination = _cover.PositionOf(best);
            return true;
        }

        /// <summary>Couverture de <paramref name="soldier"/> : <paramref name="fromPoints"/>, relevée à celle de la garnison s'il y est.</summary>
        public CoverLevel CoverOf(int soldier, CoverLevel fromPoints) =>
            _orders != null && _orders.IsGarrisoned(Check(soldier)) && Rules.GarrisonCover > fromPoints ? Rules.GarrisonCover : fromPoints;

        /// <summary>Vrai si l'arc et l'embuscade de <paramref name="i"/> permettent de viser une cible dans la direction <paramref name="to"/>.</summary>
        internal bool Allows(int i, FVec2 to, Fix distance)
        {
            if (_ambushRange[i] > Fix.Zero && !_sprung[i])
            {
                return false;
            }
            if (_arcDegrees[i] == 0)
            {
                return true;
            }
            FVec2 direction = _arcPoint[i] - _soldiers.PositionOf(i);
            return direction == FVec2.Zero || FVec2.Dot(direction, to) >= _arcCos[i] * direction.Length * distance;
        }

        /// <summary>Un tick (après la visibilité, avant les tirs) : déclenchement des embuscades, puis fin des réservations de couverture.</summary>
        public void Step()
        {
            int n = _soldiers.Count;
            for (int i = 0; i < n; i++)
            {
                if (_ambushRange[i] > Fix.Zero && !_sprung[i] && !_soldiers.IsDead(i))
                {
                    _sprung[i] = Detected(i) || EnemyWithin(i, _ambushRange[i]);
                }
            }
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; _sprung[i] && k < n; k++)
                {
                    if (_ambushRange[k] > Fix.Zero && _soldiers.SquadOf(k) == _soldiers.SquadOf(i)
                        && _visibility.SideOf(k) == _visibility.SideOf(i))
                    {
                        _sprung[k] = true;
                    }
                }
            }
            for (int i = 0; i < n; i++)
            {
                int p = _coverPoint[i];
                if (p >= 0 && (_soldiers.IsDead(i) || (_orders.CurrentOf(i) != OrderKind.Sneak
                    && FVec2.DistanceSquared(_soldiers.PositionOf(i), _cover.PositionOf(p)) > _coverRadius * _coverRadius)))
                {
                    _coverPoint[i] = -1;
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            int n = _soldiers.Count, count = 0;
            for (int i = 0; i < n; i++)
            {
                count += HasOrder(i) ? 1 : 0;
            }
            if (count == 0)
            {
                return;
            }
            hasher.Write(count);
            for (int i = 0; i < n; i++)
            {
                if (!HasOrder(i))
                {
                    continue;
                }
                hasher.Write(i);
                hasher.Write(_arcDegrees[i]);
                hasher.Write(_arcPoint[i].X);
                hasher.Write(_arcPoint[i].Y);
                hasher.Write(_ground[i]);
                hasher.Write(_groundPoint[i].X);
                hasher.Write(_groundPoint[i].Y);
                hasher.Write(_ambushRange[i]);
                hasher.Write(_sprung[i]);
                hasher.Write(_coverPoint[i]);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int n = _soldiers.Count;
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteInt32(_arcDegrees[i]);
                writer.WriteFix(_arcPoint[i].X);
                writer.WriteFix(_arcPoint[i].Y);
                writer.WriteBool(_ground[i]);
                writer.WriteFix(_groundPoint[i].X);
                writer.WriteFix(_groundPoint[i].Y);
                writer.WriteFix(_ambushRange[i]);
                writer.WriteBool(_sprung[i]);
                writer.WriteInt32(_coverPoint[i]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int n = reader.ReadCount(4);
            if (n != _soldiers.Count)
            {
                throw new InvalidDataException($"ordres avancés : {n} soldats, {_soldiers.Count} attendus");
            }
            for (int i = 0; i < n; i++)
            {
                _arcDegrees[i] = reader.ReadInt32();
                _arcPoint[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _ground[i] = reader.ReadBool();
                _groundPoint[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _ambushRange[i] = reader.ReadFix();
                _sprung[i] = reader.ReadBool();
                _coverPoint[i] = reader.ReadInt32();
                bool arcOk = _arcDegrees[i] == 0 || (_arcDegrees[i] >= Rules.MinArcDegrees && _arcDegrees[i] <= Rules.MaxArcDegrees);
                bool ambushOk = _ambushRange[i] == Fix.Zero
                    || (_ambushRange[i] >= Rules.MinAmbushRange && _ambushRange[i] <= Rules.MaxAmbushRange);
                if (!arcOk || !ambushOk || _coverPoint[i] < -1 || (_coverPoint[i] >= 0 && (_cover == null || _coverPoint[i] >= _cover.Count)))
                {
                    throw new InvalidDataException($"ordres avancés : enregistrement {i} invalide");
                }
                _arcCos[i] = ArcCos(_arcDegrees[i]);
            }
        }

        private static Fix ArcCos(int degrees) => degrees == 0 ? Fix.Zero : FixMath.Cos((Fix)degrees * Fix.Pi / (Fix)180);

        private bool HasOrder(int i) => _arcDegrees[i] != 0 || _ground[i] || _ambushRange[i] != Fix.Zero || _coverPoint[i] >= 0;

        private bool Living(in Command command, out int soldier)
        {
            soldier = command.A > 0 && command.A <= int.MaxValue ? _soldiers.IndexOf((int)command.A) : -1;
            return soldier >= 0 && !_soldiers.IsDead(soldier);
        }

        private bool Claimed(int point, int soldier)
        {
            for (int k = 0; k < _soldiers.Count; k++)
            {
                if (k != soldier && _coverPoint[k] == point && !_soldiers.IsDead(k))
                {
                    return true;
                }
            }
            return false;
        }

        private bool Detected(int i)
        {
            int side = _visibility.SideOf(i);
            for (int s = 0; s < _visibility.SideCount; s++)
            {
                if (s != side && _visibility.IsVisibleTo(s, i))
                {
                    return true;
                }
            }
            return false;
        }

        private bool EnemyWithin(int i, Fix range)
        {
            int side = _visibility.SideOf(i);
            FVec2 at = _soldiers.PositionOf(i);
            Fix squared = range * range;
            for (int j = 0; j < _soldiers.Count; j++)
            {
                if (_visibility.SideOf(j) != side && !_soldiers.IsDead(j) && _visibility.IsVisibleTo(side, j)
                    && FVec2.DistanceSquared(_soldiers.PositionOf(j), at) <= squared)
                {
                    return true;
                }
            }
            return false;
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
