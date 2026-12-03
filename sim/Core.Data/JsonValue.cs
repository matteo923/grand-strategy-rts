using System;
using Core.Math;

namespace Core.Data
{
    /// <summary>
    /// Valeur JSON immuable produite par <see cref="IJsonReader"/>, avec son emplacement dans le fichier.
    /// Les membres d'un objet gardent l'ordre du fichier ; la recherche par nom est une dichotomie ordinale
    /// (aucun dictionnaire). Les nombres restent en texte jusqu'à l'accès : <see cref="AsInt"/>, <see cref="AsLong"/>
    /// et <see cref="AsFix"/> les convertissent par algorithme entier. Tout accès du mauvais type lève
    /// <see cref="JsonDataException"/> à l'emplacement de la valeur.
    /// </summary>
    public sealed class JsonValue
    {
        private readonly string _text;
        private readonly JsonValue[] _items;
        private readonly string[] _names;
        private readonly int[] _sorted;

        private JsonValue(JsonKind kind, string source, int line, int column, string text, JsonValue[] items, string[] names, int[] sorted)
        {
            Kind = kind;
            Source = source;
            Line = line;
            Column = column;
            _text = text;
            _items = items;
            _names = names;
            _sorted = sorted;
        }

        public JsonKind Kind { get; }

        /// <summary>Fichier d'origine (argument <c>source</c> de <see cref="IJsonReader.Parse"/>).</summary>
        public string Source { get; }

        /// <summary>Ligne du premier caractère de la valeur (à partir de 1).</summary>
        public int Line { get; }

        /// <summary>Colonne du premier caractère de la valeur (à partir de 1, unités UTF-16).</summary>
        public int Column { get; }

        /// <summary>Texte du nombre tel qu'écrit dans le fichier.</summary>
        public string NumberText => Expect(JsonKind.Number)._text;

        /// <summary>Nombre d'éléments d'un tableau ou de membres d'un objet.</summary>
        public int Count
        {
            get
            {
                if (Kind != JsonKind.Array && Kind != JsonKind.Object)
                {
                    throw Error($"attendu un tableau ou un objet, trouvé {Describe(Kind)}");
                }
                return _items.Length;
            }
        }

        /// <summary>Élément <paramref name="index"/> d'un tableau.</summary>
        public JsonValue this[int index] => Expect(JsonKind.Array)._items[index];

        /// <summary>Nom du membre <paramref name="index"/> d'un objet, dans l'ordre du fichier.</summary>
        public string NameAt(int index) => Expect(JsonKind.Object)._names[index];

        /// <summary>Valeur du membre <paramref name="index"/> d'un objet, dans l'ordre du fichier.</summary>
        public JsonValue ValueAt(int index) => Expect(JsonKind.Object)._items[index];

        /// <summary>Membre <paramref name="name"/> d'un objet, s'il existe.</summary>
        public bool TryGet(string name, out JsonValue value)
        {
            Expect(JsonKind.Object);
            int lo = 0, hi = _sorted.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = string.CompareOrdinal(_names[_sorted[mid]], name);
                if (c == 0)
                {
                    value = _items[_sorted[mid]];
                    return true;
                }
                if (c < 0)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            value = null;
            return false;
        }

        /// <summary>Membre obligatoire <paramref name="name"/> ; erreur à l'emplacement de l'objet s'il manque.</summary>
        public JsonValue Get(string name)
        {
            if (!TryGet(name, out JsonValue value))
            {
                throw Error($"clé « {name} » absente");
            }
            return value;
        }

        public bool AsBool() => Expect(JsonKind.Boolean)._text.Length == 4; // "true" ou "false"

        public string AsString() => Expect(JsonKind.String)._text;

        /// <summary>Entier écrit sans partie fractionnaire ni exposant, dans les bornes d'un <c>int</c>.</summary>
        public int AsInt()
        {
            long v = AsLong();
            if (v < int.MinValue || v > int.MaxValue)
            {
                throw Error($"entier hors des bornes d'un int : {_text}");
            }
            return (int)v;
        }

        /// <summary>Entier écrit sans partie fractionnaire ni exposant, dans les bornes d'un <c>long</c>.</summary>
        public long AsLong()
        {
            Expect(JsonKind.Number);
            if (!DecimalText.TryParseInt64(_text, out long v))
            {
                throw Error($"entier attendu (sans « . » ni exposant, dans les bornes d'un long) : {_text}");
            }
            return v;
        }

        /// <summary>Nombre décimal arrondi au <c>Fix</c> le plus proche (moitié loin de zéro).</summary>
        public Fix AsFix()
        {
            Expect(JsonKind.Number);
            if (!DecimalText.TryParseFixRaw(_text, out long raw))
            {
                throw Error($"nombre hors de la plage de Fix [-2^31, 2^31) : {_text}");
            }
            return Fix.FromRaw(raw);
        }

        /// <summary>Erreur localisée à l'emplacement de cette valeur.</summary>
        public JsonDataException Error(string detail) => new JsonDataException(Source, Line, Column, detail);

        internal static JsonValue Scalar(JsonKind kind, string source, int line, int column, string text)
            => new JsonValue(kind, source, line, column, text, null, null, null);

        internal static JsonValue CreateArray(string source, int line, int column, JsonValue[] items)
            => new JsonValue(JsonKind.Array, source, line, column, null, items, null, null);

        /// <summary>Objet dont les noms sont uniques ; <paramref name="sorted"/> = indices triés par nom ordinal.</summary>
        internal static JsonValue CreateObject(string source, int line, int column, string[] names, JsonValue[] values, int[] sorted)
            => new JsonValue(JsonKind.Object, source, line, column, null, values, names, sorted);

        internal static string Describe(JsonKind kind)
        {
            switch (kind)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Boolean: return "un booléen";
                case JsonKind.Number: return "un nombre";
                case JsonKind.String: return "une chaîne";
                case JsonKind.Array: return "un tableau";
                default: return "un objet";
            }
        }

        private JsonValue Expect(JsonKind kind)
        {
            if (Kind != kind)
            {
                throw Error($"attendu {Describe(kind)}, trouvé {Describe(Kind)}");
            }
            return this;
        }
    }
}
