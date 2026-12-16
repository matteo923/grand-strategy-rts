namespace Game.Presentation.UI
{
    /// <summary>
    /// Jetons de style lus par les composants de la bibliothèque (T-S6-09). Leurs valeurs sont dans
    /// <c>data/base/ui/ui_theme.json</c> ; les tests vérifient que le thème du dépôt les définit tous.
    /// </summary>
    public static class UiTokens
    {
        public const string Accent = "color.accent";
        public const string Background = "color.background";
        public const string Border = "color.border";
        public const string Button = "color.button";
        public const string ButtonHover = "color.button_hover";
        public const string Danger = "color.danger";
        public const string Surface = "color.surface";
        public const string Text = "color.text";
        public const string TextMuted = "color.text_muted";

        public const string FontBody = "font.body";
        public const string FontSmall = "font.small";
        public const string FontTitle = "font.title";

        public const string SpaceXs = "space.xs";
        public const string SpaceS = "space.s";
        public const string SpaceM = "space.m";
        public const string SpaceL = "space.l";

        public const string BorderWidth = "size.border";
        public const string ButtonHeight = "size.button_height";
        public const string ButtonMinWidth = "size.button_min_width";
        public const string Radius = "size.radius";

        public static readonly string[] Colors = { Accent, Background, Border, Button, ButtonHover, Danger, Surface, Text, TextMuted };

        public static readonly string[] Fonts = { FontBody, FontSmall, FontTitle };

        public static readonly string[] Spacings = { SpaceXs, SpaceS, SpaceM, SpaceL };

        public static readonly string[] Sizes = { BorderWidth, ButtonHeight, ButtonMinWidth, Radius };
    }
}
