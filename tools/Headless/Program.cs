using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Core.Data;

namespace Tools.Headless
{
    /// <summary>
    /// Point d'entrée de <c>Tools.Headless</c>. T-S1-08 : verbe <c>validate-data [dossier]</c> (défaut : <c>data</c>),
    /// une erreur par ligne « fichier:ligne:colonne: explication », code 0 si le dossier est valide, 1 sinon,
    /// 2 sur une ligne de commande incorrecte. Sortie JSON et autres verbes : T-S1-11.
    /// </summary>
    public static class Program
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static int Main(string[] args)
        {
            if (args.Length >= 1 && args.Length <= 2 && args[0] == "validate-data")
            {
                return ValidateData(args.Length == 2 ? args[1] : "data");
            }
            Console.Error.WriteLine("usage : Tools.Headless validate-data [dossier]");
            return 2;
        }

        private static int ValidateData(string root)
        {
            root = root.Replace('\\', '/').TrimEnd('/');
            if (!Directory.Exists(root))
            {
                Console.Error.WriteLine($"validate-data : dossier introuvable : {root}");
                return 1;
            }
            var paths = new List<string>();
            var texts = new List<string>();
            var messages = new List<string>();
            foreach (string file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                try
                {
                    // GetString garde un BOM éventuel (U+FEFF) : le lecteur strict le refuse avec son emplacement.
                    texts.Add(StrictUtf8.GetString(File.ReadAllBytes(file)));
                    paths.Add(rel);
                }
                catch (DecoderFallbackException)
                {
                    messages.Add($"{root}/{rel}:1:1: UTF-8 invalide");
                }
            }
            foreach (JsonDataException e in DataValidator.Validate(new StrictJsonReader(), root, paths, texts))
            {
                messages.Add(e.Message);
            }
            messages.Sort(string.CompareOrdinal);
            foreach (string m in messages)
            {
                Console.WriteLine(m);
            }
            Console.WriteLine($"validate-data : {paths.Count} fichier(s) lu(s), {messages.Count} erreur(s)");
            return messages.Count == 0 ? 0 : 1;
        }
    }
}
