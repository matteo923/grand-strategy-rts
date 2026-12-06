using System;
using System.Runtime.InteropServices;
using Core.Math;
using Sim.Tactical.Props;

namespace Sim.Tactical.Map
{
    /// <summary>
    /// Calques dérivés d'une <see cref="TacticalMap"/> (T-S2-04), un tableau plat par calque, indexé comme la carte :
    /// <list type="bullet">
    /// <item>pente en pour cent (écart de hauteur en cm pour 1 m), norme du gradient par différences centrées
    /// (décentrées au bord), saturée à <see cref="ushort.MaxValue"/> ;</item>
    /// <item>couverture : niveau maximal des décors debout posés dans la cellule, lourde dans l'emprise d'un bâtiment ;</item>
    /// <item>obstacles : obstacles de la carte, puis drapeaux des décors debout, puis vue et passage dans l'emprise d'un
    /// bâtiment.</item>
    /// </list>
    /// Un décor occupe la cellule de sa position. Un bâtiment compte tant qu'un mur du rez-de-chaussée (niveau 0) tient.
    /// La carte est découpée en zones de <see cref="ZoneSize"/> × <see cref="ZoneSize"/> cellules (la dernière rangée
    /// peut être plus petite). Après une modification (hauteur, obstacle, dégâts), l'appelant marque la zone sale
    /// (<see cref="MarkCellDirty"/>, <see cref="MarkPropDirty"/>, <see cref="MarkBuildingDirty"/>) ; <see cref="RecomputeDirty"/>
    /// recalcule les seules zones sales, sans allocation. Le constructeur calcule tout.
    /// </summary>
    public sealed class DerivedLayers
    {
        /// <summary>Côté d'une zone de recalcul, en cellules (roadmap, ch. 5 et T-S2-04).</summary>
        public const int ZoneSize = 32;

        private const int ZoneShift = 5; // 2^5 = ZoneSize
        private const long MaxDoubledGradient = 2L * ushort.MaxValue + 1; // borne avant le carré : pas de débordement

        private static readonly Fix Half = Fix.FromRatio(1, 2);
        private static readonly Fix CentimetresPerMetre = (Fix)100;

        private readonly TacticalMap _map;
        private readonly PropLayer _props;
        private readonly BuildingLayer _buildings;
        private readonly ushort[] _slopes;
        private readonly CoverLevel[] _cover;
        private readonly BlockerFlags[] _blockers;
        private readonly bool[] _dirty;

        /// <param name="map">Carte source (hauteur et obstacles).</param>
        /// <param name="props">Décors posés, ou <c>null</c>.</param>
        /// <param name="buildings">Bâtiments posés, ou <c>null</c>.</param>
        public DerivedLayers(TacticalMap map, PropLayer props, BuildingLayer buildings)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _props = props;
            _buildings = buildings;
            ZonesX = (map.Width + ZoneSize - 1) >> ZoneShift;
            ZonesY = (map.Height + ZoneSize - 1) >> ZoneShift;
            _slopes = new ushort[map.CellCount];
            _cover = new CoverLevel[map.CellCount];
            _blockers = new BlockerFlags[map.CellCount];
            _dirty = new bool[ZonesX * ZonesY];
            RecomputeAll();
        }

        public int ZonesX { get; }

        public int ZonesY { get; }

        public int ZoneCount => _dirty.Length;

        public int DirtyZoneCount { get; private set; }

        /// <summary>Pente de chaque cellule, en pour cent.</summary>
        public ReadOnlySpan<ushort> Slopes => _slopes;

        public ReadOnlySpan<CoverLevel> Cover => _cover;

        /// <summary>Obstacles de chaque cellule : ceux de la carte, des décors et des bâtiments.</summary>
        public ReadOnlySpan<BlockerFlags> Blockers => _blockers;

        public int SlopeAt(int x, int y) => _slopes[_map.Index(x, y)];

        public CoverLevel CoverAt(int x, int y) => _cover[_map.Index(x, y)];

        public BlockerFlags BlockersAt(int x, int y) => _blockers[_map.Index(x, y)];

        public bool IsZoneDirty(int zoneX, int zoneY)
        {
            if ((uint)zoneX >= (uint)ZonesX || (uint)zoneY >= (uint)ZonesY)
            {
                throw new ArgumentOutOfRangeException(nameof(zoneX), $"zone ({zoneX}, {zoneY}) hors de {ZonesX}×{ZonesY}");
            }
            return _dirty[zoneY * ZonesX + zoneX];
        }

        /// <summary>
        /// Marque sale la cellule modifiée (hauteur ou obstacle) et ses huit voisines, dont la pente dépend d'elle :
        /// une à quatre zones.
        /// </summary>
        public void MarkCellDirty(int x, int y)
        {
            _map.Index(x, y); // contrôle des bornes
            MarkArea(x - 1, y - 1, x + 1, y + 1);
        }

