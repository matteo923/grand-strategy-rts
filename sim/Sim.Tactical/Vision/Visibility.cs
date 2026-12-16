using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vision
{
    /// <summary>
    /// Repérage et visibilité (T-S4-02). Chaque soldat vivant a une jauge de 0 à 1 par soldat vivant d'un autre camp.
    /// Tous les <see cref="VisibilityRules.UpdateTicks"/> ticks (tick multiple de ce pas), pour chaque paire : avec ligne
    /// de vue, la jauge monte de <see cref="VisibilityRules.Rate"/> × durée du pas (bornée à 1) ; pleine, la cible est
    /// repérée et le maintien repart à <see cref="VisibilityRules.HoldTicks"/>. Sans ligne de vue, le maintien décroît de
    /// la durée du pas : à 0, la jauge retombe à 0 ; une jauge jamais pleine baisse de <see cref="VisibilityRules.GaugeDecay"/>.
    /// Un camp voit une cible si un de ses soldats la repère.
    /// <para>
    /// Ligne de vue (<see cref="HasLineOfSight"/>) : segment entre les yeux des deux soldats (sol de leur cellule + hauteur
    /// d'œil de la posture), parcouru cellule par cellule (<see cref="GridTraversal"/>, 1 m) ; hors des deux extrémités,
    /// une cellule le coupe si son sol dépasse la hauteur du segment à la projection de son centre, ou si elle porte
    /// <see cref="BlockerFlags.Vision"/>. Symétrique : calculée une fois par paire. Couverture de la cible lue dans les
    /// calques dérivés ; « bouge » = vitesse non nulle ; « tire » = état <see cref="SoldierState.Firing"/>.
    /// </para>
    /// <para>
    /// Chaque paire ne dépend que de ses deux soldats : aucun effet de l'ordre des indices. Brouillard par camp :
    /// <see cref="Fog"/>, chaque camp recalculé tous les <see cref="VisibilityRules.FogUpdateTicks"/> ticks, décalés d'un camp à l'autre (pic divisé par le nombre de camps). Camp d'un soldat :
    /// <see cref="SetSide"/> (0 par défaut). Météo : <see cref="SetWeather"/>. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class Visibility
    {
        private static readonly Fix Centimetres = (Fix)100;

        /// <summary>Positions de la ligne de vue en 1/1024 m : Q32.32 décalé de 22 bits.</summary>
        private const int SubShift = 22;

        private readonly Soldiers _soldiers;
        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly int _capacity;
        private readonly int[] _side;
        private readonly Fix[] _concealment; // multiplicateur de la vitesse de repérage de chaque cible (T-S4-07)
        private readonly Fix[] _gauge; // observateur × capacité + cible
        private readonly int[] _hold;
        private readonly bool[] _visibleTo; // camp × capacité + cible, dérivé des maintiens

        public Visibility(Soldiers soldiers, TacticalMap map, DerivedLayers layers, VisibilityRules rules, int sideCount)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Fog = new FogOfWar(map, layers, rules, sideCount);
            _capacity = soldiers.Capacity;
            _side = new int[_capacity];
            _concealment = new Fix[_capacity];
            Array.Fill(_concealment, Fix.One);
            _gauge = new Fix[_capacity * _capacity];
            _hold = new int[_capacity * _capacity];
            _visibleTo = new bool[sideCount * _capacity];
        }

        public VisibilityRules Rules { get; }

        public FogOfWar Fog { get; }

        public int SideCount => Fog.SideCount;

        /// <summary>Rang de la météo courante dans les règles (0 au départ).</summary>
        public int Weather { get; private set; }

        public int SideOf(int soldier) => _side[CheckSoldier(soldier)];

        public void SetSide(int soldier, int side)
        {
            if ((uint)side >= (uint)SideCount)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, $"{SideCount} camps");
            }
            _side[CheckSoldier(soldier)] = side;
        }

        /// <summary>Camouflage (T-S4-07) : multiplicateur de la vitesse à laquelle l'ennemi repère ce soldat, dans ]0, 1] (1 par défaut).</summary>
        public Fix ConcealmentOf(int soldier) => _concealment[CheckSoldier(soldier)];

        public void SetConcealment(int soldier, Fix factor)
        {
            if (factor <= Fix.Zero || factor > Fix.One)
            {
                throw new ArgumentOutOfRangeException(nameof(factor), factor, "camouflage dans ]0, 1]");
            }
            _concealment[CheckSoldier(soldier)] = factor;
        }

        public void SetWeather(int weather)
        {
            if ((uint)weather >= (uint)Rules.WeatherCount)
            {
                throw new ArgumentOutOfRangeException(nameof(weather), weather, $"{Rules.WeatherCount} météos");
            }
            Weather = weather;
        }

        /// <summary>Jauge de repérage de <paramref name="target"/> par <paramref name="observer"/>, de 0 à 1.</summary>
        public Fix Gauge(int observer, int target) => _gauge[(CheckSoldier(observer) * _capacity) + CheckSoldier(target)];

        /// <summary>Vrai si <paramref name="observer"/> repère <paramref name="target"/> (jauge pleine ou maintien en cours).</summary>
        public bool Spots(int observer, int target) => _hold[(CheckSoldier(observer) * _capacity) + CheckSoldier(target)] > 0;

        /// <summary>Vrai si un soldat du camp <paramref name="side"/> repère <paramref name="target"/>.</summary>
        public bool IsVisibleTo(int side, int target)
        {
            if ((uint)side >= (uint)SideCount)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, $"{SideCount} camps");
            }
            return _visibleTo[(side * _capacity) + CheckSoldier(target)];
        }

        /// <summary>Ligne de vue entre les yeux de deux soldats (symétrique).</summary>
        public bool HasLineOfSight(int a, int b) => LineOfSight(CheckSoldier(a), CheckSoldier(b));

        /// <summary>
        /// Ligne de vue entre deux points de la carte, yeux à la hauteur des postures données (T-S6-07 : aperçu le long d'un
        /// trajet) : même calcul entier qu'entre deux soldats ; faux hors de la carte. Lecture seule, sans allocation.
        /// </summary>
        public bool HasLineOfSight(FVec2 from, Posture fromPosture, FVec2 to, Posture toPosture) =>
            InMap(from) && InMap(to) && LineOfSight(from, Eye(fromPosture, from), to, Eye(toPosture, to));

        /// <summary>Un tick : jauges si <paramref name="tick"/> est multiple du pas ; brouillard d'un camp, camps étalés sur le pas du brouillard.</summary>
        public void Step(long tick)
        {
            if (tick % Rules.UpdateTicks == 0)
            {
                UpdateGauges();
            }
            for (int side = 0; side < SideCount; side++)
            {
                if (tick % Rules.FogUpdateTicks == side * Rules.FogUpdateTicks / SideCount)
                {
                    Fog.Update(_soldiers, _side, side);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            int n = _soldiers.Count;
            hasher.Write(Weather);
            hasher.Write(n);
            for (int i = 0; i < n; i++)
            {
                hasher.Write(_side[i]);
                hasher.Write(_concealment[i]);
                for (int j = 0; j < n; j++)
                {
                    hasher.Write(_gauge[(i * _capacity) + j]);
                    hasher.Write(_hold[(i * _capacity) + j]);
                }
            }
            Fog.WriteHash(hasher);
        }

        public void Save(SnapshotWriter writer)
        {
            int n = _soldiers.Count;
            writer.WriteInt32(Weather);
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteInt32(_side[i]);
                writer.WriteFix(_concealment[i]);
                for (int j = 0; j < n; j++)
                {
                    writer.WriteFix(_gauge[(i * _capacity) + j]);
                    writer.WriteInt32(_hold[(i * _capacity) + j]);
                }
            }
            Fog.Save(writer);
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int weather = reader.ReadInt32();
            int n = reader.ReadCount(4);
            if ((uint)weather >= (uint)Rules.WeatherCount || n != _soldiers.Count)
            {
                throw new InvalidDataException($"visibilité : météo {weather} ou {n} soldats invalides");
            }
            Weather = weather;
            for (int i = 0; i < n; i++)
            {
                _side[i] = reader.ReadInt32();
                _concealment[i] = reader.ReadFix();
                if ((uint)_side[i] >= (uint)SideCount || _concealment[i] <= Fix.Zero || _concealment[i] > Fix.One)
                {
                    throw new InvalidDataException($"visibilité : camp {_side[i]} ou camouflage invalide");
                }
                for (int j = 0; j < n; j++)
                {
                    Fix g = reader.ReadFix();
                    int h = reader.ReadInt32();
                    if (g < Fix.Zero || g > Fix.One || h < 0 || h > Rules.HoldTicks)
                    {
                        throw new InvalidDataException($"visibilité : jauge de la paire ({i}, {j}) invalide");
                    }
                    _gauge[(i * _capacity) + j] = g;
                    _hold[(i * _capacity) + j] = h;
                }
            }
            Fog.Load(reader);
            RefreshVisibleTo();
        }

        private void UpdateGauges()
        {
            int n = _soldiers.Count;
            Fix dt = Fix.FromRatio(Rules.UpdateTicks, SoldierMovement.TicksPerSecond);
            Fix maxRange2 = Rules.MaxRange * Rules.MaxRange;
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    bool alive = !_soldiers.IsDead(a) && !_soldiers.IsDead(b);
                    if (alive && _side[a] == _side[b])
                    {
                        continue;
                    }
                    Fix d2 = FVec2.DistanceSquared(_soldiers.PositionOf(a), _soldiers.PositionOf(b));
                    bool sight = alive && d2 < maxRange2 && LineOfSight(a, b);
                    Fix d = sight ? FixMath.Sqrt(d2) : Fix.Zero;
                    Advance(a, b, alive, sight, d, dt);
                    Advance(b, a, alive, sight, d, dt);
                }
            }
            RefreshVisibleTo();
        }

        private void Advance(int observer, int target, bool alive, bool sight, Fix distance, Fix dt)
        {
            int p = (observer * _capacity) + target;
            if (!alive)
            {
                _gauge[p] = Fix.Zero;
                _hold[p] = 0;
                return;
            }
            if (sight)
            {
                FVec2 at = _soldiers.PositionOf(target);
                Fix rate = Rules.Rate(distance, _layers.CoverAt((int)at.X, (int)at.Y), _soldiers.VelocityOf(target) != FVec2.Zero,
                    _soldiers.StateOf(target) == SoldierState.Firing, _soldiers.VelocityOf(observer) != FVec2.Zero, Weather);
                rate *= _concealment[target];
                _gauge[p] = Fix.Min(Fix.One, _gauge[p] + (rate * dt));
                if (_gauge[p] == Fix.One)
                {
                    _hold[p] = Rules.HoldTicks;
                }
            }
            else if (_hold[p] > 0)
            {
                _hold[p] = Math.Max(0, _hold[p] - Rules.UpdateTicks);
                if (_hold[p] == 0)
                {
                    _gauge[p] = Fix.Zero;
                }
            }
            else
            {
                _gauge[p] = Fix.Max(Fix.Zero, _gauge[p] - (Rules.GaugeDecay * dt));
            }
        }

        private void RefreshVisibleTo()
        {
            Array.Clear(_visibleTo, 0, _visibleTo.Length);
            int n = _soldiers.Count;
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    if (_hold[(a * _capacity) + b] > 0)
                    {
                        _visibleTo[(_side[a] * _capacity) + b] = true;
                    }
                }
            }
        }

        private bool LineOfSight(int a, int b)
        {
            FVec2 from = _soldiers.PositionOf(a), to = _soldiers.PositionOf(b);
            return InMap(from) && InMap(to) && LineOfSight(from, Eye(_soldiers.PostureOf(a), from), to, Eye(_soldiers.PostureOf(b), to));
        }

        // Entiers seulement (sans division) : positions en 1/1024 m, hauteurs en cm. Cellule coupée si
        // (sol − œil A) × |AB|² > (œil B − œil A) × (AC · AB), C centre de la cellule, AC · AB borné à [0, |AB|²].
        // Extrémités dans la carte (vérifié par l'appelant) ; ha et hb : yeux en cm.
        private bool LineOfSight(FVec2 from, long ha, FVec2 to, long hb)
        {
            long ax = from.X.Raw >> SubShift, ay = from.Y.Raw >> SubShift;
            long dx = (to.X.Raw >> SubShift) - ax, dy = (to.Y.Raw >> SubShift) - ay;
            long length2 = (dx * dx) + (dy * dy);
            ReadOnlySpan<BlockerFlags> blockers = _layers.Blockers;
            Span<int> heights = _map.Heights;
            int endX = (int)to.X, endY = (int)to.Y;
            var walk = new GridTraversal(from, to, Fix.One);
            walk.MoveNext(); // cellule de l'observateur : jamais un obstacle
            while (walk.MoveNext())
            {
                if (walk.X == endX && walk.Y == endY)
                {
                    return true;
                }
                int c = (walk.Y * _map.Width) + walk.X;
                if ((blockers[c] & BlockerFlags.Vision) != 0)
                {
                    return false;
                }
                long cx = ((long)walk.X << 10) + 512 - ax, cy = ((long)walk.Y << 10) + 512 - ay;
                long dot = Math.Min(length2, Math.Max(0, (cx * dx) + (cy * dy)));
                if ((heights[c] - ha) * length2 > (hb - ha) * dot)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Hauteur de l'œil, en cm : sol de la cellule + hauteur d'œil de la posture.</summary>
        private long Eye(Posture posture, FVec2 at) =>
            _map.Heights[_map.Index((int)at.X, (int)at.Y)] + (long)(Rules.EyeHeight(posture) * Centimetres);

        private bool InMap(FVec2 p) => p.X >= Fix.Zero && p.Y >= Fix.Zero && _map.InBounds((int)p.X, (int)p.Y);

        private int CheckSoldier(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }
    }
}
