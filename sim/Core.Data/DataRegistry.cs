using System;
using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Registre d'un type de données (armes, unités…) chargé depuis des documents JSON de la forme
    /// <c>{"entries": [{"id": "weapon.ger.mg_34", …}, …]}</c>. Les identifiants (<c>snake_case</c> à points, ADR-004)
    /// sont triés en ordre ordinal au chargement : l'indice d'une entrée est son rang, identique quel que soit l'ordre
    /// des fichiers et des entrées. Accès par indice en O(1), par identifiant en O(log n), sans allocation.
    /// </summary>
    public sealed class DataRegistry<T>
    {
        private const string EntriesKey = "entries";
        private const string IdKey = "id";

        private readonly string[] _ids;
        private readonly T[] _items;

        private DataRegistry(string[] ids, T[] items)
        {
            _ids = ids;
            _items = items;
        }

        public int Count => _items.Length;

        /// <summary>Entrée de rang <paramref name="index"/>.</summary>
        public T this[int index] => _items[index];

        /// <summary>Identifiant de l'entrée de rang <paramref name="index"/>.</summary>
        public string IdAt(int index) => _ids[index];

        /// <summary>Lit un document avec <paramref name="reader"/> et construit le registre.</summary>
        public static DataRegistry<T> Load(IJsonReader reader, string text, string source, Func<JsonValue, T> parseEntry)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return FromDocuments(new[] { reader.Parse(text, source) }, parseEntry);
        }

        /// <summary>
        /// Construit le registre à partir de documents déjà lus. <paramref name="parseEntry"/> reçoit chaque objet
        /// d'entrée (identifiant compris), dans l'ordre des identifiants ; ses <see cref="JsonDataException"/> remontent.
        /// </summary>
        public static DataRegistry<T> FromDocuments(IReadOnlyList<JsonValue> documents, Func<JsonValue, T> parseEntry)
        {
            if (documents == null)
            {
                throw new ArgumentNullException(nameof(documents));
            }
            if (parseEntry == null)
            {
                throw new ArgumentNullException(nameof(parseEntry));
            }
            var ids = new List<string>();
            var entries = new List<JsonValue>();
            var idNodes = new List<JsonValue>();
            for (int d = 0; d < documents.Count; d++)
            {
                JsonValue list = documents[d].Get(EntriesKey);
                if (list.Kind != JsonKind.Array)
                {
                    throw list.Error($"« {EntriesKey} » doit être un tableau d'objets");
                }
                for (int i = 0; i < list.Count; i++)
                {
                    JsonValue entry = list[i];
                    if (entry.Kind != JsonKind.Object)
                    {
                        throw entry.Error("une entrée doit être un objet");
                    }
                    JsonValue id = entry.Get(IdKey);
                    string text = id.AsString();
                    if (!IsValidId(text))
                    {
                        throw id.Error($"identifiant invalide « {text} » (attendu : snake_case à points, ex. unit.ger.panzer_iv_f2)");
                    }
                    ids.Add(text);
                    idNodes.Add(id);
                    entries.Add(entry);
                }
            }

            string[] idArray = ids.ToArray();
            int[] order = StrictJsonReader.SortedIndices(idArray);
            int duplicate = StrictJsonReader.FirstDuplicate(idArray, order);
            if (duplicate >= 0)
            {
                JsonValue first = idNodes[ids.IndexOf(idArray[duplicate])];
                throw idNodes[duplicate].Error(
                    $"identifiant « {idArray[duplicate]} » en double (déjà défini en {first.Source}:{first.Line}:{first.Column})");
            }

            var sortedIds = new string[order.Length];
            var items = new T[order.Length];
            for (int k = 0; k < order.Length; k++)
            {
                sortedIds[k] = idArray[order[k]];
                items[k] = parseEntry(entries[order[k]]);
            }
            return new DataRegistry<T>(sortedIds, items);
        }

        /// <summary>Rang de <paramref name="id"/>, par dichotomie ordinale.</summary>
        public bool TryGetIndex(string id, out int index)
        {
            int lo = 0, hi = _ids.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = string.CompareOrdinal(_ids[mid], id);
                if (c == 0)
                {
                    index = mid;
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
            index = -1;
            return false;
        }

        /// <summary>Rang de <paramref name="id"/> ; <see cref="KeyNotFoundException"/> s'il est inconnu.</summary>
        public int IndexOf(string id)
        {
            if (!TryGetIndex(id, out int index))
            {
                throw new KeyNotFoundException($"identifiant inconnu : {id}");
            }
            return index;
        }

        /// <summary>Segments non vides de <c>[a-z0-9_]</c> séparés par des points.</summary>
        internal static bool IsValidId(string id)
        {
            if (id.Length == 0 || id[0] == '.' || id[id.Length - 1] == '.')
            {
                return false;
            }
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || (c == '.' && id[i - 1] != '.');
                if (!ok)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
