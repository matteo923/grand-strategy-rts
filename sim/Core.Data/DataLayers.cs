using System;
using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Couches de mods (T-S1-09, ADR-004) : superpose un document de mod <c>{"entries": […]}</c> à un document de base de
    /// même forme, par identifiant. L'opération d'une entrée du mod est donnée par la méta-clé <c>"$op"</c> :
    /// <list type="bullet">
    /// <item>absente : ajout ; l'identifiant ne doit pas exister dans la base ;</item>
    /// <item><c>replace</c> : l'entrée de base est remplacée entière ;</item>
    /// <item><c>merge</c> : fusion profonde ; objets fusionnés membre à membre, toute autre valeur (tableau, scalaire,
    /// <c>null</c>) remplacée ;</item>
    /// <item><c>remove</c> : l'entrée est supprimée ; l'entrée du mod ne contient que <c>id</c> et <c>$op</c>.</item>
    /// </list>
    /// Le résultat garde les autres clés racine de la base et rend ses entrées triées par identifiant (ordre ordinal), sans
    /// <c>$op</c> : il se recharge par <see cref="DataRegistry{T}"/>, s'empile sur un autre mod et se valide comme la base.
    /// Chaque valeur garde son emplacement d'origine (fichier de base ou du mod) pour les messages d'erreur.
    /// </summary>
    public static class DataLayers
    {
        public const string OpKey = "$op";
        public const string Replace = "replace";
        public const string Merge = "merge";
        public const string Remove = "remove";

        private const string EntriesKey = "entries";
        private const string IdKey = "id";

        /// <summary>
        /// Applique <paramref name="modDoc"/> sur <paramref name="baseDoc"/> (<c>null</c> : aucun fichier de base, le mod
        /// ne peut qu'ajouter). Lève <see cref="JsonDataException"/>, localisée dans le mod, à la première entrée fautive.
        /// </summary>
        public static JsonValue Apply(JsonValue baseDoc, JsonValue modDoc)
        {
            if (modDoc == null)
            {
                throw new ArgumentNullException(nameof(modDoc));
            }
            JsonValue modList = ModEntries(modDoc);

            JsonValue[] baseEntries = baseDoc == null ? new JsonValue[0] : Entries(baseDoc);
            string[] baseIds = IdsOf(baseEntries, out JsonValue[] baseIdNodes);
            int[] baseOrder = StrictJsonReader.SortedIndices(baseIds);
            int baseDuplicate = StrictJsonReader.FirstDuplicate(baseIds, baseOrder);
            if (baseDuplicate >= 0)
            {
                throw baseIdNodes[baseDuplicate].Error($"identifiant « {baseIds[baseDuplicate]} » en double dans la base");
            }

            var modEntries = new JsonValue[modList.Count];
            for (int i = 0; i < modEntries.Length; i++)
            {
                modEntries[i] = modList[i];
            }
            string[] modIds = IdsOf(modEntries, out JsonValue[] modIdNodes);
            int[] modOrder = StrictJsonReader.SortedIndices(modIds);
            int modDuplicate = StrictJsonReader.FirstDuplicate(modIds, modOrder);
            if (modDuplicate >= 0)
            {
                throw modIdNodes[modDuplicate].Error($"identifiant « {modIds[modDuplicate]} » en double dans le mod");
            }

            var current = (JsonValue[])baseEntries.Clone();
            var added = new List<JsonValue>();
            for (int i = 0; i < modEntries.Length; i++)
            {
                JsonValue entry = modEntries[i];
                string id = modIds[i];
                if (!DataRegistry<int>.IsValidId(id))
                {
                    throw modIdNodes[i].Error($"identifiant invalide « {id} » (attendu : snake_case à points, ex. unit.ger.panzer_iv_f2)");
                }
                string op = OpOf(entry);
                CheckNoNestedOp(entry, true);
                int target = Find(baseIds, baseOrder, id);
                if (op == null)
                {
                    if (target >= 0)
                    {
                        throw entry.Error($"« {id} » existe déjà dans la base : préciser « {OpKey} » ({Replace} ou {Merge})");
                    }
                    added.Add(entry);
                    continue;
                }
                if (target < 0)
                {
                    throw entry.Error($"« {OpKey} »: « {op} » sur « {id} », absent de la base");
                }
                if (op == Remove)
                {
                    if (entry.Count != 2)
                    {
                        throw entry.Error($"une entrée « {Remove} » ne contient que « {IdKey} » et « {OpKey} »");
                    }
                    current[target] = null;
                }
                else if (op == Replace)
                {
                    current[target] = WithoutOp(entry);
                }
                else
                {
                    current[target] = MergeObjects(baseEntries[target], entry);
                }
            }

            var result = new List<JsonValue>();
            for (int k = 0; k < current.Length; k++)
            {
                if (current[k] != null)
                {
                    result.Add(current[k]);
                }
            }
            for (int k = 0; k < added.Count; k++)
            {
                result.Add(WithoutOp(added[k]));
            }
            JsonValue[] resultArray = result.ToArray();
            string[] resultIds = IdsOf(resultArray, out _);
            int[] resultOrder = StrictJsonReader.SortedIndices(resultIds);
            var sorted = new JsonValue[resultArray.Length];
            for (int k = 0; k < sorted.Length; k++)
            {
                sorted[k] = resultArray[resultOrder[k]];
            }

            if (baseDoc == null)
            {
                JsonValue list = JsonValue.CreateArray(modList.Source, modList.Line, modList.Column, sorted);
                return JsonValue.CreateObject(modDoc.Source, modDoc.Line, modDoc.Column, new[] { EntriesKey }, new[] { list }, new[] { 0 });
            }
            JsonValue baseList = baseDoc.Get(EntriesKey);
            var names = new string[baseDoc.Count];
            var values = new JsonValue[baseDoc.Count];
            for (int m = 0; m < names.Length; m++)
            {
                names[m] = baseDoc.NameAt(m);
                values[m] = names[m] == EntriesKey
                    ? JsonValue.CreateArray(baseList.Source, baseList.Line, baseList.Column, sorted)
                    : baseDoc.ValueAt(m);
            }
            return JsonValue.CreateObject(baseDoc.Source, baseDoc.Line, baseDoc.Column, names, values, StrictJsonReader.SortedIndices(names));
        }

        /// <summary>Tableau <c>entries</c> d'un mod : la racine n'a pas d'autre clé.</summary>
        private static JsonValue ModEntries(JsonValue modDoc)
        {
            if (modDoc.Kind != JsonKind.Object)
            {
                throw modDoc.Error($"un fichier de mod est un objet {{\"{EntriesKey}\": […]}}");
            }
            JsonValue list = modDoc.Get(EntriesKey);
            if (list.Kind != JsonKind.Array || modDoc.Count != 1)
            {
                throw modDoc.Error($"un fichier de mod ne contient que « {EntriesKey} », un tableau d'objets");
            }
            return list;
        }

        private static JsonValue[] Entries(JsonValue doc)
        {
            JsonValue list = doc.Get(EntriesKey);
            if (list.Kind != JsonKind.Array)
            {
                throw list.Error($"« {EntriesKey} » doit être un tableau d'objets");
            }
            var entries = new JsonValue[list.Count];
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i] = list[i];
            }
            return entries;
        }

        private static string[] IdsOf(JsonValue[] entries, out JsonValue[] idNodes)
        {
            var ids = new string[entries.Length];
            idNodes = new JsonValue[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].Kind != JsonKind.Object)
                {
                    throw entries[i].Error("une entrée doit être un objet");
                }
                idNodes[i] = entries[i].Get(IdKey);
                ids[i] = idNodes[i].AsString();
            }
            return ids;
        }

        /// <summary>Opération de l'entrée, <c>null</c> pour un ajout.</summary>
        private static string OpOf(JsonValue entry)
        {
            if (!entry.TryGet(OpKey, out JsonValue op))
            {
                return null;
            }
            string text = op.Kind == JsonKind.String ? op.AsString() : null;
            if (text != Replace && text != Merge && text != Remove)
            {
                string found = text ?? JsonValue.Describe(op.Kind);
                throw op.Error($"« {OpKey} » vaut « {Replace} », « {Merge} » ou « {Remove} », trouvé « {found} »");
            }
            return text;
        }

        /// <summary><c>$op</c> n'est permis qu'au premier niveau d'une entrée.</summary>
        private static void CheckNoNestedOp(JsonValue value, bool isEntry)
        {
            if (value.Kind == JsonKind.Array)
            {
                for (int i = 0; i < value.Count; i++)
                {
                    CheckNoNestedOp(value[i], false);
                }
            }
            else if (value.Kind == JsonKind.Object)
            {
                if (!isEntry && value.TryGet(OpKey, out _))
                {
                    throw value.Error($"« {OpKey} » n'est permis qu'au premier niveau d'une entrée");
                }
                for (int i = 0; i < value.Count; i++)
                {
                    CheckNoNestedOp(value.ValueAt(i), false);
                }
            }
        }

        private static JsonValue WithoutOp(JsonValue entry)
        {
            if (!entry.TryGet(OpKey, out _))
            {
                return entry;
            }
            var names = new List<string>();
            var values = new List<JsonValue>();
            for (int m = 0; m < entry.Count; m++)
            {
                if (entry.NameAt(m) != OpKey)
                {
                    names.Add(entry.NameAt(m));
                    values.Add(entry.ValueAt(m));
                }
            }
            return Build(entry, names, values);
        }

        /// <summary>Fusion profonde : membres de la base dans leur ordre, puis membres nouveaux du mod dans le leur.</summary>
        private static JsonValue MergeObjects(JsonValue baseValue, JsonValue modValue)
        {
            var names = new List<string>();
            var values = new List<JsonValue>();
            for (int m = 0; m < baseValue.Count; m++)
            {
                string name = baseValue.NameAt(m);
                JsonValue value = baseValue.ValueAt(m);
                if (modValue.TryGet(name, out JsonValue over))
                {
                    value = value.Kind == JsonKind.Object && over.Kind == JsonKind.Object ? MergeObjects(value, over) : over;
                }
                names.Add(name);
                values.Add(value);
            }
            for (int m = 0; m < modValue.Count; m++)
            {
                string name = modValue.NameAt(m);
                if (name != OpKey && !baseValue.TryGet(name, out _))
                {
                    names.Add(name);
                    values.Add(modValue.ValueAt(m));
                }
            }
            return Build(baseValue, names, values);
        }

        private static JsonValue Build(JsonValue at, List<string> names, List<JsonValue> values)
        {
            string[] nameArray = names.ToArray();
            return JsonValue.CreateObject(at.Source, at.Line, at.Column, nameArray, values.ToArray(), StrictJsonReader.SortedIndices(nameArray));
        }

        private static int Find(string[] names, int[] order, string name)
        {
            int lo = 0, hi = order.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int c = string.CompareOrdinal(names[order[mid]], name);
                if (c == 0)
                {
                    return order[mid];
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
            return -1;
        }
    }
}
