using System.Collections.Generic;
using System.Text;

namespace Core.Data
{
    /// <summary>
    /// Lecteur JSON maison, strict (RFC 8259) : pas de BOM, de commentaire, de virgule finale, de guillemet simple,
    /// de NaN ni de zéro de tête ; clés uniques ; une seule valeur racine ; imbrication bornée. Aucune dépendance,
    /// aucun flottant, aucune culture (ADR-007). Erreurs : <see cref="JsonDataException"/> « fichier:ligne:colonne ».
    /// </summary>
    public sealed class StrictJsonReader : IJsonReader
    {
        /// <summary>Profondeur maximale d'imbrication (limite technique : la pile d'appels, pas une valeur de jeu).</summary>
        public const int MaxDepth = 128;

        public JsonValue Parse(string text, string source)
        {
            var parser = new Parser(text ?? "", source ?? "");
            return parser.ParseDocument();
        }

        private sealed class Parser
        {
            private readonly string _text;
            private readonly string _source;
            private int _pos;
            private int _line = 1;
            private int _lineStart;

            public Parser(string text, string source)
            {
                _text = text;
                _source = source;
            }

            private int Column => _pos - _lineStart + 1;

            public JsonValue ParseDocument()
            {
                if (_text.Length > 0 && _text[0] == '﻿')
                {
                    throw Fail("BOM interdit (UTF-8 sans BOM)");
                }
                SkipWhitespace();
                JsonValue root = ParseValue(0);
                SkipWhitespace();
                if (_pos < _text.Length)
                {
                    throw Fail("contenu après la valeur racine");
                }
                return root;
            }

            private JsonValue ParseValue(int depth)
            {
                if (_pos >= _text.Length)
                {
                    throw Fail("valeur attendue, fin du texte");
                }
                int line = _line, column = Column;
                char c = _text[_pos];
                switch (c)
                {
                    case '{':
                        return ParseObject(depth + 1, line, column);
                    case '[':
                        return ParseArray(depth + 1, line, column);
                    case '"':
                        return JsonValue.Scalar(JsonKind.String, _source, line, column, ParseString());
                    case 't':
                        return Literal("true", JsonKind.Boolean, line, column);
                    case 'f':
                        return Literal("false", JsonKind.Boolean, line, column);
                    case 'n':
                        return Literal("null", JsonKind.Null, line, column);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return JsonValue.Scalar(JsonKind.Number, _source, line, column, ParseNumber(line, column));
                        }
                        throw Fail($"caractère inattendu « {c} »");
                }
            }

            private JsonValue ParseObject(int depth, int line, int column)
            {
                CheckDepth(depth, line, column);
                _pos++;
                var names = new List<string>();
                var values = new List<JsonValue>();
                var keyLines = new List<int>();
                var keyColumns = new List<int>();
                SkipWhitespace();
                if (Peek() == '}')
                {
                    _pos++;
                    return JsonValue.CreateObject(_source, line, column, new string[0], new JsonValue[0], new int[0]);
                }
                while (true)
                {
                    SkipWhitespace();
                    if (Peek() != '"')
                    {
                        throw Fail("nom de clé entre guillemets doubles attendu");
                    }
                    keyLines.Add(_line);
                    keyColumns.Add(Column);
                    names.Add(ParseString());
                    SkipWhitespace();
                    if (Peek() != ':')
                    {
                        throw Fail("« : » attendu après le nom de clé");
                    }
                    _pos++;
                    SkipWhitespace();
                    values.Add(ParseValue(depth));
                    SkipWhitespace();
                    char c = Peek();
                    _pos++;
                    if (c == '}')
                    {
                        break;
                    }
                    if (c != ',')
                    {
                        _pos--;
                        throw Fail("« , » ou « } » attendu");
                    }
                }

                // Clés uniques : tri des indices par (nom ordinal, position) ; deux voisins égaux = doublon,
                // signalé à la seconde occurrence (la plus proche du début du fichier s'il y en a plusieurs).
                string[] nameArray = names.ToArray();
                int[] sorted = SortedIndices(nameArray);
                int duplicate = FirstDuplicate(nameArray, sorted);
                if (duplicate >= 0)
                {
                    throw new JsonDataException(_source, keyLines[duplicate], keyColumns[duplicate],
                        $"clé « {nameArray[duplicate]} » en double dans l'objet");
                }
                return JsonValue.CreateObject(_source, line, column, nameArray, values.ToArray(), sorted);
            }

            private JsonValue ParseArray(int depth, int line, int column)
            {
                CheckDepth(depth, line, column);
                _pos++;
                var items = new List<JsonValue>();
                SkipWhitespace();
                if (Peek() == ']')
                {
                    _pos++;
                    return JsonValue.CreateArray(_source, line, column, items.ToArray());
                }
                while (true)
                {
                    SkipWhitespace();
                    items.Add(ParseValue(depth));
                    SkipWhitespace();
                    char c = Peek();
                    _pos++;
                    if (c == ']')
                    {
                        return JsonValue.CreateArray(_source, line, column, items.ToArray());
                    }
                    if (c != ',')
                    {
                        _pos--;
                        throw Fail("« , » ou « ] » attendu");
                    }
                }
            }

