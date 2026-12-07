using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Core.Data;
using Sim.Tactical.MapGen;

namespace Tools.Headless
{
    /// <summary>
    /// Verbe <c>bake-map &lt;fichier.tmap&gt;</c> (T-S2-08) : génère la carte du profil et de la graine donnés, l'écrit au
    /// format <see cref="TacticalMapFile"/>, la relit et vérifie que le hash relu est le hash généré. Options :
    /// <c>--profile</c> (défaut <c>region_profile.hilly</c>), <c>--seed</c> (défaut 0), <c>--data</c> (défaut <c>data</c>).
    /// Sortie : une ligne JSON avec <c>map_hash</c> (hash de carte, celui de l'en-tête) et la taille du fichier.
    /// </summary>
    internal static class BakeMap
    {
        public const string Usage =
            "       Tools.Headless bake-map <fichier.tmap> [--profile ID] [--seed N] [--data dossier]";

        private const string DefaultProfile = "region_profile.hilly";

        public static int Run(string[] args, int start)
        {
            string? file = null, profileId = DefaultProfile, data = "data";
            ulong seed = 0;
            var seen = new List<string>();
            for (int i = start; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal))
                {
                    file = file == null ? a : throw new Program.UsageException($"argument en trop « {a} »");
                    continue;
                }
                if (seen.Contains(a))
                {
                    throw new Program.UsageException($"option en double : {a}");
                }
                seen.Add(a);
                string value = i + 1 < args.Length ? args[++i] : throw new Program.UsageException($"{a} : valeur manquante");
                switch (a)
                {
                    case "--profile":
                        profileId = value;
                        break;
                    case "--data":
                        data = value;
                        break;
                    case "--seed":
                        seed = ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong s) ? s
                            : throw new Program.UsageException($"--seed : entier décimal positif attendu, lu « {value} »");
                        break;
                    default:
                        throw new Program.UsageException($"option inconnue pour ce verbe : {a}");
                }
            }
            if (file == null)
            {
                throw new Program.UsageException("bake-map : fichier .tmap attendu");
            }
            return Bake(file, profileId, seed, data);
        }

        private static int Bake(string file, string profileId, ulong seed, string data)
        {
            GeneratedMap generated, reread;
            long bytes;
            try
            {
                string path = Path.Combine(data, "base/map/region_profiles.json").Replace('\\', '/');
                DataRegistry<RegionProfile> profiles = RegionProfile.Load(new StrictJsonReader(), File.ReadAllText(path), path);
                if (!profiles.TryGetIndex(profileId, out int index))
                {
                    return Fail($"profil inconnu : {profileId}");
                }
                generated = MapGenerator.Generate(profiles[index], seed);
                using (var output = File.Create(file))
                {
                    TacticalMapFile.Write(generated, output);
                }
                using (var input = File.OpenRead(file))
                {
                    bytes = input.Length;
                    reread = TacticalMapFile.Read(input);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonDataException)
            {
                return Fail(e.Message);
            }
            ulong hash = generated.ComputeHash();
            if (reread.ComputeHash() != hash)
            {
                return Fail("carte relue différente de la carte générée");
            }
            Console.WriteLine(new JsonOutput()
                .Add("verb", "bake-map")
                .Add("profile", profileId)
                .Add("seed", seed)
                .Add("width", generated.Map.Width)
                .Add("height", generated.Map.Height)
                .Add("format_version", TacticalMapFile.FormatVersion)
                .AddHash("map_hash", hash)
                .Add("file", file)
                .Add("bytes", bytes));
            return 0;
        }

        private static int Fail(string message)
        {
            Console.WriteLine(new JsonOutput().Add("verb", "bake-map").Add("error", message));
            return 1;
        }
    }
}
