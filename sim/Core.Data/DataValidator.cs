using System;
using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Validation d'un dossier de données (T-S1-08, verbe <c>validate-data</c>). Chemins relatifs au dossier, séparés
    /// par <c>/</c> : <c>schemas/&lt;nom&gt;.schema.json</c> (sous-ensemble de JSON Schema 2020-12, voir
    /// <see cref="SchemaValidator"/>), <c>base/&lt;domaine&gt;/&lt;nom&gt;.json</c> (validé par le schéma de même nom),
    /// <c>loc/&lt;langue&gt;/&lt;nom&gt;.json</c> (objet clé → texte, clés hiérarchiques, voir <see cref="LocalizationTable"/>).
    /// Vérifie le JSON strict, le schéma, la forme et l'unicité des identifiants (<c>entries[].id</c>, sur tout le
    /// dossier), les références croisées (<c>x-ref</c>), les bornes et la présence de chaque clé <c>x-loc</c> et de
    /// chaque clé anglaise dans toutes les langues. Rend toutes les erreurs, triées
    /// par fichier, ligne, colonne : le résultat ne dépend pas de l'ordre des fichiers fournis.
    /// Mods (T-S1-09) : <c>mods/&lt;id&gt;/&lt;domaine&gt;/&lt;nom&gt;.json</c> est superposé par <see cref="DataLayers"/> à
    /// <c>base/&lt;domaine&gt;/&lt;nom&gt;.json</c> (ou ajouté s'il n'existe pas), mods pris dans l'ordre ordinal de leur
    /// identifiant ; c'est le résultat fusionné qui est validé.
    /// </summary>
    public static class DataValidator
    {
        private const string SchemaSuffix = ".schema.json";
        private const string JsonSuffix = ".json";

        public static IReadOnlyList<JsonDataException> Validate(IJsonReader reader, string root, IReadOnlyList<string> paths, IReadOnlyList<string> texts)
        {
            if (reader == null || root == null || paths == null || texts == null || paths.Count != texts.Count)
            {
                throw new ArgumentException("lecteur, dossier et chemins/textes de même longueur requis");
            }
            var errors = new List<JsonDataException>();
            var schemas = new SchemaValidator(errors);
            var schemaNames = new List<string>();
            var schemaDocs = new List<JsonValue>();
            var dataNames = new List<string>();
            var dataDocs = new List<JsonValue>();
            var dataKeys = new List<string>();
            var modKeys = new List<string>();
            var modDocs = new List<JsonValue>();
            var locLangs = new List<string>();
            var locDocs = new List<JsonValue>();

            var pathArray = new string[paths.Count];
            for (int i = 0; i < pathArray.Length; i++)
            {
                pathArray[i] = paths[i];
            }
            int[] order = StrictJsonReader.SortedIndices(pathArray);
            for (int k = 0; k < order.Length; k++)
            {
                string path = pathArray[order[k]];
                string source = root + "/" + path;
                string[] parts = path.Split('/');
                bool isSchema = parts.Length == 2 && parts[0] == "schemas" && parts[1].EndsWith(SchemaSuffix, StringComparison.Ordinal);
                bool isData = parts.Length == 3 && parts[0] == "base" && parts[2].EndsWith(JsonSuffix, StringComparison.Ordinal);
                bool isLoc = parts.Length == 3 && parts[0] == "loc" && parts[2].EndsWith(JsonSuffix, StringComparison.Ordinal);
                bool isMod = parts.Length == 4 && parts[0] == "mods" && DataRegistry<int>.IsValidId(parts[1])
                    && parts[3].EndsWith(JsonSuffix, StringComparison.Ordinal);
                if (!isSchema && !isData && !isLoc && !isMod)
                {
                    errors.Add(new JsonDataException(source, 1, 1,
                        "emplacement non prévu : attendu base/<domaine>/<nom>.json, mods/<id>/<domaine>/<nom>.json, "
                        + "schemas/<nom>.schema.json ou loc/<langue>/<nom>.json"));
                    continue;
                }
                JsonValue doc;
                try
                {
                    doc = reader.Parse(texts[order[k]], source);
                }
                catch (JsonDataException e)
                {
                    errors.Add(e);
                    continue;
                }
                if (isSchema)
                {
                    if (schemas.CheckSchema(doc))
                    {
                        schemaNames.Add(parts[1].Substring(0, parts[1].Length - SchemaSuffix.Length));
                        schemaDocs.Add(doc);
                    }
                }
                else if (isData)
                {
                    dataNames.Add(parts[2].Substring(0, parts[2].Length - JsonSuffix.Length));
                    dataKeys.Add(parts[1] + "/" + parts[2]);
                    dataDocs.Add(doc);
                }
                else if (isMod)
                {
                    modKeys.Add(parts[2] + "/" + parts[3]);
                    modDocs.Add(doc);
                }
                else
                {
                    locLangs.Add(parts[1]);
                    locDocs.Add(doc);
                }
            }

            ApplyMods(modKeys, modDocs, dataKeys, dataNames, dataDocs, errors);

            string[] schemaArray = schemaNames.ToArray();
            int[] schemaOrder = StrictJsonReader.SortedIndices(schemaArray);
            for (int d = 0; d < dataDocs.Count; d++)
            {
                int s = Find(schemaArray, schemaOrder, dataNames[d]);
                if (s < 0)
                {
                    errors.Add(dataDocs[d].Error($"aucun schéma valide « schemas/{dataNames[d]}{SchemaSuffix} » pour ce fichier"));
                    continue;
                }
                schemas.Validate(schemaDocs[s], dataDocs[d]);
            }

            string[] ids = CollectIds(dataDocs, errors, out int[] idOrder);
            CheckReferences(schemas.References, ids, idOrder, errors);
            CheckLocalization(locLangs, locDocs, schemas.LocKeys, errors);

            errors.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.Source, b.Source);
                if (c == 0)
                {
                    c = a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column);
                }
                return c != 0 ? c : string.CompareOrdinal(a.Detail, b.Detail);
            });
            return errors;
        }

        /// <summary>
        /// Superpose chaque mod (dans l'ordre des chemins triés, donc de l'identifiant du mod) au document de base de même
        /// <c>&lt;domaine&gt;/&lt;nom&gt;</c>, ou l'ajoute comme nouveau document. Un mod fautif est signalé et ignoré.
        /// </summary>
        private static void ApplyMods(List<string> modKeys, List<JsonValue> modDocs, List<string> dataKeys, List<string> dataNames,
            List<JsonValue> dataDocs, List<JsonDataException> errors)
        {
            for (int m = 0; m < modDocs.Count; m++)
            {
                int d = dataKeys.IndexOf(modKeys[m]);
                try
                {
                    JsonValue merged = DataLayers.Apply(d >= 0 ? dataDocs[d] : null, modDocs[m]);
                    if (d >= 0)
                    {
                        dataDocs[d] = merged;
                    }
                    else
                    {
                        string file = modKeys[m].Substring(modKeys[m].IndexOf('/') + 1);
                        dataKeys.Add(modKeys[m]);
                        dataNames.Add(file.Substring(0, file.Length - JsonSuffix.Length));
                        dataDocs.Add(merged);
                    }
                }
                catch (JsonDataException e)
                {
                    errors.Add(e);
                }
            }
        }

        /// <summary>Identifiants <c>entries[].id</c> de tous les documents, forme vérifiée, doublons signalés.</summary>
        private static string[] CollectIds(List<JsonValue> docs, List<JsonDataException> errors, out int[] order)
        {
            var ids = new List<string>();
            var nodes = new List<JsonValue>();
            for (int d = 0; d < docs.Count; d++)
            {
                if (docs[d].Kind != JsonKind.Object || !docs[d].TryGet("entries", out JsonValue list) || list.Kind != JsonKind.Array)
                {
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Kind != JsonKind.Object || !list[i].TryGet("id", out JsonValue id) || id.Kind != JsonKind.String)
                    {
                        continue;
                    }
                    if (!DataRegistry<int>.IsValidId(id.AsString()))
                    {
                        errors.Add(id.Error($"identifiant invalide « {id.AsString()} » (attendu : snake_case à points, ex. unit.ger.panzer_iv_f2)"));
                        continue;
                    }
                    ids.Add(id.AsString());
                    nodes.Add(id);
                }
            }
            string[] array = ids.ToArray();
            order = StrictJsonReader.SortedIndices(array);
            for (int k = 1; k < order.Length; k++)
            {
                if (array[order[k]] == array[order[k - 1]])
                {
                    int first = k - 1;
                    while (first > 0 && array[order[first - 1]] == array[order[k]])
                    {
                        first--;
                    }
                    JsonValue f = nodes[order[first]];
                    errors.Add(nodes[order[k]].Error($"identifiant « {array[order[k]]} » en double (déjà défini en {f.Source}:{f.Line}:{f.Column})"));
                }
            }
            return array;
        }

        private static void CheckReferences(List<KeyValuePair<JsonValue, string>> references, string[] ids, int[] order, List<JsonDataException> errors)
        {
            for (int i = 0; i < references.Count; i++)
            {
                string id = references[i].Key.AsString();
                string type = references[i].Value;
                if (Find(ids, order, id) < 0 || !id.StartsWith(type + ".", StringComparison.Ordinal))
                {
                    errors.Add(references[i].Key.Error($"référence inconnue « {id} » : aucune entrée « {type}.* » de ce nom dans les données"));
                }
            }
        }

        /// <summary>
        /// Langues (dossiers de <c>loc/</c>, consécutifs car triés), clés hiérarchiques aplaties (T-S1-10) et présence
        /// dans chaque langue de chaque clé <c>x-loc</c> et de chaque clé de la langue de repli <c>en</c>. Une clé
        /// présente dans une autre langue mais absente de l'anglais n'est pas signalée ici (clé inutilisée, T-S40-04).
        /// </summary>
        private static void CheckLocalization(List<string> langs, List<JsonValue> docs, List<JsonValue> keys, List<JsonDataException> errors)
        {
            var langNames = new List<string>();
            var langKeys = new List<string[]>();
            var langNodes = new List<List<JsonValue>>();
            var langOrders = new List<int[]>();
            int start = 0;
            while (start < docs.Count)
            {
                int end = start;
                var names = new List<string>();
                var nodes = new List<JsonValue>();
                for (; end < docs.Count && langs[end] == langs[start]; end++)
                {
                    LocalizationTable.Flatten(docs[end], names, nodes, errors);
                }
                string[] array = names.ToArray();
                int[] order = StrictJsonReader.SortedIndices(array);
                LocalizationTable.AddDuplicates(langs[start], array, nodes, order, errors);
                langNames.Add(langs[start]);
                langKeys.Add(array);
                langNodes.Add(nodes);
                langOrders.Add(order);
                start = end;
            }

            var required = new List<JsonValue>(keys);
            var requiredNames = new List<string>();
            for (int i = 0; i < keys.Count; i++)
            {
                requiredNames.Add(keys[i].AsString());
            }
            string[] locKeyArray = requiredNames.ToArray();
            int[] locKeyOrder = StrictJsonReader.SortedIndices(locKeyArray);
            int fallback = langNames.IndexOf(Localizer.FallbackLanguage);
            if (fallback < 0 && docs.Count > 0)
            {
                errors.Add(new JsonDataException(docs[0].Source, 1, 1,
                    $"langue de repli « {Localizer.FallbackLanguage} » absente : loc/{Localizer.FallbackLanguage}/ est obligatoire"));
            }
            else if (fallback >= 0)
            {
                int[] order = langOrders[fallback];
                for (int k = 0; k < order.Length; k++)
                {
                    string key = langKeys[fallback][order[k]];
                    if ((k == 0 || key != langKeys[fallback][order[k - 1]]) && Find(locKeyArray, locKeyOrder, key) < 0)
                    {
                        required.Add(langNodes[fallback][order[k]]);
                        requiredNames.Add(key);
                    }
                }
            }

            for (int i = 0; i < required.Count; i++)
            {
                string key = requiredNames[i];
                if (langNames.Count == 0)
                {
                    errors.Add(required[i].Error($"clé de localisation « {key} » : aucune langue dans loc/"));
                }
                for (int l = 0; l < langNames.Count; l++)
                {
                    if (Find(langKeys[l], langOrders[l], key) < 0)
                    {
                        errors.Add(required[i].Error($"clé de localisation « {key} » absente en « {langNames[l]} »"));
                    }
                }
            }
        }

        /// <summary>Indice d'origine de <paramref name="name"/> dans <paramref name="names"/> (trié par <paramref name="order"/>), ou -1.</summary>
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
