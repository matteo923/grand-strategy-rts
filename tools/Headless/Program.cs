using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Core.Data;
using Core.Math;
using Core.Sim;

namespace Tools.Headless
{
    /// <summary>
    /// Point d'entrée de <c>Tools.Headless</c> (T-S1-08, T-S1-11). Verbes :
    /// <c>validate-data [dossier]</c> ; <c>hash</c> et <c>bench</c> [<c>--seed</c> <c>--ticks</c> <c>--entities</c>
    /// <c>--threads</c>] ; <c>replay record &lt;fichier&gt;</c> [mêmes options] ; <c>replay verify &lt;fichier&gt;</c>
    /// [<c>--entities</c> <c>--threads</c>]. <c>bench</c> accepte aussi <c>--repeat</c> (T-S1-13, défaut 1) ;
    /// <c>hash</c>, <c>--reload-at K</c> (clôture S1 : snapshot au tick K rechargé dans un monde neuf). <c>--threads</c> (T-S1-12, défaut 1) ne change que la vitesse, jamais le hash.
    /// Une ligne JSON sur la sortie standard (<see cref="JsonOutput"/>) ; code 0 (succès), 1 (échec : données
    /// invalides, replay divergent ou illisible), 2 (ligne de commande incorrecte, message sur la sortie d'erreur).
    /// <c>export-overlay &lt;calque&gt; &lt;fichier.png&gt;</c> (T-S2-07, <see cref="ExportOverlay"/>) ;
    /// <c>bake-map &lt;fichier.tmap&gt;</c> (T-S2-08, <see cref="BakeMap"/>).
    /// <c>simulate duel &lt;scénario&gt;</c> (T-S4-09, <see cref="SimulateDuel"/>) ; <c>simulate vehicle-duel &lt;scénario&gt;</c> (T-S5-10, <see cref="SimulateVehicleDuel"/>).
    /// Seul <c>bench</c> lit une horloge, pour mesurer : jamais pour simuler.
    /// </summary>
    public static class Program
    {
        // Paramètres de l'outil (pas des valeurs de jeu) : simulation jouet de 100 000 entités (objectif du
        // sprint S1), un point de contrôle de hash tous les 100 ticks (ch. 3), une commande tous les 10 ticks.
        private const int DefaultEntities = 100_000;
        private const long DefaultTicks = 100;
        private const int CheckpointInterval = 100;
        private const int CommandEvery = 10;

