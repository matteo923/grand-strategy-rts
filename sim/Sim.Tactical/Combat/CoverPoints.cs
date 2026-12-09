using System;
using Core.Math;
using Sim.Tactical.Props;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Points de couverture directionnelle (T-S4-04), en tableaux parallèles de capacité fixe : origine (<see cref="CoverKind"/>),
    /// source (décor, bâtiment, −1 pour un pli de terrain), position en m, normale unitaire (vecteur nul : tout autour) et niveau.
    /// <list type="bullet">
    /// <item>décor (<see cref="AddProps"/>) : un point par décor dont le type couvre, normale = orientation du décor, ou
    /// tout autour (<see cref="PropDefinition.CoverAllAround"/>) : la normale est alors la direction du soldat vers le décor ;</item>
    /// <item>fenêtre (<see cref="AddWindows"/>) : un point par fenêtre de chaque mur, normale sortant du côté le plus proche de
    /// l'emprise, niveau <see cref="CombatRules.WindowCover"/> ;</item>
    /// <item>pli de terrain (<see cref="AddTerrain"/>) : posé par l'appelant, niveau fixe.</item>
    /// </list>
    /// Le niveau d'un décor détruit, ou d'une fenêtre dont le mur est détruit, baisse de <see cref="CombatRules.DestroyedCoverLoss"/> :
    /// il se lit à chaque appel sur l'état des décors et des bâtiments (rien à recalculer). Un soldat profite d'un point à moins
    /// de <see cref="CombatRules.CoverRadius"/> si le tireur est dans l'arc de la normale (<see cref="CombatRules.CoverArcCos"/>) ;
    /// le meilleur niveau compte. Index par cellule de 1 m (listes chaînées) ; aucune allocation après la construction.
    /// </summary>
    public sealed class CoverPoints
    {
        private readonly CombatRules _rules;
        private readonly PropLayer _props;
        private readonly BuildingLayer _buildings;
        private readonly int _width;
        private readonly int _height;
        private readonly int[] _head;
        private readonly int[] _next;
        private readonly CoverKind[] _kind;
        private readonly int[] _source;
        private readonly int[] _segment;
        private readonly FVec2[] _position;
        private readonly FVec2[] _normal;
        private readonly CoverLevel[] _level;

        /// <param name="props">Décors (pour <see cref="AddProps"/>), ou <c>null</c>.</param>
        /// <param name="buildings">Bâtiments (pour <see cref="AddWindows"/>), ou <c>null</c>.</param>
        public CoverPoints(CombatRules rules, int mapWidth, int mapHeight, int capacity, PropLayer props = null, BuildingLayer buildings = null)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (mapWidth < 1 || mapHeight < 1 || capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), $"carte {mapWidth}×{mapHeight}, capacité {capacity}");
            }
            _width = mapWidth;
            _height = mapHeight;
            _props = props;
            _buildings = buildings;
            _head = new int[mapWidth * mapHeight];
            _head.AsSpan().Fill(-1);
            _next = new int[capacity];
            _kind = new CoverKind[capacity];
            _source = new int[capacity];
            _segment = new int[capacity];
            _position = new FVec2[capacity];
            _normal = new FVec2[capacity];
            _level = new CoverLevel[capacity];
        }

        public int Count { get; private set; }

        public int Capacity => _kind.Length;

        public CoverKind KindOf(int point) => _kind[Check(point)];

        /// <summary>Décor ou bâtiment d'origine, −1 pour un pli de terrain.</summary>
        public int SourceOf(int point) => _source[Check(point)];

        public FVec2 PositionOf(int point) => _position[Check(point)];

        /// <summary>Normale unitaire, ou vecteur nul pour un point qui protège tout autour.</summary>
        public FVec2 NormalOf(int point) => _normal[Check(point)];

        /// <summary>Niveau courant : celui de l'origine, moins la perte d'un décor (ou d'un mur) détruit, au moins aucun.</summary>
        public CoverLevel LevelOf(int point)
        {
            Check(point);
            bool destroyed = _kind[point] == CoverKind.Prop ? _props.IsDestroyed(_source[point])
                : _kind[point] == CoverKind.Window && _buildings.IsSegmentDestroyed(_source[point], _segment[point]);
            int level = (int)_level[point] - (destroyed ? _rules.DestroyedCoverLoss : 0);
            return level <= 0 ? CoverLevel.None : (CoverLevel)level;
        }

        /// <summary>Pli de terrain en <paramref name="position"/>, normale d'angle <paramref name="normalAngle"/> (rad, [0, 2π)).</summary>
        public int AddTerrain(FVec2 position, Fix normalAngle, CoverLevel level)
        {
            PropLayer.CheckOrientation(normalAngle);
            if ((byte)level > (byte)CoverLevel.Heavy)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, "niveau inconnu");
            }
            return Add(CoverKind.Terrain, -1, 0, position, Direction(normalAngle), level);
        }

        /// <summary>Un point par décor dont le type couvre (même détruit : il garde son niveau diminué) ; rend le nombre ajouté.</summary>
        public int AddProps()
        {
            if (_props == null)
            {
                throw new InvalidOperationException("couverture sans décors");
            }
            int added = 0;
            for (int i = 0; i < _props.Count; i++)
            {
                CoverLevel level = _props.CoverOf(i);
                if (level == CoverLevel.None)
                {
                    continue;
                }
                bool around = _props.DefinitionOf(i).CoverAllAround;
                Add(CoverKind.Prop, i, 0, _props.PositionOf(i), around ? FVec2.Zero : Direction(_props.OrientationOf(i)), level);
                added++;
            }
            return added;
        }

        /// <summary>Un point par fenêtre de chaque mur de chaque bâtiment, dans l'ordre des segments ; rend le nombre ajouté.</summary>
        public int AddWindows()
        {
            if (_buildings == null)
            {
                throw new InvalidOperationException("couverture sans bâtiments");
            }
            int added = 0;
            Fix cm = (Fix)100;
            for (int b = 0; b < _buildings.Count; b++)
            {
                BuildingDefinition type = _buildings.DefinitionOf(b);
                FVec2 u = Direction(_buildings.OrientationOf(b));
                var v = new FVec2(-u.Y, u.X);
                FVec2 origin = _buildings.PositionOf(b);
                for (int s = 0; s < type.Segments.Count; s++)
                {
                    BuildingSegment segment = type.Segments[s];
                    for (int w = 0; w < segment.Windows.Count; w++)
                    {
                        WindowSlot slot = segment.Windows[w];
                        FVec2 at = origin + (u * ((Fix)slot.XCm / cm)) + (v * ((Fix)slot.YCm / cm));
                        Add(CoverKind.Window, b, s, at, Outward(slot, type, u, v), _rules.WindowCover);
                        added++;
                    }
                }
            }
            return added;
        }

        /// <summary>
        /// Couverture du soldat en <paramref name="soldier"/> contre un tir venu de <paramref name="shooter"/> : meilleur niveau
        /// des points proches dont l'arc contient le tireur. Sans allocation.
        /// </summary>
        public CoverLevel ProtectionAt(FVec2 soldier, FVec2 shooter)
        {
            CoverLevel best = CoverLevel.None;
            Fix radius = _rules.CoverRadius;
            Fix radiusSquared = radius * radius;
            FVec2 shot = shooter - soldier;
            Fix shotLength = shot.Length;
            int x0 = Math.Max(0, (int)Fix.Floor(soldier.X - radius)), x1 = Math.Min(_width - 1, (int)Fix.Floor(soldier.X + radius));
            int y0 = Math.Max(0, (int)Fix.Floor(soldier.Y - radius)), y1 = Math.Min(_height - 1, (int)Fix.Floor(soldier.Y + radius));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    for (int p = _head[(y * _width) + x]; p >= 0; p = _next[p])
                    {
                        FVec2 toPoint = _position[p] - soldier;
                        if (toPoint.LengthSquared > radiusSquared)
                        {
                            continue;
                        }
                        CoverLevel level = LevelOf(p);
                        if (level <= best)
                        {
                            continue;
                        }
                        // Tout autour : normale = direction du soldat vers le point (soldat sur le point : protégé de partout).
                        FVec2 normal = _normal[p] != FVec2.Zero ? _normal[p] : toPoint;
                        if (normal == FVec2.Zero || FVec2.Dot(normal, shot) >= _rules.CoverArcCos * normal.Length * shotLength)
                        {
                            best = level;
                        }
                    }
                }
            }
            return best;
        }

        /// <summary>Écrit les points (origine, source, position, normale, niveau courant) dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int p = 0; p < Count; p++)
            {
                hasher.Write((byte)_kind[p]);
                hasher.Write(_source[p]);
                hasher.Write(_segment[p]);
                hasher.Write(_position[p].X);
                hasher.Write(_position[p].Y);
                hasher.Write(_normal[p].X);
                hasher.Write(_normal[p].Y);
                hasher.Write((byte)LevelOf(p));
            }
        }

        private int Add(CoverKind kind, int source, int segment, FVec2 position, FVec2 normal, CoverLevel level)
        {
            if (position.X < Fix.Zero || position.Y < Fix.Zero || position.X >= (Fix)_width || position.Y >= (Fix)_height)
            {
                throw new ArgumentOutOfRangeException(nameof(position), position.ToString(), "point hors de la carte");
            }
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"capacité de {Capacity} points de couverture atteinte");
            }
            int p = Count++;
            _kind[p] = kind;
            _source[p] = source;
            _segment[p] = segment;
            _position[p] = position;
            _normal[p] = normal;
            _level[p] = level;
            int cell = ((int)Fix.Floor(position.Y) * _width) + (int)Fix.Floor(position.X);
            _next[p] = _head[cell];
            _head[cell] = p;
            return p;
        }

        private static FVec2 Direction(Fix angle) => new FVec2(FixMath.Cos(angle), FixMath.Sin(angle));

        /// <summary>Normale sortant du côté de l'emprise le plus proche de la fenêtre (à égalité : ouest, est, sud, nord local).</summary>
        private static FVec2 Outward(WindowSlot slot, BuildingDefinition type, FVec2 u, FVec2 v)
        {
            int west = slot.XCm, east = type.WidthCm - slot.XCm, south = slot.YCm, north = type.DepthCm - slot.YCm;
            int min = Math.Min(Math.Min(west, east), Math.Min(south, north));
            return min == west ? -u : min == east ? u : min == south ? -v : v;
        }

        private int Check(int point)
        {
            if ((uint)point >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(point), point, $"point de couverture inconnu ({Count} posés)");
            }
            return point;
        }
    }
}
