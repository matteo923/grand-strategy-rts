#nullable enable
using System.Text;
using Core.Data;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Choix du joueur gardés d'une session à l'autre (T-S6-09) : échelle de l'interface et langue. Dans le jeu, fichier
    /// <c>Application.persistentDataPath/ui/preferences.json</c>. Lecture tolérante : un fichier illisible rend les défauts,
    /// une échelle hors bornes est ramenée dedans, une langue non proposée devient celle du système (ou l'anglais).
    /// Écriture déterministe. Sans <c>UnityEngine</c>.
    /// </summary>
    public sealed class UiPreferences
    {
        public UiPreferences(int scalePercent, string language)
        {
            ScalePercent = scalePercent;
            Language = language;
        }

        public int ScalePercent { get; }

        public string Language { get; }

        public static UiPreferences Default(UiTheme theme, string? systemLanguage) =>
            new UiPreferences(theme.Scale.DefaultPercent, theme.Languages.FromSystem(systemLanguage));

        public static UiPreferences Load(UiTheme theme, IJsonReader reader, string text, string source, string? systemLanguage)
        {
            UiPreferences fallback = Default(theme, systemLanguage);
            try
            {
                JsonValue root = reader.Parse(text, source);
                int scale = root.TryGet("scale_percent", out JsonValue s) && s.Kind == JsonKind.Number
                    ? theme.Scale.Clamp(s.AsInt()) : fallback.ScalePercent;
                string language = root.TryGet("language", out JsonValue l) && l.Kind == JsonKind.String
                    && theme.Languages.Contains(l.AsString()) ? l.AsString() : fallback.Language;
                return new UiPreferences(scale, language);
            }
            catch (JsonDataException)
            {
                return fallback;
            }
        }

        public UiPreferences WithScale(int percent) => new UiPreferences(percent, Language);

        public UiPreferences WithLanguage(string language) => new UiPreferences(ScalePercent, language);

        public string ToJson() => new StringBuilder()
            .Append("{\n  \"scale_percent\": ").Append(ScalePercent)
            .Append(",\n  \"language\": \"").Append(Language).Append("\"\n}\n").ToString();
    }
}
