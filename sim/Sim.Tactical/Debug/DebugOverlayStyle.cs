using System;
using Core.Data;
using Sim.Tactical.Map;

namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Réglages des calques de debug (T-S2-07), lus dans <c>data/base/render/debug_overlays.json</c> (schéma
    /// <c>data/schemas/debug_overlays.schema.json</c>). Couleurs en entiers <c>0xRRGGBB</c>. Le coût de navigation et la
    /// vue sont provisoires : ils montrent la carte en attendant le pathfinding et la vision (S3). Immuable.
    /// </summary>
    public sealed class DebugOverlayStyle
    {
        /// <summary>Noms des sols dans les données, rangés comme les valeurs de <see cref="GroundType"/>.</summary>
        private static readonly string[] GroundNames =
            { "grass", "road", "mud", "snow", "sand", "rock", "shallow_water", "deep_water", "cobblestone" };

        private readonly int[] _groundCost; // -1 : infranchissable

        private DebugOverlayStyle(JsonValue root)
        {
            TintPercent = Int(root, "tint_percent", 0, 100);
            JsonValue relief = root.Get("relief");
            ReliefLowColor = Color(relief, "low_color");
            ReliefHighColor = Color(relief, "high_color");
            JsonValue grid = root.Get("grid");
            GridSpacingM = Int(grid, "spacing_m", 1, int.MaxValue);
            GridMajorSpacingM = Int(grid, "major_spacing_m", 1, int.MaxValue);
            GridColor = Color(grid, "color");
            GridMajorColor = Color(grid, "major_color");
            JsonValue height = root.Get("height");
            HeightLowColor = Color(height, "low_color");
            HeightHighColor = Color(height, "high_color");
            JsonValue slope = root.Get("slope");
            SlopeMaxPercent = Int(slope, "max_percent", 1, int.MaxValue);
            SlopeFlatColor = Color(slope, "flat_color");
            SlopeSteepColor = Color(slope, "steep_color");

            JsonValue nav = root.Get("navigation");
            JsonValue grounds = nav.Get("grounds");
            _groundCost = new int[GroundNames.Length];
            var seen = new bool[GroundNames.Length];
            for (int i = 0; i < grounds.Count; i++)
            {
                JsonValue node = grounds[i].Get("ground");
                int g = Array.IndexOf(GroundNames, node.AsString());
                if (g < 0 || seen[g])
                {
                    throw node.Error($"sol « {node.AsString()} » inconnu ou en double");
                }
                seen[g] = true;
                int cost = Int(grounds[i], "cost_percent", 0, 1_000_000);
                _groundCost[g] = grounds[i].Get("passable").AsBool() ? cost : -1;
            }
            int missing = Array.IndexOf(seen, false);
            if (missing >= 0)
            {
                throw grounds.Error($"coût du sol « {GroundNames[missing]} » absent");
            }
            SlopeCostPercent = Int(nav, "slope_cost_percent", 0, 1_000_000);
            MaxSlopePercent = Int(nav, "max_slope_percent", 0, ushort.MaxValue);
            MaxCostPercent = Int(nav, "max_cost_percent", 1, int.MaxValue);
            NavigationCheapColor = Color(nav, "cheap_color");
            NavigationExpensiveColor = Color(nav, "expensive_color");
            NavigationBlockedColor = Color(nav, "blocked_color");

            JsonValue cover = root.Get("cover");
            TreePropId = cover.Get("tree_prop").AsString();
            CoverLightColor = Color(cover, "light_color");
            CoverHeavyColor = Color(cover, "heavy_color");
            JsonValue blockers = root.Get("blockers");
            BlockerMovementColor = Color(blockers, "movement_color");
            BlockerVisionColor = Color(blockers, "vision_color");
            BlockerBothColor = Color(blockers, "both_color");
            JsonValue view = root.Get("view");
            ViewEyeHeightCm = Int(view, "eye_height_cm", 1, 100_000);
            ViewRadiusM = Int(view, "radius_m", 1, 100_000);
            ViewVisibleColor = Color(view, "visible_color");
            ViewHiddenColor = Color(view, "hidden_color");
            ViewObserverColor = Color(view, "observer_color");
            JsonValue dirty = root.Get("dirty");
            DirtyBorderColor = Color(dirty, "border_color");
            DirtyColor = Color(dirty, "dirty_color");
        }

        /// <summary>Opacité (%) d'une couleur de calque posée sur le fond de relief.</summary>
        public int TintPercent { get; }

        public int ReliefLowColor { get; }

        public int ReliefHighColor { get; }

        public int GridSpacingM { get; }

        public int GridMajorSpacingM { get; }

        public int GridColor { get; }

        public int GridMajorColor { get; }

        public int HeightLowColor { get; }

        public int HeightHighColor { get; }

        public int SlopeMaxPercent { get; }

        public int SlopeFlatColor { get; }

        public int SlopeSteepColor { get; }

        public int SlopeCostPercent { get; }

        public int MaxSlopePercent { get; }

        public int MaxCostPercent { get; }

        public int NavigationCheapColor { get; }

        public int NavigationExpensiveColor { get; }

        public int NavigationBlockedColor { get; }

        /// <summary>Type de décor posé sur chaque arbre du générateur (<see cref="OverlayScene"/>).</summary>
        public string TreePropId { get; }

        public int CoverLightColor { get; }

        public int CoverHeavyColor { get; }

        public int BlockerMovementColor { get; }

        public int BlockerVisionColor { get; }

        public int BlockerBothColor { get; }

        public int ViewEyeHeightCm { get; }

        public int ViewRadiusM { get; }

        public int ViewVisibleColor { get; }

        public int ViewHiddenColor { get; }

        public int ViewObserverColor { get; }

        public int DirtyBorderColor { get; }

        public int DirtyColor { get; }

        public static DebugOverlayStyle Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new DebugOverlayStyle(reader.Parse(text, source));
        }

        /// <summary>
        /// Coût provisoire d'une cellule pour un fantassin, en pour cent de l'herbe plate : coût du sol plus
        /// <see cref="SlopeCostPercent"/> par point de pente ; -1 si le sol est infranchissable, la pente au-delà de
        /// <see cref="MaxSlopePercent"/> ou le passage bloqué.
        /// </summary>
        public int NavigationCostPercent(GroundType ground, int slopePercent, BlockerFlags blockers)
        {
            int cost = _groundCost[(int)ground];
            if (cost < 0 || slopePercent > MaxSlopePercent || (blockers & BlockerFlags.Movement) != 0)
            {
                return -1;
            }
            return cost + slopePercent * SlopeCostPercent;
        }

        private static int Int(JsonValue parent, string key, int min, int max)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }

        private static int Color(JsonValue parent, string key)
        {
            JsonValue node = parent.Get(key);
            if (node.Count != 3)
            {
                throw node.Error($"« {key} » : trois composantes RVB attendues");
            }
            int rgb = 0;
            for (int i = 0; i < 3; i++)
            {
                int c = node[i].AsInt();
                if (c < 0 || c > 255)
                {
                    throw node[i].Error($"composante {c} hors de [0, 255]");
                }
                rgb = (rgb << 8) | c;
            }
            return rgb;
        }
    }
}
