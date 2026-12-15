namespace Game.Presentation.Infantry
{
    /// <summary>Clés de localisation fixes de l'interface tactique (T-S6-05), <c>data/loc/*/hud.json</c>.</summary>
    public static class TacticalHudText
    {
        public const string Objectives = "hud.top.objectives";
        public const string CommandPoints = "hud.top.command_points";
        public const string Empty = "hud.panel.empty";
        public const string Squad = "hud.panel.squad";
        public const string Health = "hud.panel.health";
        public const string Ammo = "hud.panel.ammo";
        public const string Suppression = "hud.panel.suppression";
        public const string Controlled = "hud.panel.controlled";
        public const string Unavailable = "hud.order.unavailable";
        public const string Cursor = "hud.order.cursor";

        /// <summary>Niveaux de suppression, dans l'ordre de <c>SuppressionLevel</c>.</summary>
        public static readonly string[] SuppressionLevels =
        {
            "hud.suppression.calm", "hud.suppression.tense", "hud.suppression.pinned", "hud.suppression.panicked",
        };

        /// <summary>Toutes les clés fixes (vérifiées en FR et EN par les tests).</summary>
        public static readonly string[] Keys =
        {
            Objectives, CommandPoints, Empty, Squad, Health, Ammo, Suppression, Controlled, Unavailable, Cursor,
            SuppressionLevels[0], SuppressionLevels[1], SuppressionLevels[2], SuppressionLevels[3],
        };
    }
}
