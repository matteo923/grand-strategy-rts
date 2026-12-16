#nullable enable
using System;
using Core.Data;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Langues proposées par l'interface (T-S6-09), triées en ordre ordinal ; l'anglais (<see cref="Localizer.FallbackLanguage"/>)
    /// est obligatoire, c'est la langue de repli. Sans <c>UnityEngine</c>.
    /// </summary>
    public sealed class UiLanguages
    {
        private readonly string[] _codes;

        private UiLanguages(string[] codes)
        {
            _codes = codes;
        }

        public int Count => _codes.Length;

        public string At(int index) => _codes[index];

        public bool Contains(string? code) => code != null && Array.BinarySearch(_codes, code, StringComparer.Ordinal) >= 0;

        /// <summary>Langue du système (code à deux lettres) si elle est proposée, sinon l'anglais.</summary>
        public string FromSystem(string? code) => code != null && Contains(code) ? code : Localizer.FallbackLanguage;

        /// <summary>Langue suivante dans l'ordre, la première après la dernière (bouton « Langue »).</summary>
        public string Next(string? code)
        {
            int i = code == null ? -1 : Array.BinarySearch(_codes, code, StringComparer.Ordinal);
            return _codes[i < 0 ? 0 : (i + 1) % _codes.Length];
        }

        internal static UiLanguages Load(JsonValue v)
        {
            var codes = new string[v.Count];
            for (int i = 0; i < codes.Length; i++)
            {
                codes[i] = v[i].AsString();
            }
            Array.Sort(codes, StringComparer.Ordinal);
            for (int i = 1; i < codes.Length; i++)
            {
                if (codes[i] == codes[i - 1])
                {
                    throw v.Error("langue en double : " + codes[i]);
                }
            }
            if (Array.BinarySearch(codes, Localizer.FallbackLanguage, StringComparer.Ordinal) < 0)
            {
                throw v.Error($"la langue de repli « {Localizer.FallbackLanguage} » doit être proposée");
            }
            return new UiLanguages(codes);
        }
    }
}
