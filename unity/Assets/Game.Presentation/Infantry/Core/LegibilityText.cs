namespace Game.Presentation.Infantry
{
    /// <summary>Clés de localisation fixes des aides de lisibilité (T-S6-07), <c>data/loc/*/legibility.json</c>.</summary>
    public static class LegibilityText
    {
        public const string Hit = "legibility.gauge.hit";
        public const string Shooters = "legibility.gauge.shooters";
        public const string NoShooter = "legibility.gauge.none";
        public const string PathExposed = "legibility.path.exposed";

        /// <summary>Toutes les clés fixes (vérifiées en FR et EN par les tests).</summary>
        public static readonly string[] Keys = { Hit, Shooters, NoShooter, PathExposed };
    }
}