        private const string Usage =
            "usage : Tools.Headless validate-data [dossier]\n"
            + "       Tools.Headless hash [--seed N] [--ticks N] [--entities N] [--threads N] [--reload-at K]\n"
            + "       Tools.Headless bench [--seed N] [--ticks N] [--entities N] [--threads N] [--repeat N]\n"
            + "       Tools.Headless replay record <fichier> [--seed N] [--ticks N] [--entities N] [--threads N]\n"
            + "       Tools.Headless replay verify <fichier> [--entities N] [--threads N]\n"
            + ExportOverlay.Usage + "\n"
            + BakeMap.Usage + "\n"
            + SimulateDuel.Usage + "\n"
            + SimulateVehicleDuel.Usage;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                return Run(args);
            }
            catch (UsageException e)
            {
                Console.Error.WriteLine($"Tools.Headless : {e.Message}");
                Console.Error.WriteLine(Usage);
                return 2;
            }
        }

        private static int Run(string[] args)
        {
            string verb = args.Length > 0 ? args[0] : throw new UsageException("verbe manquant");
            switch (verb)
            {
                case "validate-data":
                    var vd = Options.Parse(args, 1, 1);
                    return ValidateData(vd.Positional.Count == 1 ? vd.Positional[0] : "data");
                case "hash":
                    return Hash(Options.Parse(args, 1, 0, "--seed", "--ticks", "--entities", "--threads", "--reload-at"));
                case "bench":
                    return Bench(Options.Parse(args, 1, 0, "--seed", "--ticks", "--entities", "--threads", "--repeat"));
                case "replay":
                    string sub = args.Length > 1 ? args[1] : throw new UsageException("replay : record ou verify attendu");
                    if (sub == "record")
                    {
                        return Record(Options.Parse(args, 2, 1, "--seed", "--ticks", "--entities", "--threads"));
                    }
                    if (sub == "verify")
                    {
                        return Verify(Options.Parse(args, 2, 1, "--entities", "--threads"));
                    }
                    throw new UsageException($"replay : sous-verbe inconnu « {sub} »");
                case "export-overlay":
                    return ExportOverlay.Run(args, 1);
                case "bake-map":
                    return BakeMap.Run(args, 1);
                case "simulate":
                    return args.Length > 1 && args[1] == "vehicle-duel" ? SimulateVehicleDuel.Run(args, 1) : SimulateDuel.Run(args, 1);
                default:
                    throw new UsageException($"verbe inconnu « {verb} »");
            }
        }

        private static int Hash(Options o)
        {
            var world = Play(o, out _);
            var output = Describe("hash", o);
            if (o.ReloadAt > 0 && o.ReloadAt < o.Ticks)
            {
                output.Add("reload_at", o.ReloadAt);
            }
            Console.WriteLine(output.AddHash("hash", world.Hash()));
            return 0;
        }

        /// <summary>
        /// T-S1-13 : <c>--repeat N</c> joue N parties dans le même processus et garde la plus courte (le bruit de la
        /// machine ne fait que ralentir) ; les N hashs doivent être égaux.
        /// </summary>
        private static int Bench(Options o)
        {
            long elapsed100ns = long.MaxValue;
            ulong hash = 0;
            for (int i = 0; i < o.Repeat; i++)
            {
                var stopwatch = Stopwatch.StartNew();
                var world = Play(o, out _);
                stopwatch.Stop();
                elapsed100ns = System.Math.Min(elapsed100ns, System.Math.Max(1, stopwatch.Elapsed.Ticks));
                ulong h = world.Hash();
                if (i > 0 && h != hash)
                {
                    return Fail("bench", $"partie {i + 1} : hash différent de la première");
                }
                hash = h;
            }
            Console.WriteLine(Describe("bench", o)
                .Add("repeat", o.Repeat)
                .AddHash("hash", hash)
                .Add("elapsed_us", System.Math.Max(1, elapsed100ns / 10))
                .Add("ns_per_tick", System.Math.Max(1, elapsed100ns * 100 / System.Math.Max(1, o.Ticks))));
            return 0;
        }

        private static int Record(Options o)
        {
            string path = o.Positional.Count == 1 ? o.Positional[0] : throw new UsageException("replay record : fichier attendu");
            var world = Play(o, out Replay replay);
            try
            {
                using var file = File.Create(path);
                replay.Write(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Fail("replay", e.Message);
            }
            Console.WriteLine(Describe("replay", o)
                .Add("file", path)
                .Add("commands", replay.Commands.Count)
                .Add("checkpoints", replay.Checkpoints.Count)
                .AddHash("hash", world.Hash()));
            return 0;
        }

        private static int Verify(Options o)
        {
            string path = o.Positional.Count == 1 ? o.Positional[0] : throw new UsageException("replay verify : fichier attendu");
            Replay replay;
            try
            {
                using var file = File.OpenRead(path);
                replay = Replay.Read(file);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                return Fail("replay", $"{path} : {e.Message}");
            }
            var world = new ToyWorld(replay.Header.Seed, o.Entities, o.Threads);
            ReplayVerdict v = SimRunner.Verify(replay, world, ToyWorld.Version, ToyWorld.DataHash(o.Entities));
            Console.WriteLine(new JsonOutput()
                .Add("verb", "replay")
                .Add("file", path)
                .Add("seed", replay.Header.Seed)
                .Add("entities", o.Entities)
                .Add("threads", o.Threads)
                .Add("status", v.Status.ToString())
                .Add("tick", v.Tick)
                .AddHash("expected", v.Expected)
                .AddHash("actual", v.Actual));
            return v.IsOk ? 0 : 1;
        }

        /// <summary>
        /// Joue <c>--ticks</c> ticks de la simulation jouet au plus vite, en enregistrant le replay : une commande de
        /// téléportation tous les <see cref="CommandEvery"/> ticks, tirée sur le flux <c>commandes</c> de la graine.
        /// </summary>
        private static ToyWorld Play(Options o, out Replay replay)
        {
            var world = new ToyWorld(o.Seed, o.Entities, o.Threads);
            var queue = new CommandQueue((int)System.Math.Min(int.MaxValue, o.Ticks / CommandEvery + 1));
            var rng = Pcg32.ForStream(o.Seed, "commandes");
            int sequence = 0;
            for (long t = 0; t < o.Ticks; t += CommandEvery)
            {
                long entity = rng.NextUInt((uint)o.Entities);
                long x = rng.NextUInt(ToyWorld.WorldSize);
                long y = rng.NextUInt(ToyWorld.WorldSize);
                queue.Enqueue(new Command(t, 0, sequence++, ToyWorld.TeleportCommand, entity, x, y, 0));
            }
            var runner = new SimRunner(world, queue, 1);
            replay = new Replay(new ReplayHeader(ToyWorld.Version, ToyWorld.DataHash(o.Entities), o.Seed, CheckpointInterval));
            if (o.ReloadAt > 0 && o.ReloadAt < o.Ticks)
            {
                // Clôture S1 (objectif « se recharge depuis un snapshot ») : snapshot au tick K, chargé dans un monde
                // neuf construit avec une autre graine (tout l'état doit venir du snapshot), puis la partie continue.
                runner.RunUntil(o.ReloadAt);
                using var snapshot = new MemoryStream();
                world.Save(snapshot);
                snapshot.Position = 0;
                world = new ToyWorld(~o.Seed, o.Entities, o.Threads);
                world.Load(snapshot);
                runner = new SimRunner(world, queue, 1);
                runner.RunUntil(o.Ticks);
                return world;
            }
            runner.StartRecording(replay);
            runner.RunUntil(o.Ticks);
            runner.StopRecording();
            return world;
        }

        private static JsonOutput Describe(string verb, Options o) =>
            new JsonOutput().Add("verb", verb).Add("seed", o.Seed).Add("ticks", o.Ticks).Add("entities", o.Entities)
                .Add("threads", o.Threads);

        private static int Fail(string verb, string message)
        {
            Console.WriteLine(new JsonOutput().Add("verb", verb).Add("error", message));
            return 1;
        }

        private static int ValidateData(string root)
        {
            root = root.Replace('\\', '/').TrimEnd('/');
            if (!Directory.Exists(root))
            {
                return Fail("validate-data", $"dossier introuvable : {root}");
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
            Console.WriteLine(new JsonOutput()
                .Add("verb", "validate-data")
                .Add("root", root)
                .Add("files", paths.Count)
                .Add("errors", messages));
            return messages.Count == 0 ? 0 : 1;
        }

        internal sealed class UsageException : Exception
        {
            public UsageException(string message)
                : base(message)
            {
            }
        }

        /// <summary>
        /// Options <c>--nom valeur</c> (chacune au plus une fois, entiers décimaux en culture invariante) et arguments
        /// positionnels, dans n'importe quel ordre.
        /// </summary>
        private sealed class Options
        {
            public List<string> Positional { get; } = new List<string>();

            public ulong Seed { get; private set; }

            public long Ticks { get; private set; } = DefaultTicks;

            public int Entities { get; private set; } = DefaultEntities;

            public int Threads { get; private set; } = 1;

            public int Repeat { get; private set; } = 1;

            public long ReloadAt { get; private set; }

            public static Options Parse(string[] args, int start, int maxPositional, params string[] allowed)
            {
                var o = new Options();
                var seen = new List<string>();
                for (int i = start; i < args.Length; i++)
                {
                    string a = args[i];
                    if (!a.StartsWith("--", StringComparison.Ordinal))
                    {
                        if (o.Positional.Count == maxPositional)
                        {
                            throw new UsageException($"argument en trop « {a} »");
                        }
                        o.Positional.Add(a);
                        continue;
                    }
                    if (Array.IndexOf(allowed, a) < 0)
                    {
                        throw new UsageException($"option inconnue pour ce verbe : {a}");
                    }
                    if (seen.Contains(a))
                    {
                        throw new UsageException($"option en double : {a}");
                    }
                    seen.Add(a);
                    string value = i + 1 < args.Length ? args[++i] : throw new UsageException($"{a} : valeur manquante");
                    ulong n = ParseNumber(a, value);
                    if (a == "--seed")
                    {
                        o.Seed = n;
                    }
                    else if (a == "--ticks")
                    {
                        o.Ticks = n <= long.MaxValue ? (long)n : throw new UsageException($"{a} : trop grand");
                    }
                    else if (a == "--reload-at")
                    {
                        o.ReloadAt = n <= long.MaxValue ? (long)n : throw new UsageException($"{a} : trop grand");
                    }
                    else if (a == "--repeat")
                    {
                        o.Repeat = n >= 1 && n <= int.MaxValue ? (int)n : throw new UsageException($"{a} : entre 1 et {int.MaxValue}");
                    }
                    else if (a == "--threads")
                    {
                        o.Threads = n >= 1 && n <= int.MaxValue ? (int)n : throw new UsageException($"{a} : entre 1 et {int.MaxValue}");
                    }
                    else
                    {
                        o.Entities = n >= 1 && n <= int.MaxValue ? (int)n : throw new UsageException($"{a} : entre 1 et {int.MaxValue}");
                    }
                }
                return o;
            }

            private static ulong ParseNumber(string option, string value)
            {
                if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong n))
                {
                    throw new UsageException($"{option} : entier décimal positif attendu, lu « {value} »");
                }
                return n;
            }
        }
    }
}
