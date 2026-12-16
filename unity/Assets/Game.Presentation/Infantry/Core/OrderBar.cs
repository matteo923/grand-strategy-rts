using Sim.Tactical.Units;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Barre d'ordres (T-S6-05), sans <c>UnityEngine</c> : ordres avancés (T-S6-06 : arc de tir V, tir au sol T, embuscade Y,
    /// à couvert B ; Ctrl efface l'arc, le tir au sol et l'embuscade), formations (Alt+0 à 5),
    /// comportements (H, G, R, F) et modes de tir (J, K, L, O). Un bouton envoie la même commande que son raccourci.
    /// </summary>
    public static class OrderBar
    {
        /// <summary>Rangées de la barre.</summary>
        public const int Rows = 4;

        private static readonly OrderButton[] Buttons =
        {
            Advanced(OrderAction.FireArc, "fire_arc", "V", true),
            Advanced(OrderAction.GroundFire, "ground_fire", "T", true),
            Advanced(OrderAction.Ambush, "ambush", "Y", false),
            Advanced(OrderAction.TakeCover, "take_cover", "B", true),
            Shape(FormationShape.None, "formation_none"),
            Shape(FormationShape.Line, "formation_line"),
            Shape(FormationShape.Column, "formation_column"),
            Shape(FormationShape.Wedge, "formation_wedge"),
            Shape(FormationShape.Echelon, "formation_echelon"),
            Shape(FormationShape.Dispersed, "formation_dispersed"),
            Act(2, OrderAction.Hold, "hold", "H", false),
            Act(2, OrderAction.Garrison, "garrison", "G", true),
            Act(2, OrderAction.Retreat, "retreat", "R", false),
            Act(2, OrderAction.Follow, "follow", "F", true),
            Act(3, OrderAction.FireAtWill, "fire_at_will", "J", false),
            Act(3, OrderAction.ReturnFire, "return_fire", "K", false),
            Act(3, OrderAction.HoldFire, "hold_fire", "L", false),
            Act(3, OrderAction.CoverSector, "cover_sector", "O", true),
        };

        public static int Count => Buttons.Length;

        public static OrderButton At(int index) => Buttons[index];

        /// <summary>Rectangle du bouton <paramref name="index"/> dans la barre : rangées de hauteur égale, boutons de largeur égale.</summary>
        public static HudRect ButtonRect(HudRect bar, int index, float buttonHeight)
        {
            int row = Buttons[index].Row, inRow = 0, rank = 0;
            for (int i = 0; i < Buttons.Length; i++)
            {
                if (Buttons[i].Row == row)
                {
                    rank += i < index ? 1 : 0;
                    inRow++;
                }
            }
            float w = bar.Width / inRow;
            return new HudRect(bar.X + (rank * w), bar.Y + (row * buttonHeight), w, buttonHeight);
        }

        private static OrderButton Shape(FormationShape shape, string key) =>
            new OrderButton(OrderGroup.Formation, 1, OrderAction.Formation, shape, "hud.order." + key, "Alt+" + (int)shape, true, false);

        private static OrderButton Advanced(OrderAction action, string key, string hotkey, bool cursor) =>
            new OrderButton(OrderGroup.FireArc, 0, action, FormationShape.None, "hud.order." + key, hotkey, true, cursor);

        private static OrderButton Act(int row, OrderAction action, string key, string hotkey, bool cursor) =>
            new OrderButton(OrderGroup.Behaviour, row, action, FormationShape.None, "hud.order." + key, hotkey, true, cursor);
    }
}
