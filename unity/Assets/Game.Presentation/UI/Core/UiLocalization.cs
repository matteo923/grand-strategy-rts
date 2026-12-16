using System;
using System.IO;
using System.Text;
using Core.Data;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Chargement des textes d'une langue (T-S6-09) : tous les fichiers <c>data/loc/&lt;langue&gt;/*.json</c> en ordre ordinal,
    /// avec l'anglais en repli (<see cref="Localizer"/>). Sert au changement de langue en jeu. Sans <c>UnityEngine</c>.
    /// </summary>
    public static class UiLocalization
    {
        public static Localizer Load(IJsonReader reader, string dataDirectory, string language)
        {
            LocalizationTable fallback = Table(reader, dataDirectory, Localizer.FallbackLanguage);
            return new Localizer(fallback, language == Localizer.FallbackLanguage ? fallback : Table(reader, dataDirectory, language));
        }

        private static LocalizationTable Table(IJsonReader reader, string dataDirectory, string language)
        {
            string[] files = Directory.GetFiles(Path.Combine(dataDirectory, "loc", language), "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            var utf8 = new UTF8Encoding(false, true);
            var texts = new string[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                texts[i] = utf8.GetString(File.ReadAllBytes(files[i]));
            }
            return LocalizationTable.Load(reader, language, files, texts);
        }
    }
}
