using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vision
{
    /// <summary>
    /// Brouillard de guerre par camp (T-S4-02) sur une grille grossière de <see cref="VisibilityRules.FogCellSize"/> m.
    /// Cellule grossière (cx, cy) = cellules de la carte [cx c, (cx + 1) c[ × [cy c, (cy + 1) c[ ; sa hauteur est celle de
    /// la cellule de la carte (cx c, cy c), elle cache la vue si une de ses cellules a <see cref="BlockerFlags.Vision"/>
    /// (calques dérivés, lus à la construction : <see cref="Refresh"/> après une modification de la carte).
    /// <see cref="Update"/> efface un camp, puis chacun de ses soldats vivants éclaire les cellules vues depuis son œil
    /// (rayons de Bresenham vers le bord du carré de la portée, comme <c>Debug.Viewshed</c>) : un « ou », donc
    /// indépendant de l'ordre des soldats. Entiers seulement ; aucune allocation après la construction.
    /// </summary>
    public sealed class FogOfWar
    {
        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly VisibilityRules _rules;
        private readonly int[] _height;
        private readonly bool[] _blocks;
        private readonly byte[] _visible; // camp × cellule

        public FogOfWar(TacticalMap map, DerivedLayers layers, VisibilityRules rules, int sideCount)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (sideCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(sideCount), sideCount, "au moins un camp attendu");
            }
            CellSize = rules.FogCellSize;
            Width = (map.Width + CellSize - 1) / CellSize;
            Height = (map.Height + CellSize - 1) / CellSize;
            SideCount = sideCount;
            _height = new int[Width * Height];
            _blocks = new bool[Width * Height];
            _visible = new byte[sideCount * Width * Height];
            Refresh();
        }

        public int CellSize { get; }

        public int Width { get; }

        public int Height { get; }

        public int SideCount { get; }

        /// <summary>Relit hauteurs et obstacles à la vue de la carte et des calques dérivés.</summary>
        public void Refresh()
        {
            ReadOnlySpan<BlockerFlags> blockers = _layers.Blockers;
            for (int cy = 0; cy < Height; cy++)
            {
                for (int cx = 0; cx < Width; cx++)
                {
                    int c = (cy * Width) + cx;
                    _height[c] = _map.Heights[_map.Index(cx * CellSize, cy * CellSize)];
                    bool blocks = false;
                    for (int y = cy * CellSize; y < Math.Min(_map.Height, (cy + 1) * CellSize); y++)
                    {
                        for (int x = cx * CellSize; x < Math.Min(_map.Width, (cx + 1) * CellSize); x++)
                        {
                            blocks |= (blockers[(y * _map.Width) + x] & BlockerFlags.Vision) != 0;
                        }
                    }
                    _blocks[c] = blocks;
                }
            }
        }

        /// <summary>Vrai si le camp <paramref name="side"/> voit le point <paramref name="position"/> (m) ; faux hors carte.</summary>
        public bool IsVisible(int side, FVec2 position)
        {
            if ((uint)side >= (uint)SideCount || position.X < Fix.Zero || position.Y < Fix.Zero)
            {
                return false;
            }
            int cx = (int)position.X / CellSize, cy = (int)position.Y / CellSize;
            return cx < Width && cy < Height && _visible[(side * Width * Height) + (cy * Width) + cx] != 0;
        }

        /// <summary>Vrai si le camp voit la cellule grossière (<paramref name="cx"/>, <paramref name="cy"/>).</summary>
        public bool IsCellVisible(int side, int cx, int cy) => _visible[(side * Width * Height) + (cy * Width) + cx] != 0;

        /// <summary>Recalcule le brouillard du camp <paramref name="side"/> depuis ses soldats vivants (camps lus dans <paramref name="sides"/>).</summary>
        public void Update(Soldiers soldiers, ReadOnlySpan<int> sides, int side)
        {
            if ((uint)side >= (uint)SideCount)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, $"{SideCount} camps");
            }
            Span<byte> visible = _visible.AsSpan(side * Width * Height, Width * Height);
            visible.Clear();
            int radius = Math.Max(1, _rules.FogRadius / CellSize);
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (sides[i] != side || soldiers.IsDead(i))
                {
                    continue;
                }
                FVec2 p = soldiers.PositionOf(i);
                int ox = Math.Min(Width - 1, Math.Max(0, (int)p.X / CellSize));
                int oy = Math.Min(Height - 1, Math.Max(0, (int)p.Y / CellSize));
                long eye = _height[(oy * Width) + ox] + (long)(_rules.EyeHeight(soldiers.PostureOf(i)) * (Fix)100);
                visible[(oy * Width) + ox] = 1;
                for (int k = -radius; k <= radius; k++)
                {
                    Ray(ox, oy, eye, radius, ox + k, oy - radius, visible);
                    Ray(ox, oy, eye, radius, ox + k, oy + radius, visible);
                    Ray(ox, oy, eye, radius, ox - radius, oy + k, visible);
                    Ray(ox, oy, eye, radius, ox + radius, oy + k, visible);
                }
            }
        }

        public void WriteHash(StateHasher hasher) => hasher.Write(_visible);

        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(_visible.Length);
            for (int i = 0; i < _visible.Length; i++)
            {
                writer.WriteByte(_visible[i]);
            }
        }

        public void Load(SnapshotReader reader)
        {
            if (reader.ReadCount(1) != _visible.Length)
            {
                throw new InvalidDataException("brouillard : taille différente de la carte et des camps");
            }
            for (int i = 0; i < _visible.Length; i++)
            {
                _visible[i] = reader.ReadByte();
            }
        }

        private void Ray(int x0, int y0, long eye, int radius, int x1, int y1, Span<byte> visible)
        {
            int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
            int sx = x1 > x0 ? 1 : -1, sy = y1 > y0 ? 1 : -1;
            int steps = Math.Max(dx, dy);
            long r2 = (long)radius * radius;
            long maxRise = 0, maxRun = 0; // plus grand angle rencontré (maxRise / maxRun), aucun au départ
            int x = x0, y = y0, err = dx - dy;
            for (int k = 1; k <= steps; k++)
            {
                int e2 = 2 * err;
                if (e2 > -dy)
                {
                    err -= dy;
                    x += sx;
                }
                if (e2 < dx)
                {
                    err += dx;
                    y += sy;
                }
                long ox = x - x0, oy = y - y0;
                if ((uint)x >= (uint)Width || (uint)y >= (uint)Height || (ox * ox) + (oy * oy) > r2)
                {
                    return;
                }
                int c = (y * Width) + x;
                long rise = _height[c] - eye;
                if (maxRun == 0 || rise * maxRun >= maxRise * k)
                {
                    visible[c] = 1;
                    maxRise = rise;
                    maxRun = k;
                }
                if (_blocks[c])
                {
                    return;
                }
            }
        }
    }
}
