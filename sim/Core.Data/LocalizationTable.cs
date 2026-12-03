using System;
using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Table de textes d'une langue (T-S1-10), chargée depuis les fichiers <c>loc/&lt;langue&gt;/&lt;nom&gt;.json</c>.
    /// Un fichier est un objet dont les membres sont des textes ou des objets : les clés hiérarchiques sont aplaties
    /// en clés à points (<c>{"ui": {"menu": {"quit": "…"}}}</c> donne <c>ui.menu.quit</c>), chaque clé suivant la forme
    /// des identifiants (<c>[a-z0-9_]</c> à points). Clés triées en ordre ordinal, recherche par dichotomie, sans
    /// allocation : le résultat ne dépend pas de l'ordre des fichiers.
    /// </summary>
    public sealed class LocalizationTable
    {
        private readonly string[] _keys;
        private readonly string[] _texts;

        private LocalizationTable(string language, string[] keys, string[] texts)
        {
            Language = language;
            _keys = keys;
            _texts = texts;
        }

        /// <summary>Code de la langue (nom du dossier de <c>loc/</c>, par exemple <c>fr</c>).</summary>
        public string Language { get; }

        /// <summary>Nombre de clés.</summary>
        public int Count => _keys.Length;

        /// <summary>Clé de rang <paramref name="index"/> en ordre ordinal.</summary>
        public string KeyAt(int index) => _keys[index];

        /// <summary>
        /// Charge les fichiers d'une langue. Lève <see cref="JsonDataException"/> à l'emplacement de la première
        /// erreur (ordre fichier, ligne, colonne) : racine non objet, texte qui n'est pas une chaîne, clé mal formée,
        /// clé en double (signalée à la seconde occurrence, même entre fichiers).
        /// </summary>
        public static LocalizationTable Load(IJsonReader reader, string language, IReadOnlyList<string> sources, IReadOnlyList<string> texts)
        {
            if (reader == null || string.IsNullOrEmpty(language) || sources == null || texts == null || sources.Count != texts.Count)
            {
                throw new ArgumentException("lecteur, langue et sources/textes de même longueur requis");
            }
            var keys = new List<string>();
            var nodes = new List<JsonValue>();
            var errors = new List<JsonDataException>();
            for (int i = 0; i < texts.Count; i++)
            {
                Flatten(reader.Parse(texts[i], sources[i]), keys, nodes, errors);
            }
            string[] keyArray = keys.ToArray();
            int[] order = StrictJsonReader.SortedIndices(keyArray);
            AddDuplicates(language, keyArray, nodes, order, errors);
            if (errors.Count > 0)
            {
                throw errors[0];
            }
            var sortedKeys = new string[order.Length];
            var sortedTexts = new string[order.Length];
            for (int k = 0; k < order.Length; k++)
            {
                sortedKeys[k] = keyArray[order[k]];
                sortedTexts[k] = nodes[order[k]].AsString();
            }
            return new LocalizationTable(language, sortedKeys, sortedTexts);
        }

        /// <summary>Texte de <paramref name="key"/>, s'il existe dans cette langue.</summary>
        public bool TryGet(string key, out string text)
        {
            int lo = 0, hi = _keys.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = string.CompareOrdinal(_keys[mid], key);
                if (c == 0)
                {
                    text = _texts[mid];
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
            text = null;
            return false;
        }

        /// <summary>Clés de <paramref name="reference"/> absentes de cette table, en ordre ordinal.</summary>
        public IReadOnlyList<string> MissingKeys(LocalizationTable reference)
        {
            if (reference == null)
            {
                throw new ArgumentNullException(nameof(reference));
            }
            var missing = new List<string>();
            for (int i = 0; i < reference._keys.Length; i++)
            {
                if (!TryGet(reference._keys[i], out _))
                {
                    missing.Add(reference._keys[i]);
                }
            }
            return missing;
        }

        /// <summary>
        /// Aplatit un fichier de localisation : ajoute chaque clé complète et son nœud texte, dans l'ordre du fichier.
        /// Les erreurs sont ajoutées à <paramref name="errors"/> (partagé avec <see cref="DataValidator"/>).
        /// </summary>
        internal static void Flatten(JsonValue doc, List<string> keys, List<JsonValue> nodes, List<JsonDataException> errors)
        {
            if (doc.Kind != JsonKind.Object)
            {
                errors.Add(doc.Error("un fichier de localisation est un objet clé → texte"));
                return;
            }
            FlattenObject(doc, null, keys, nodes, errors);
        }

        private static void FlattenObject(JsonValue obj, string prefix, List<string> keys, List<JsonValue> nodes, List<JsonDataException> errors)
        {
            for (int m = 0; m < obj.Count; m++)
            {
                string name = obj.NameAt(m);
                JsonValue value = obj.ValueAt(m);
                string key = prefix == null ? name : prefix + "." + name;
                if (!DataRegistry<int>.IsValidId(name))
                {
                    errors.Add(value.Error($"clé de localisation invalide « {name} » (attendu : snake_case à points, ex. ui.menu.quit)"));
                    continue;
                }
                if (value.Kind == JsonKind.Object)
                {
                    FlattenObject(value, key, keys, nodes, errors);
                }
                else if (value.Kind == JsonKind.String)
                {
                    keys.Add(key);
                    nodes.Add(value);
                }
                else
                {
                    errors.Add(value.Error($"texte de localisation attendu pour « {key} » (une chaîne ou un objet de clés)"));
                }
            }
        }

        /// <summary>Signale chaque clé en double (triée par <paramref name="order"/>) à sa seconde occurrence.</summary>
        internal static void AddDuplicates(string language, string[] keys, List<JsonValue> nodes, int[] order, List<JsonDataException> errors)
        {
            for (int k = 1; k < order.Length; k++)
            {
                if (keys[order[k]] == keys[order[k - 1]])
                {
                    errors.Add(nodes[order[k]].Error($"clé de localisation « {keys[order[k]]} » en double pour « {language} »"));
                }
            }
        }
    }
}
