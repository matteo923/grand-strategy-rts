using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Tools.Headless
{
    /// <summary>
    /// Objet JSON d'un seul niveau écrit sur une ligne, champs dans l'ordre d'ajout : la sortie de chaque verbe de
    /// <c>Tools.Headless</c>. Nombres en culture invariante ; hash en texte hexadécimal minuscule sur 16 chiffres
    /// (un entier 64 bits dépasse la précision des nombres JSON lus en double) ; texte UTF-8 non échappé hors
    /// guillemet, barre oblique inverse et caractères de contrôle (RFC 8259).
    /// </summary>
    public sealed class JsonOutput
    {
        private readonly StringBuilder _text = new StringBuilder("{");

        public JsonOutput Add(string key, string value)
        {
            Key(key);
            Quote(value);
            return this;
        }

        public JsonOutput Add(string key, long value)
        {
            Key(key);
            _text.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public JsonOutput Add(string key, ulong value)
        {
            Key(key);
            _text.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public JsonOutput AddHash(string key, ulong value) => Add(key, value.ToString("x16", CultureInfo.InvariantCulture));

        /// <summary>
        /// Nombre décimal <paramref name="numerator"/> / <paramref name="denominator"/> (entiers positifs) à
        /// <paramref name="decimals"/> chiffres après la virgule, arrondi par défaut, calculé en entiers (T-S4-09).
        /// </summary>
        public JsonOutput AddRatio(string key, long numerator, long denominator, int decimals)
        {
            long scale = 1;
            for (int i = 0; i < decimals; i++)
            {
                scale *= 10;
            }
            long scaled = numerator * scale / denominator;
            Key(key);
            _text.Append((scaled / scale).ToString(CultureInfo.InvariantCulture));
            if (decimals > 0)
            {
                _text.Append('.').Append((scaled % scale).ToString(new string('0', decimals), CultureInfo.InvariantCulture));
            }
            return this;
        }

        public JsonOutput Add(string key, IReadOnlyList<string> values)
        {
            Key(key);
            _text.Append('[');
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    _text.Append(", ");
                }
                Quote(values[i]);
            }
            _text.Append(']');
            return this;
        }

        public override string ToString() => _text.ToString() + "}";

        private void Key(string key)
        {
            if (_text.Length > 1)
            {
                _text.Append(", ");
            }
            Quote(key);
            _text.Append(": ");
        }

        private void Quote(string s)
        {
            _text.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\')
                {
                    _text.Append('\\').Append(c);
                }
                else if (c < ' ')
                {
                    _text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    _text.Append(c);
                }
            }
            _text.Append('"');
        }
    }
}