        /// <summary>Marque sale la zone du décor (après dégâts ou destruction).</summary>
        public void MarkPropDirty(int prop)
        {
            if (_props == null)
            {
                throw new InvalidOperationException("calques sans décors");
            }
            FVec2 p = _props.PositionOf(prop);
            int x = (int)Fix.Floor(p.X), y = (int)Fix.Floor(p.Y);
            MarkArea(x, y, x, y);
        }

        /// <summary>Marque sales les zones que touche l'emprise du bâtiment.</summary>
        public void MarkBuildingDirty(int building)
        {
            if (_buildings == null)
            {
                throw new InvalidOperationException("calques sans bâtiments");
            }
            Footprint(building, out _, out _, out _, out _, out _, out int x0, out int y0, out int x1, out int y1);
            MarkArea(x0, y0, x1, y1);
        }

        public void MarkAllDirty() => MarkArea(0, 0, _map.Width - 1, _map.Height - 1);

        /// <summary>Recalcule les zones sales, dans l'ordre des indices de zone, et rend leur nombre.</summary>
        public int RecomputeDirty()
        {
            int done = 0;
            for (int zy = 0; zy < ZonesY && DirtyZoneCount > 0; zy++)
            {
                for (int zx = 0; zx < ZonesX; zx++)
                {
                    int z = zy * ZonesX + zx;
                    if (!_dirty[z])
                    {
                        continue;
                    }
                    int x0 = zx << ZoneShift, y0 = zy << ZoneShift;
                    RecomputeRect(x0, y0, Math.Min(x0 + ZoneSize, _map.Width) - 1, Math.Min(y0 + ZoneSize, _map.Height) - 1);
                    _dirty[z] = false;
                    DirtyZoneCount--;
                    done++;
                }
            }
            return done;
        }

        /// <summary>Recalcule toute la carte d'une passe ; plus aucune zone sale.</summary>
        public void RecomputeAll()
        {
            RecomputeRect(0, 0, _map.Width - 1, _map.Height - 1);
            Array.Clear(_dirty, 0, _dirty.Length);
            DirtyZoneCount = 0;
        }