            private string ParseString()
            {
                int line = _line, column = Column;
                int start = ++_pos;
                StringBuilder sb = null;
                while (true)
                {
                    if (_pos >= _text.Length)
                    {
                        throw new JsonDataException(_source, line, column, "chaîne non terminée");
                    }
                    char c = _text[_pos];
                    if (c == '"')
                    {
                        string s = sb == null ? _text.Substring(start, _pos - start) : sb.ToString();
                        _pos++;
                        return s;
                    }
                    if (c < ' ')
                    {
                        throw Fail("caractère de contrôle non échappé dans une chaîne");
                    }
                    if (c != '\\')
                    {
                        sb?.Append(c);
                        _pos++;
                        continue;
                    }
                    if (sb == null)
                    {
                        sb = new StringBuilder(_text, start, _pos - start, _pos - start + 16);
                    }
                    sb.Append(ParseEscape());
                }
            }

            private char ParseEscape()
            {
                int column = Column;
                char e = _pos + 1 < _text.Length ? _text[_pos + 1] : '\0';
                _pos += 2;
                switch (e)
                {
                    case '"': return '"';
                    case '\\': return '\\';
                    case '/': return '/';
                    case 'b': return '\b';
                    case 'f': return '\f';
                    case 'n': return '\n';
                    case 'r': return '\r';
                    case 't': return '\t';
                    case 'u':
                        int code = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int h = _pos < _text.Length ? HexValue(_text[_pos]) : -1;
                            if (h < 0)
                            {
                                throw new JsonDataException(_source, _line, column, "échappement \\u attend 4 chiffres hexadécimaux");
                            }
                            code = (code << 4) | h;
                            _pos++;
                        }
                        return (char)code;
                    default:
                        throw new JsonDataException(_source, _line, column, "échappement inconnu");
                }
            }

            private string ParseNumber(int line, int column)
            {
                int start = _pos;
                if (Peek() == '-')
                {
                    _pos++;
                }
                if (Peek() == '0')
                {
                    _pos++;
                    if (IsDigit(Peek()))
                    {
                        throw new JsonDataException(_source, line, column, "zéro de tête interdit");
                    }
                }
                else if (!ReadDigits())
                {
                    throw new JsonDataException(_source, line, column, "nombre mal formé");
                }
                if (Peek() == '.')
                {
                    _pos++;
                    if (!ReadDigits())
                    {
                        throw new JsonDataException(_source, line, column, "chiffre attendu après « . »");
                    }
                }
                if (Peek() == 'e' || Peek() == 'E')
                {
                    _pos++;
                    if (Peek() == '+' || Peek() == '-')
                    {
                        _pos++;
                    }
                    if (!ReadDigits())
                    {
                        throw new JsonDataException(_source, line, column, "chiffre attendu dans l'exposant");
                    }
                }
                return _text.Substring(start, _pos - start);
            }

            private JsonValue Literal(string word, JsonKind kind, int line, int column)
            {
                if (string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0 || _pos + word.Length > _text.Length)
                {
                    throw Fail("littéral inconnu (true, false ou null attendu)");
                }
                _pos += word.Length;
                return JsonValue.Scalar(kind, _source, line, column, word);
            }

            private bool ReadDigits()
            {
                int start = _pos;
                while (IsDigit(Peek()))
                {
                    _pos++;
                }
                return _pos > start;
            }

            private void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == '\n')
                    {
                        _line++;
                        _lineStart = _pos + 1;
                    }
                    else if (c != ' ' && c != '\t' && c != '\r')
                    {
                        return;
                    }
                    _pos++;
                }
            }

            private void CheckDepth(int depth, int line, int column)
            {
                if (depth > MaxDepth)
                {
                    throw new JsonDataException(_source, line, column, $"imbrication au-delà de {MaxDepth} niveaux");
                }
            }

            private char Peek() => _pos < _text.Length ? _text[_pos] : '\0';

            private JsonDataException Fail(string detail) => new JsonDataException(_source, _line, Column, detail);

            private static bool IsDigit(char c) => c >= '0' && c <= '9';

            private static int HexValue(char c)
            {
                if (c >= '0' && c <= '9')
                {
                    return c - '0';
                }
                if (c >= 'a' && c <= 'f')
                {
                    return c - 'a' + 10;
                }
                if (c >= 'A' && c <= 'F')
                {
                    return c - 'A' + 10;
                }
                return -1;
            }
        }

        /// <summary>Indices de <paramref name="names"/> triés par (nom ordinal, indice) : ordre total, déterministe.</summary>
        internal static int[] SortedIndices(string[] names)
        {
            var order = new int[names.Length];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }
            System.Array.Sort(order, (a, b) =>
            {
                int c = string.CompareOrdinal(names[a], names[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            return order;
        }

        /// <summary>Plus petit indice qui répète un nom déjà vu plus tôt, ou -1.</summary>
        internal static int FirstDuplicate(string[] names, int[] sorted)
        {
            int best = -1;
            for (int k = 1; k < sorted.Length; k++)
            {
                bool startsRun = k == 1 || !string.Equals(names[sorted[k - 2]], names[sorted[k - 1]], System.StringComparison.Ordinal);
                if (startsRun && string.Equals(names[sorted[k - 1]], names[sorted[k]], System.StringComparison.Ordinal)
                    && (best < 0 || sorted[k] < best))
                {
                    best = sorted[k];
                }
            }
            return best;
        }
    }
}
