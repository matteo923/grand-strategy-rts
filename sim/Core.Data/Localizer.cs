using System;

namespace Core.Data
{
    /// <summary>
    /// Résolution des textes (T-S1-10) : la langue choisie d'abord, puis l'anglais (langue de repli), puis la clé
    /// elle-même, pour qu'un texte manquant reste visible et ne fasse jamais tomber l'interface. Sans allocation.
    /// Les clés manquantes sont détectées en amont par <see cref="DataValidator"/> (verbe <c>validate-data</c>).
    /// </summary>
    public sealed class Localizer
    {
        /// <summary>Langue de repli : toute clé doit exister en anglais.</summary>
        public const string FallbackLanguage = "en";

        private readonly LocalizationTable _fallback;
        private readonly LocalizationTable _selected;

        /// <param name="fallback">Table anglaise (<see cref="FallbackLanguage"/>).</param>
        /// <param name="selected">Table de la langue choisie (peut être la table anglaise).</param>
        public Localizer(LocalizationTable fallback, LocalizationTable selected)
        {
            if (fallback == null || selected == null)
            {
                throw new ArgumentNullException(fallback == null ? nameof(fallback) : nameof(selected));
            }
            if (fallback.Language != FallbackLanguage)
            {
                throw new ArgumentException($"la table de repli doit être « {FallbackLanguage} », reçu « {fallback.Language} »", nameof(fallback));
            }
            _fallback = fallback;
            _selected = selected;
        }

        /// <summary>Langue choisie.</summary>
        public string Language => _selected.Language;

        /// <summary>Texte de <paramref name="key"/> : langue choisie, sinon anglais, sinon la clé.</summary>
        public string Get(string key)
        {
            if (_selected.TryGet(key, out string text) || _fallback.TryGet(key, out text))
            {
                return text;
            }
            return key;
        }
    }
}
