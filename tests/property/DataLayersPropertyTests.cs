// T-S1-09 : propriétés des couches de mods. Pour une base et un mod tirés au hasard (ajouts, remplacements, fusions,
// suppressions), le résultat est trié par identifiant, ne dépend pas de l'ordre des entrées du mod et contient
// exactement les identifiants attendus. Valeurs jouets, pas des données de jeu.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Core.Data;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class DataLayersPropertyTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();
        private static readonly string[] Ops = { "replace", "merge", "remove" };

        private static string Doc(IEnumerable<string> entries) => "{\"entries\": [" + string.Join(", ", entries) + "]}";

        private static string Ids(JsonValue doc)
        {
            JsonValue list = doc.Get("entries");
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                sb.Append(list[i].Get("id").AsString()).Append('=').Append(list[i].TryGet("v", out JsonValue v) ? v.NumberText : "-").Append(';');
            }
            return sb.ToString();
        }

        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool Apply_ModAleatoire_ResultatTrieIndependantDeLOrdre(byte[] baseKeys, byte[] modKeys, int rotation)
        {
            int[] inBase = (baseKeys ?? new byte[0]).Select(b => b % 40).Distinct().ToArray();
            int[] inMod = (modKeys ?? new byte[0]).Select(b => b % 40).Distinct().ToArray();
            var baseEntries = inBase.Select(k => $"{{\"id\": \"t.k{k}\", \"v\": {k}}}");
            var modEntries = new List<string>();
            var expected = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            foreach (int k in inBase)
            {
                expected["t.k" + k] = k.ToString();
            }
            foreach (int k in inMod)
            {
                string id = "t.k" + k;
                if (!inBase.Contains(k))
                {
                    modEntries.Add($"{{\"id\": \"{id}\", \"v\": {k + 100}}}");
                    expected[id] = (k + 100).ToString();
                    continue;
                }
                string op = Ops[k % 3];
                modEntries.Add(op == "remove" ? $"{{\"id\": \"{id}\", \"$op\": \"remove\"}}" : $"{{\"id\": \"{id}\", \"$op\": \"{op}\", \"v\": {k + 200}}}");
                if (op == "remove")
                {
                    expected.Remove(id);
                }
                else
                {
                    expected[id] = (k + 200).ToString();
                }
            }
            string want = string.Concat(expected.Select(p => p.Key + "=" + p.Value + ";"));
            int n = modEntries.Count == 0 ? 0 : (int)((uint)rotation % (uint)modEntries.Count);
            var rotated = modEntries.Skip(n).Concat(modEntries.Take(n));
            JsonValue b = Reader.Parse(Doc(baseEntries), "base/x/t.json");
            string r1 = Ids(DataLayers.Apply(b, Reader.Parse(Doc(modEntries), "mods/m/x/t.json")));
            string r2 = Ids(DataLayers.Apply(b, Reader.Parse(Doc(rotated), "mods/m/x/t.json")));
            return r1 == want && r2 == want;
        }
    }
}
