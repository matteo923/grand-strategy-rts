using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Core.Data;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tools.Headless
{
    /// <summary>
    /// Verbe <c>simulate duel &lt;scénario&gt;</c> (T-S4-09) : joue <c>--runs</c> duels (défaut 100) du scénario de
    /// <c>data/base/units/duels.json</c>, graines <c>--seed</c>, <c>--seed</c> + 1, … (défaut 0), avec <see cref="DuelBench"/>,
    /// sur <c>--threads</c> fils (défaut 1 ; vitesse seulement).
    /// Sortie : une ligne JSON (victoires et taux, durées moyenne, plus courte et plus longue en s, pertes moyennes par camp,
    /// clouage du défenseur, plus long gel, hash des résultats). Taux et moyennes en décimal arrondi par défaut, calculés en entiers.
    /// </summary>
    internal static class SimulateDuel
    {
        public const string Usage =
            "       Tools.Headless simulate duel <scénario> [--runs N] [--seed N] [--threads N] [--data dossier]";

        private const int DefaultRuns = 100;

        public static int Run(string[] args, int start)
        {
            string mode = args.Length > start ? args[start] : throw new Program.UsageException("simulate : mode attendu (duel)");
            if (mode != "duel")
            {
                throw new Program.UsageException($"simulate : mode inconnu « {mode} »");
            }
            string? scenario = null, data = "data";
            ulong seed = 0;
            int runs = DefaultRuns;
            int threads = 1;
            var seen = new List<string>();
            for (int i = start + 1; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal))
                {
                    scenario = scenario == null ? a : throw new Program.UsageException($"argument en trop « {a} »");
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
                    case "--data":
                        data = value;
                        break;
                    case "--seed":
                        seed = ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong s) ? s
                            : throw new Program.UsageException($"--seed : entier décimal positif attendu, lu « {value} »");
                        break;
                    case "--runs":
                        runs = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 ? n
                            : throw new Program.UsageException($"--runs : entier entre 1 et {int.MaxValue} attendu, lu « {value} »");
                        break;
                    case "--threads":
                        threads = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int t) && t >= 1 ? t
                            : throw new Program.UsageException($"--threads : entier entre 1 et {int.MaxValue} attendu, lu « {value} »");
                        break;
                    default:
                        throw new Program.UsageException($"option inconnue pour ce verbe : {a}");
                }
            }
            if (scenario == null)
            {
                throw new Program.UsageException("simulate duel : scénario attendu (ex. duel.equal_riflemen)");
            }
            return Play(scenario, seed, runs, threads, data);
        }

        private static int Play(string id, ulong seed, int runs, int threads, string data)
        {
            DuelSummary sum;
            try
            {
                var reader = new StrictJsonReader();
                DataRegistry<DuelScenario> scenarios = DuelScenario.Load(reader, Read(data, "units/duels.json"), "duels.json");
                if (!scenarios.TryGetIndex(id, out int index))
                {
                    return Fail($"scénario inconnu : {id}");
                }
                MovementRules movement = MovementRules.Load(reader, Read(data, "units/movement.json"), "movement.json",
                    Read(data, "units/roles.json"), "roles.json");
                var bench = new DuelBench(movement,
                    VisibilityRules.Load(reader, Read(data, "units/visibility.json"), "visibility.json"),
                    CombatRules.Load(reader, Read(data, "units/combat.json"), "combat.json"),
                    MoraleRules.Load(reader, Read(data, "units/morale.json"), "morale.json"),
                    WoundRules.Load(reader, Read(data, "units/wounds.json"), "wounds.json", movement),
                    WeaponDefinition.Load(reader, Read(data, "weapons/weapons.json"), "weapons.json"));
                sum = threads == 1 ? bench.RunMany(scenarios[index], seed, runs) : Parallel(bench, scenarios[index], seed, runs, threads);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonDataException || e is ArgumentException)
            {
                return Fail(e.Message);
            }
            int perSecond = SoldierMovement.TicksPerSecond;
            Console.WriteLine(new JsonOutput()
                .Add("verb", "simulate")
                .Add("mode", "duel")
                .Add("scenario", id)
                .Add("seed", seed)
                .Add("runs", runs)
                .Add("attacker_wins", sum.AttackerWins)
                .Add("defender_wins", sum.DefenderWins)
                .Add("draws", sum.Draws)
                .AddRatio("attacker_win_rate", sum.AttackerWins, runs, 3)
                .AddRatio("defender_win_rate", sum.DefenderWins, runs, 3)
                .AddRatio("duration_mean_s", sum.TotalTicks, (long)runs * perSecond, 2)
                .AddRatio("duration_min_s", sum.MinTicks, perSecond, 2)
                .AddRatio("duration_max_s", sum.MaxTicks, perSecond, 2)
                .AddRatio("attacker_dead_mean", sum.AttackerDead, runs, 2)
                .AddRatio("attacker_wounded_mean", sum.AttackerWounded, runs, 2)
                .AddRatio("defender_dead_mean", sum.DefenderDead, runs, 2)
                .AddRatio("defender_wounded_mean", sum.DefenderWounded, runs, 2)
                .Add("defender_pinned_runs", sum.PinnedRuns)
                .AddRatio("defender_pinned_mean_s", sum.PinnedTicks, Math.Max(1L, sum.PinnedRuns) * perSecond, 2)
                .AddRatio("frozen_max_s", sum.FrozenMaxTicks, perSecond, 2)
                .AddHash("hash", sum.Hash));
            return 0;
        }

        /// <summary>
        /// Duels répartis sur <paramref name="threads"/> fils : chacun ne dépend que de sa graine, les résultats sont cumulés
        /// ensuite dans l'ordre des graines : même sortie, hash compris, que sans parallélisme (T-S1-12 : vitesse seulement).
        /// </summary>
        private static DuelSummary Parallel(DuelBench bench, DuelScenario scenario, ulong seed, int runs, int threads)
        {
            var results = new DuelResult[runs];
            System.Threading.Tasks.Parallel.For(0, runs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
                i => results[i] = bench.Run(scenario, unchecked(seed + (ulong)i)));
            var sum = new DuelSummary();
            foreach (DuelResult r in results)
            {
                sum.Add(r);
            }
            return sum;
        }

        private static string Read(string data, string relative) =>
            File.ReadAllText(Path.Combine(data, "base", relative).Replace('\\', '/'));

        private static int Fail(string message)
        {
            Console.WriteLine(new JsonOutput().Add("verb", "simulate").Add("mode", "duel").Add("error", message));
            return 1;
        }
    }
}
