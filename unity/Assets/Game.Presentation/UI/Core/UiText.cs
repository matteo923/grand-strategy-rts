namespace Game.Presentation.UI
{
    /// <summary>Clés de localisation de la bibliothèque d'interface (T-S6-09), <c>data/loc/*/ui_options.json</c>.</summary>
    public static class UiText
    {
        public const string Scale = "ui.options.scale";
        public const string Language = "ui.options.language";
        public const string Smaller = "ui.options.smaller";
        public const string Larger = "ui.options.larger";

        /// <summary>Toutes les clés fixes (vérifiées dans chaque langue par les tests).</summary>
        public static readonly string[] Keys = { Scale, Language, Smaller, Larger };

        /// <summary>Clé du nom d'une langue, écrit dans cette langue (« Français », « English »).</summary>
        public static string LanguageName(string code) => "ui.language." + code;
    }
}