        /// <summary>Écrit les trois calques dans le hash (pente par cellule, puis couverture, puis obstacles).</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(_map.Width);
            hasher.Write(_map.Height);
            for (int i = 0; i < _slopes.Length; i++)
            {
                hasher.Write((int)_slopes[i]);
            }
            hasher.Write(MemoryMarshal.AsBytes(_cover.AsSpan()));
            hasher.Write(MemoryMarshal.AsBytes(_blockers.AsSpan()));
        }

        private void MarkArea(int x0, int y0, int x1, int y1)
        {
            x0 = Math.Max(x0, 0);
            y0 = Math.Max(y0, 0);
            x1 = Math.Min(x1, _map.Width - 1);
            y1 = Math.Min(y1, _map.Height - 1);
            if (x0 > x1 || y0 > y1)
            {
                return;
            }
            for (int zy = y0 >> ZoneShift; zy <= y1 >> ZoneShift; zy++)
            {
                for (int zx = x0 >> ZoneShift; zx <= x1 >> ZoneShift; zx++)
                {
                    int z = zy * ZonesX + zx;
                    if (!_dirty[z])
                    {
                        _dirty[z] = true;
                        DirtyZoneCount++;
                    }
                }
            }
        }

        private void RecomputeRect(int x0, int y0, int x1, int y1)
        {
            int width = _map.Width;
            ReadOnlySpan<BlockerFlags> baseBlockers = _map.Blockers;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * width;
                for (int x = x0; x <= x1; x++)
                {
                    _slopes[row + x] = Slope(x, y);
                    _cover[row + x] = CoverLevel.None;
                    _blockers[row + x] = baseBlockers[row + x];
                }
            }
            if (_props != null)
            {
                ApplyProps(x0, y0, x1, y1);
            }
            if (_buildings != null)
            {
                for (int b = 0; b < _buildings.Count; b++)
                {
                    if (IsStanding(b))
                    {
                        ApplyBuilding(b, x0, y0, x1, y1);
                    }
                }
            }
        }

        private void ApplyProps(int x0, int y0, int x1, int y1)
        {
            for (int i = 0; i < _props.Count; i++)
            {
                if (_props.IsDestroyed(i))
                {
                    continue;
                }
                FVec2 p = _props.PositionOf(i);
                int x = (int)Fix.Floor(p.X), y = (int)Fix.Floor(p.Y);
                if (x < x0 || x > x1 || y < y0 || y > y1)
                {
                    continue;
                }
                int c = y * _map.Width + x;
                CoverLevel cover = _props.CoverOf(i);
                if (cover > _cover[c])
                {
                    _cover[c] = cover;
                }
                _blockers[c] |= _props.BlockersOf(i);
            }
        }

        private void ApplyBuilding(int b, int x0, int y0, int x1, int y1)
        {
            Footprint(b, out FVec2 origin, out Fix cos, out Fix sin, out Fix w, out Fix d, out int bx0, out int by0, out int bx1, out int by1);
            x0 = Math.Max(x0, bx0);
            y0 = Math.Max(y0, by0);
            x1 = Math.Min(x1, bx1);
            y1 = Math.Min(y1, by1);
            for (int y = y0; y <= y1; y++)
            {
                Fix dy = (Fix)y + Half - origin.Y;
                for (int x = x0; x <= x1; x++)
                {
                    Fix dx = (Fix)x + Half - origin.X;
                    Fix lx = dx * cos + dy * sin;
                    Fix ly = dy * cos - dx * sin;
                    if (lx < Fix.Zero || lx >= w || ly < Fix.Zero || ly >= d)
                    {
                        continue;
                    }
                    int c = y * _map.Width + x;
                    _cover[c] = CoverLevel.Heavy;
                    _blockers[c] |= BlockerFlags.Vision | BlockerFlags.Movement;
                }
            }
        }

        private bool IsStanding(int b)
        {
            BuildingDefinition type = _buildings.DefinitionOf(b);
            for (int s = 0; s < type.Segments.Count; s++)
            {
                BuildingSegment segment = type.Segments[s];
                if (segment.Kind == SegmentKind.Wall && segment.Level == 0 && !_buildings.IsSegmentDestroyed(b, s))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Repère de l'emprise (origine, axes locaux, côtés en m) et cellules de sa boîte englobante, bornées à la carte.</summary>
        private void Footprint(int b, out FVec2 origin, out Fix cos, out Fix sin, out Fix w, out Fix d,
            out int x0, out int y0, out int x1, out int y1)
        {
            BuildingDefinition type = _buildings.DefinitionOf(b);
            origin = _buildings.PositionOf(b);
            Fix angle = _buildings.OrientationOf(b);
            cos = FixMath.Cos(angle);
            sin = FixMath.Sin(angle);
            w = (Fix)type.WidthCm / CentimetresPerMetre;
            d = (Fix)type.DepthCm / CentimetresPerMetre;
            // Coins : origine + a·(cos, sin) + c·(−sin, cos), a ∈ {0, w}, c ∈ {0, d}.
            Fix ux = w * cos, uy = w * sin, vx = -(d * sin), vy = d * cos;
            Fix minX = origin.X + Fix.Min(Fix.Zero, ux) + Fix.Min(Fix.Zero, vx);
            Fix maxX = origin.X + Fix.Max(Fix.Zero, ux) + Fix.Max(Fix.Zero, vx);
            Fix minY = origin.Y + Fix.Min(Fix.Zero, uy) + Fix.Min(Fix.Zero, vy);
            Fix maxY = origin.Y + Fix.Max(Fix.Zero, uy) + Fix.Max(Fix.Zero, vy);
            x0 = (int)Fix.Floor(minX);
            y0 = (int)Fix.Floor(minY);
            x1 = (int)Fix.Ceiling(maxX) - 1;
            y1 = (int)Fix.Ceiling(maxY) - 1;
        }

        private ushort Slope(int x, int y)
        {
            ReadOnlySpan<int> h = _map.Heights;
            int width = _map.Width;
            int xl = x > 0 ? x - 1 : x, xr = x < width - 1 ? x + 1 : x;
            int yd = y > 0 ? y - 1 : y, yu = y < _map.Height - 1 ? y + 1 : y;
            // Gradient doublé (cm pour 2 m) : différence centrée, ou décentrée × 2 au bord.
            long gx = ((long)h[y * width + xr] - h[y * width + xl]) * (xr - xl == 2 ? 1 : 2);
            long gy = ((long)h[yu * width + x] - h[yd * width + x]) * (yu - yd == 2 ? 1 : 2);
            gx = Math.Min(Math.Abs(gx), MaxDoubledGradient);
            gy = Math.Min(Math.Abs(gy), MaxDoubledGradient);
            long slope = ISqrt(gx * gx + gy * gy) / 2;
            return slope >= ushort.MaxValue ? ushort.MaxValue : (ushort)slope;
        }

        /// <summary>Partie entière de la racine carrée d'un entier positif (Newton depuis une valeur par excès).</summary>
        private static long ISqrt(long n)
        {
            if (n < 2)
            {
                return n;
            }
            long x = 1;
            while (x * x < n)
            {
                x <<= 1;
            }
            while (true)
            {
                long next = (x + n / x) >> 1;
                if (next >= x)
                {
                    return x;
                }
                x = next;
            }
        }
    }
}
