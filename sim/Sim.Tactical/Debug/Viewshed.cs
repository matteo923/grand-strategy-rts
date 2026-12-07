using System;
using Sim.Tactical.Map;

namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Vue depuis un point (T-S2-07, calque F7), provisoire en attendant la vision de S3. Rayons de Bresenham de
    /// l'observateur vers chaque cellule du bord du carré de côté <c>2 × rayon + 1</c> ; le long d'un rayon, une cellule
    /// est vue si l'angle de son sol depuis l'œil dépasse ou égale le plus grand angle déjà rencontré. Une cellule qui
    /// bloque la vue (<see cref="BlockerFlags.Vision"/>) est vue, mais cache toute la suite du rayon. Seules les cellules
    /// du disque de rayon donné comptent. Entiers seulement : comparaison de pentes par produits croisés.
    /// </summary>
    public static class Viewshed
    {
        /// <param name="map">Carte (hauteur en cm).</param>
        /// <param name="blockers">Obstacles de chaque cellule (en général <see cref="DerivedLayers.Blockers"/>).</param>
        /// <param name="observerX">Colonne de l'observateur.</param>
        /// <param name="observerY">Rangée de l'observateur.</param>
        /// <param name="eyeHeightCm">Hauteur de l'œil au-dessus du sol.</param>
        /// <param name="radius">Portée, en cellules (1 m).</param>
        /// <param name="visible">Sortie, une case par cellule, remise à zéro ici.</param>
        public static void Compute(TacticalMap map, ReadOnlySpan<BlockerFlags> blockers, int observerX, int observerY,
            int eyeHeightCm, int radius, Span<bool> visible)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            if (!map.InBounds(observerX, observerY))
            {
                throw new ArgumentOutOfRangeException(nameof(observerX), $"observateur ({observerX}, {observerY}) hors de la carte");
            }
            if (blockers.Length != map.CellCount || visible.Length != map.CellCount)
            {
                throw new ArgumentException($"{map.CellCount} cellules attendues dans les tampons");
            }
            if (radius < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "portée d'au moins 1 m attendue");
            }
            visible.Clear();
            visible[map.Index(observerX, observerY)] = true;
            long eye = (long)map.Heights[map.Index(observerX, observerY)] + eyeHeightCm;
            for (int i = -radius; i <= radius; i++)
            {
                Ray(map, blockers, observerX, observerY, eye, radius, observerX + i, observerY - radius, visible);
                Ray(map, blockers, observerX, observerY, eye, radius, observerX + i, observerY + radius, visible);
                Ray(map, blockers, observerX, observerY, eye, radius, observerX - radius, observerY + i, visible);
                Ray(map, blockers, observerX, observerY, eye, radius, observerX + radius, observerY + i, visible);
            }
        }

        private static void Ray(TacticalMap map, ReadOnlySpan<BlockerFlags> blockers, int x0, int y0, long eye, int radius,
            int x1, int y1, Span<bool> visible)
        {
            int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
            int sx = x1 > x0 ? 1 : -1, sy = y1 > y0 ? 1 : -1;
            int steps = Math.Max(dx, dy);
            long r2 = (long)radius * radius;
            Span<int> heights = map.Heights;
            // Plus grand angle rencontré : maxRise / maxRun (run > 0) ; aucun au départ.
            long maxRise = 0, maxRun = 0;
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
                if (!map.InBounds(x, y) || ox * ox + oy * oy > r2)
                {
                    return;
                }
                int i = y * map.Width + x;
                // Le rapport (hauteur - œil) / k est proportionnel à la tangente de l'angle le long d'un même rayon.
                long rise = heights[i] - eye;
                if (maxRun == 0 || rise * maxRun >= maxRise * k)
                {
                    visible[i] = true;
                    maxRise = rise;
                    maxRun = k;
                }
                if ((blockers[i] & BlockerFlags.Vision) != 0)
                {
                    return;
                }
            }
        }
    }
}
