using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Sous-ensemble de JSON Schema 2020-12 (ADR-007) appliqué aux <see cref="JsonValue"/>. Mots-clés :
    /// <c>type</c> (une chaîne), <c>properties</c>, <c>required</c>, <c>additionalProperties</c> (booléen), <c>items</c>,
    /// <c>enum</c> (scalaires), <c>minimum</c>/<c>maximum</c> (comparés en <c>Fix</c>), <c>minItems</c>, <c>minLength</c>
    /// (unités UTF-16) ; annotations <c>$schema</c> (racine), <c>$id</c>, <c>$comment</c>, <c>title</c>,
    /// <c>description</c>. Extensions : <c>x-ref</c> (la chaîne est l'identifiant d'une entrée de ce type, ex.
    /// <c>"weapon"</c>) et <c>x-loc</c> (la chaîne est une clé de localisation). Tout autre mot-clé est une erreur :
    /// un schéma ne promet jamais une vérification qui n'a pas lieu.
    /// </summary>
    internal sealed class SchemaValidator
    {
        internal const string Dialect = "https://json-schema.org/draft/2020-12/schema";

        // Triés en ordre ordinal (dichotomie dans IsKnown).
        private static readonly string[] Keywords =
        {
            "$comment", "$id", "$schema", "additionalProperties", "description", "enum", "items", "maximum",
            "minItems", "minLength", "minimum", "properties", "required", "title", "type", "x-loc", "x-ref",
        };

        private static readonly string[] Types = { "array", "boolean", "integer", "null", "number", "object", "string" };

        private readonly List<JsonDataException> _errors;

        internal SchemaValidator(List<JsonDataException> errors)
        {
            _errors = errors;
        }

        /// <summary>Références croisées rencontrées : nœud de la chaîne et type attendu (valeur de <c>x-ref</c>).</summary>
        internal List<KeyValuePair<JsonValue, string>> References { get; } = new List<KeyValuePair<JsonValue, string>>();

        /// <summary>Chaînes marquées <c>x-loc</c>.</summary>
        internal List<JsonValue> LocKeys { get; } = new List<JsonValue>();

        /// <summary>Vérifie qu'un schéma n'emploie que le sous-ensemble pris en charge ; vrai s'il est utilisable.</summary>
        internal bool CheckSchema(JsonValue schema)
        {
            int before = _errors.Count;
            if (schema.Kind != JsonKind.Object)
            {
                Add(schema, "un schéma doit être un objet");
                return false;
            }
            if (!schema.TryGet("$schema", out JsonValue dialect) || dialect.Kind != JsonKind.String || dialect.AsString() != Dialect)
            {
                Add(schema, $"« $schema » doit valoir « {Dialect} » à la racine");
            }
            CheckNode(schema);
            return _errors.Count == before;
        }

        /// <summary>Valide <paramref name="value"/> contre un schéma déjà vérifié par <see cref="CheckSchema"/>.</summary>
        internal void Validate(JsonValue schema, JsonValue value)
        {
            if (schema.TryGet("type", out JsonValue type) && !HasType(value, type.AsString()))
            {
                Add(value, $"type : attendu « {type.AsString()} », trouvé {JsonValue.Describe(value.Kind)}");
                return;
            }
            if (schema.TryGet("enum", out JsonValue choices) && !InEnum(choices, value))
            {
                Add(value, "enum : valeur hors de la liste autorisée");
            }
            switch (value.Kind)
            {
                case JsonKind.Number:
                    CheckBound(schema, value, "minimum", 1);
                    CheckBound(schema, value, "maximum", -1);
                    break;
                case JsonKind.String:
                    if (schema.TryGet("minLength", out JsonValue minLength) && value.AsString().Length < minLength.AsInt())
                    {
                        Add(value, $"minLength : moins de {minLength.AsInt()} caractères");
                    }
                    if (schema.TryGet("x-ref", out JsonValue target))
                    {
                        References.Add(new KeyValuePair<JsonValue, string>(value, target.AsString()));
                    }
                    if (schema.TryGet("x-loc", out _))
                    {
                        LocKeys.Add(value);
                    }
                    break;
                case JsonKind.Array:
                    if (schema.TryGet("minItems", out JsonValue minItems) && value.Count < minItems.AsInt())
                    {
                        Add(value, $"minItems : moins de {minItems.AsInt()} éléments");
                    }
                    if (schema.TryGet("items", out JsonValue items))
                    {
                        for (int i = 0; i < value.Count; i++)
                        {
                            Validate(items, value[i]);
                        }
                    }
                    break;
                case JsonKind.Object:
                    ValidateObject(schema, value);
                    break;
            }
        }

        private void ValidateObject(JsonValue schema, JsonValue value)
        {
            schema.TryGet("properties", out JsonValue properties);
            if (schema.TryGet("required", out JsonValue required))
            {
                for (int i = 0; i < required.Count; i++)
                {
                    if (!value.TryGet(required[i].AsString(), out _))
                    {
                        Add(value, $"required : clé « {required[i].AsString()} » absente");
                    }
                }
            }
            bool closed = schema.TryGet("additionalProperties", out JsonValue additional) && !additional.AsBool();
            for (int i = 0; i < value.Count; i++)
            {
                JsonValue sub = null;
                if (properties != null && properties.TryGet(value.NameAt(i), out sub))
                {
                    Validate(sub, value.ValueAt(i));
                }
                else if (closed)
                {
                    Add(value.ValueAt(i), $"additionalProperties : clé « {value.NameAt(i)} » non prévue par le schéma");
                }
            }
        }

        private void CheckNode(JsonValue schema)
        {
            if (schema.Kind != JsonKind.Object)
            {
                Add(schema, "un schéma doit être un objet");
                return;
            }
            for (int i = 0; i < schema.Count; i++)
            {
                string name = schema.NameAt(i);
                JsonValue v = schema.ValueAt(i);
                if (!IsKnown(Keywords, name))
                {
                    Add(v, $"mot-clé de schéma « {name} » non pris en charge (sous-ensemble : sim/Core.Data/SchemaValidator.cs)");
                    continue;
                }
                switch (name)
                {
                    case "type":
                        Require(v, v.Kind == JsonKind.String && IsKnown(Types, v.AsString()), "« type » : un nom de type JSON Schema");
                        break;
                    case "properties":
                        if (Require(v, v.Kind == JsonKind.Object, "« properties » : un objet de schémas"))
                        {
                            for (int k = 0; k < v.Count; k++)
                            {
                                CheckNode(v.ValueAt(k));
                            }
                        }
                        break;
                    case "items":
                        CheckNode(v);
                        break;
                    case "required":
                    case "enum":
                        if (Require(v, v.Kind == JsonKind.Array, $"« {name} » : un tableau"))
                        {
                            for (int k = 0; k < v.Count; k++)
                            {
                                JsonKind kind = v[k].Kind;
                                Require(v[k], name == "enum" ? kind != JsonKind.Array && kind != JsonKind.Object : kind == JsonKind.String,
                                    name == "enum" ? "« enum » : des valeurs scalaires" : "« required » : des noms de clé");
                            }
                        }
                        break;
                    case "additionalProperties":
                        Require(v, v.Kind == JsonKind.Boolean, "« additionalProperties » : un booléen");
                        break;
                    case "x-loc":
                        Require(v, v.Kind == JsonKind.Boolean && v.AsBool(), "« x-loc » : true");
                        break;
                    case "minimum":
                    case "maximum":
                        Require(v, v.Kind == JsonKind.Number && DecimalText.TryParseFixRaw(v.NumberText, out _), $"« {name} » : un nombre dans la plage de Fix");
                        break;
                    case "minItems":
                    case "minLength":
                        Require(v, v.Kind == JsonKind.Number && DecimalText.TryParseInt64(v.NumberText, out long n) && n >= 0 && n <= int.MaxValue,
                            $"« {name} » : un entier positif ou nul");
                        break;
                    default: // $schema, $id, $comment, title, description, x-ref
                        Require(v, v.Kind == JsonKind.String, $"« {name} » : une chaîne");
                        break;
                }
            }
        }

        private void CheckBound(JsonValue schema, JsonValue value, string keyword, int sign)
        {
            if (!schema.TryGet(keyword, out JsonValue bound))
            {
                return;
            }
            if (!DecimalText.TryParseFixRaw(value.NumberText, out long raw))
            {
                Add(value, $"{keyword} : nombre hors de la plage de Fix [-2^31, 2^31) : {value.NumberText}");
                return;
            }
            DecimalText.TryParseFixRaw(bound.NumberText, out long limit);
            if (sign * raw.CompareTo(limit) < 0)
            {
                Add(value, $"{keyword} : {value.NumberText} {(sign > 0 ? "<" : ">")} {bound.NumberText}");
            }
        }

        private static bool HasType(JsonValue value, string type)
        {
            switch (type)
            {
                case "null": return value.Kind == JsonKind.Null;
                case "boolean": return value.Kind == JsonKind.Boolean;
                case "string": return value.Kind == JsonKind.String;
                case "array": return value.Kind == JsonKind.Array;
                case "object": return value.Kind == JsonKind.Object;
                case "integer": return value.Kind == JsonKind.Number && DecimalText.TryParseInt64(value.NumberText, out _);
                default: return value.Kind == JsonKind.Number;
            }
        }

        private static bool InEnum(JsonValue choices, JsonValue value)
        {
            for (int i = 0; i < choices.Count; i++)
            {
                JsonValue c = choices[i];
                if (c.Kind != value.Kind)
                {
                    continue;
                }
                switch (c.Kind)
                {
                    case JsonKind.Null:
                        return true;
                    case JsonKind.Boolean:
                        if (c.AsBool() == value.AsBool())
                        {
                            return true;
                        }
                        break;
                    case JsonKind.String:
                        if (c.AsString() == value.AsString())
                        {
                            return true;
                        }
                        break;
                    default: // nombre : même valeur en Fix
                        if (DecimalText.TryParseFixRaw(c.NumberText, out long a) && DecimalText.TryParseFixRaw(value.NumberText, out long b) && a == b)
                        {
                            return true;
                        }
                        break;
                }
            }
            return false;
        }

        private static bool IsKnown(string[] sorted, string name)
        {
            int lo = 0, hi = sorted.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = string.CompareOrdinal(sorted[mid], name);
                if (c == 0)
                {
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
            return false;
        }

        private bool Require(JsonValue at, bool ok, string expected)
        {
            if (!ok)
            {
                Add(at, $"schéma invalide, attendu {expected}");
            }
            return ok;
        }

        private void Add(JsonValue at, string detail) => _errors.Add(at.Error(detail));
    }
}
