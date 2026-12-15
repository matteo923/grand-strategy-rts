namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Disposition de l'interface tactique (T-S6-05), sans <c>UnityEngine</c> : barre du haut à gauche (objectifs, points de
    /// commandement), mini-carte en bas à gauche, panneau d'escouade puis barre d'ordres à sa droite, fil d'événements à droite
    /// sous la barre du haut. Origine en haut à gauche. Un clic dans une zone ne doit pas atteindre la carte (<see cref="Contains"/>).
    /// </summary>
    public sealed class HudLayout
    {
        private HudLayout(HudRect top, HudRect panel, HudRect orders, HudRect minimap, HudRect feed)
        {
            TopBar = top;
            Panel = panel;
            OrderBar = orders;
            Minimap = minimap;
            Feed = feed;
        }

        public HudRect TopBar { get; }

        public HudRect Panel { get; }

        public HudRect OrderBar { get; }

        public HudRect Minimap { get; }

        public HudRect Feed { get; }

        public static HudLayout Compute(float width, float height, HudSettings s)
        {
            float m = s.MarginPx, map = s.MinimapPx, bottom = height - m - s.PanelHeightPx;
            var top = new HudRect(m, 0f, s.TopBarWidthPx, s.TopBarHeightPx);
            var minimap = new HudRect(m, height - m - map, map, map);
            var panel = new HudRect(m + map + m, bottom, s.PanelWidthPx, s.PanelHeightPx);
            var orders = new HudRect(panel.X + panel.Width + m, bottom, s.OrderBarWidthPx, s.PanelHeightPx);
            var feed = new HudRect(width - m - s.FeedWidthPx, s.TopBarHeightPx + m, s.FeedWidthPx, s.FeedCapacity * s.FeedLinePx);
            return new HudLayout(top, panel, orders, minimap, feed);
        }

        /// <summary>Vrai si le point (origine en haut à gauche) tombe sur une zone de l'interface.</summary>
        public bool Contains(float x, float y) =>
            TopBar.Contains(x, y) || Panel.Contains(x, y) || OrderBar.Contains(x, y) || Minimap.Contains(x, y) || Feed.Contains(x, y);
    }
}
