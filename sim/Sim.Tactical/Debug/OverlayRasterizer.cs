using System;
using Sim.Tactical.Map;
using Sim.Tactical.Props;

namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Rendu des calques de debug (T-S2-07) en RVB, trois octets par cellule, rangée <c>y</c> de la carte à la rangée
    /// <c>y</c> de l'image (<c>y = 0</c> d'abord, comme une texture Unity ; le PNG retourne l'image pour mettre le
    /// nord en haut). Sans Unity ni flottant : la ligne de commande (<c>export-overlay</c>) et la présentation (F1 à F8)
    /// partagent ce rendu. Fond commun : relief en dégradé gris ; les couleurs de calque y sont posées à
    /// <see cref="DebugOverlayStyle.TintPercent"/> ou pleines selon le calque.
    /// </summary>
    public static class OverlayRasterizer
    {
        private static readonly string[] Names = { "grid", "height", "slope", "navigation", "cover", "blockers", "view", "dirty" };

        /// <summary>Nom du calque en ligne de commande.</summary>
        public static string Name(OverlayKind kind) => Names[(int)kind];

        public static bool TryParse(string name, out OverlayKind kind)
        {
            int i = Array.IndexOf(Names, name);
            kind = (OverlayKind)Math.Max(i, 0);
            return i >= 0;
        }

        /// <summary>
        /// Écrit le calque <paramref name="kind"/> dans <paramref name="rgb"/> (<c>3 × CellCount</c> octets). L'observateur
        /// (<paramref name="observerX"/>, <paramref name="observerY"/>) ne sert qu'au calque <see cref="OverlayKind.View"/>.
        /// </summary>
        public static void Render(OverlayKind kind, TacticalMap map, DerivedLayers layers, DebugOverlayStyle style,
            int observerX, int observerY, Span<byte> rgb)
        {
            if (map == null || layers == null || style == null)
            {
                throw new ArgumentNullException(map == null ? nameof(map) : layers == null ? nameof(layers) : nameof(style));
            }
            if (rgb.Length != 3 * map.CellCount)
            {
                throw new ArgumentException($"{3 * map.CellCount} octets attendus, {rgb.Length} reçus", nameof(rgb));
            }
            bool[] visible = null;
            if (kind == OverlayKind.View)
            {
                visible = new bool[map.CellCount];
                Viewshed.Compute(map, layers.Blockers, observerX, observerY, style.ViewEyeHeightCm, style.ViewRadiusM, visible);
            }
            Span<int> heights = map.Heights;
            int min = int.MaxValue, max = int.MinValue;
            foreach (int h in heights)
            {
                min = Math.Min(min, h);
                max = Math.Max(max, h);
            }
            long range = Math.Max(1L, (long)max - min);
            long r2 = (long)style.ViewRadiusM * style.ViewRadiusM;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    int i = y * map.Width + x;
                    long rise = (long)heights[i] - min;
                    int relief = Lerp(style.ReliefLowColor, style.ReliefHighColor, rise, range);
                    int c;
                    switch (kind)
                    {
                        case OverlayKind.Grid:
                            c = x % style.GridMajorSpacingM == 0 || y % style.GridMajorSpacingM == 0 ? style.GridMajorColor
                                : x % style.GridSpacingM == 0 || y % style.GridSpacingM == 0 ? style.GridColor : relief;
                            break;
                        case OverlayKind.Height:
                            c = Lerp(style.HeightLowColor, style.HeightHighColor, rise, range);
                            break;
                        case OverlayKind.Slope:
                            c = Lerp(style.SlopeFlatColor, style.SlopeSteepColor,
                                Math.Min(layers.Slopes[i], style.SlopeMaxPercent), style.SlopeMaxPercent);
                            break;
                        case OverlayKind.Navigation:
                            int cost = style.NavigationCostPercent(map.Grounds[i], layers.Slopes[i], layers.Blockers[i]);
                            c = cost < 0 ? style.NavigationBlockedColor
                                : Lerp(style.NavigationCheapColor, style.NavigationExpensiveColor,
                                    Math.Min(cost, style.MaxCostPercent), style.MaxCostPercent);
                            break;
                        case OverlayKind.Cover:
                            CoverLevel cover = layers.Cover[i];
                            c = cover == CoverLevel.None ? relief
                                : Tint(relief, cover == CoverLevel.Heavy ? style.CoverHeavyColor : style.CoverLightColor, style.TintPercent);
                            break;
                        case OverlayKind.Blockers:
                            BlockerFlags b = layers.Blockers[i];
                            c = b == BlockerFlags.None ? relief
                                : Tint(relief, b == BlockerFlags.Movement ? style.BlockerMovementColor
                                    : b == BlockerFlags.Vision ? style.BlockerVisionColor : style.BlockerBothColor, style.TintPercent);
                            break;
                        case OverlayKind.View:
                            long dx = x - observerX, dy = y - observerY;
                            c = dx == 0 && dy == 0 ? style.ViewObserverColor
                                : visible[i] ? Tint(relief, style.ViewVisibleColor, style.TintPercent)
                                : dx * dx + dy * dy <= r2 ? Tint(relief, style.ViewHiddenColor, style.TintPercent) : relief;
                            break;
                        case OverlayKind.Dirty:
                            c = x % DerivedLayers.ZoneSize == 0 || y % DerivedLayers.ZoneSize == 0 ? style.DirtyBorderColor
                                : layers.IsZoneDirty(x / DerivedLayers.ZoneSize, y / DerivedLayers.ZoneSize)
                                    ? Tint(relief, style.DirtyColor, style.TintPercent) : relief;
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(kind), kind, "calque inconnu");
                    }
                    rgb[3 * i] = (byte)(c >> 16);
                    rgb[3 * i + 1] = (byte)(c >> 8);
                    rgb[3 * i + 2] = (byte)c;
                }
            }
        }

        /// <summary>Couleur à <paramref name="num"/> / <paramref name="den"/> de <paramref name="a"/> vers <paramref name="b"/>.</summary>
        private static int Lerp(int a, int b, long num, long den)
        {
            int c = 0;
            for (int shift = 16; shift >= 0; shift -= 8)
            {
                long ca = (a >> shift) & 0xFF, cb = (b >> shift) & 0xFF;
                c |= (int)(ca + (cb - ca) * num / den) << shift;
            }
            return c;
        }

        private static int Tint(int under, int over, int percent) => Lerp(under, over, percent, 100);
    }
}
