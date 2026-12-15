using Core.Data;
using Game.Presentation.Terrain;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Réglages de <c>data/base/render/tactical_hud.json</c> (T-S6-05) : disposition et couleurs de l'interface tactique.
    /// Présentation seulement ; sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>. Bornes vérifiées par le schéma.
    /// </summary>
    public sealed class HudSettings
    {
        private HudSettings(JsonValue root)
        {
            MarginPx = root.Get("margin_px").AsInt();
            TopBarWidthPx = root.Get("top_bar_width_px").AsInt();
            TopBarHeightPx = root.Get("top_bar_height_px").AsInt();
            PanelWidthPx = root.Get("panel_width_px").AsInt();
            PanelHeightPx = root.Get("panel_height_px").AsInt();
            IconPx = root.Get("icon_px").AsInt();
            OrderBarWidthPx = root.Get("order_bar_width_px").AsInt();
            OrderButtonPx = root.Get("order_button_px").AsInt();
            MinimapPx = root.Get("minimap_px").AsInt();
            FeedWidthPx = root.Get("feed_width_px").AsInt();
            FeedLinePx = root.Get("feed_line_px").AsInt();
            FeedCapacity = root.Get("feed_capacity").AsInt();
            FeedSeconds = root.Get("feed_seconds").AsInt();
            MinimapFog = Rgb(root.Get("minimap_fog"));
            MinimapSeen = Rgb(root.Get("minimap_seen"));
            MinimapFriend = Rgb(root.Get("minimap_friend"));
            MinimapEnemy = Rgb(root.Get("minimap_enemy"));
            MinimapSelected = Rgb(root.Get("minimap_selected"));
            if (FeedCapacity < 1 || IconPx < 1 || OrderButtonPx < 1 || FeedSeconds < 1)
            {
                throw root.Error("capacité du fil, durée, icônes et boutons doivent être positifs");
            }
        }

        public int MarginPx { get; }

        public int TopBarWidthPx { get; }

        public int TopBarHeightPx { get; }

        public int PanelWidthPx { get; }

        public int PanelHeightPx { get; }

        public int IconPx { get; }

        public int OrderBarWidthPx { get; }

        public int OrderButtonPx { get; }

        public int MinimapPx { get; }

        public int FeedWidthPx { get; }

        public int FeedLinePx { get; }

        /// <summary>Nombre d'événements gardés par le fil (les plus récents).</summary>
        public int FeedCapacity { get; }

        /// <summary>Durée d'affichage d'un événement, en secondes de bataille.</summary>
        public int FeedSeconds { get; }

        public RgbColor MinimapFog { get; }

        public RgbColor MinimapSeen { get; }

        public RgbColor MinimapFriend { get; }

        public RgbColor MinimapEnemy { get; }

        public RgbColor MinimapSelected { get; }

        public static HudSettings Load(IJsonReader reader, string text, string source) => new HudSettings(reader.Parse(text, source));

        private static RgbColor Rgb(JsonValue v)
        {
            if (v.Count != 3)
            {
                throw v.Error("couleur : trois entiers [r, v, b] attendus");
            }
            return new RgbColor((byte)v[0].AsInt(), (byte)v[1].AsInt(), (byte)v[2].AsInt());
        }
    }
}
