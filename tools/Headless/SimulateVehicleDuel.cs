using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Core.Data;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tools.Headless
{
    /// <summary>
    /// Verbe <c>simulate vehicle-duel &lt;scénario&gt;</c> (T-S5-10) : matrice du scénario de
    /// <c>data/base/vehicles/vehicle_duels.json</c>, <c>--runs</c> duels (défaut 100) à chaque distance, graines <c>--seed</c>,
    /// <c>--seed</c> + 1, … (défaut 0), avec <see cref="VehicleDuelBench"/>, sur <c>--threads</c> fils (défaut 1 ; vitesse seulement).
    /// Sortie : une ligne JSON par distance (victoires et taux, durées moyenne, plus courte et plus longue en s, coups moyens
    /// par camp, hash des résultats). Taux et moyennes en décimal arrondi par défaut, calculés en entiers.
    /// </summary>
    internal static class SimulateVehicleDuel
    {
        public const string Usage =
            "       Tools.Headless simulate vehicle-duel <scénario> [--runs N] [--seed N] [--threads N] [--data dossier]";

        private const int DefaultRuns = 100;

        public static int Run(string[] args, int start)
        {
            string? scenario = null, data = "data";
            ulong seed = 0;
            int runs = DefaultRuns, threads = 1;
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
                        runs = Positive(a, value);
                        break;
                    case "--threads":
                        threads = Positive(a, value);
                        break;
                    default:
                        throw new Program.UsageException($"option inconnue pour ce verbe : {a}");
                }
            }
            if (scenario == null)
            {
                throw new Program.UsageException("simulate vehicle-duel : scénario attendu (ex. vduel.panzer_iv_vs_t_70)");
            }
            return Play(scenario, seed, runs, threads, data);
        }

        private static int Positive(string option, string value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 ? n
                : throw new Program.UsageException($"{option} : entier entre 1 et {int.MaxValue} attendu, lu « {value} »");

        private static int Play(string id, ulong seed, int runs, int threads, string data)
        {
            VehicleDuelScenario scenario;
            VehicleDuelSummary[] sums;
            try
            {
                var reader = new StrictJsonReader();
                DataRegistry<VehicleDefinition> v = VehicleDefinition.Load(reader, Read(data, "vehicles/vehicles.json"), "vehicles.json");
                DataRegistry<VehicleDuelScenario> scenarios = VehicleDuelScenario.Load(reader, Read(data, "vehicles/vehicle_duels.json"),
                    "vehicle_duels.json", v);
                if (!scenarios.TryGetIndex(id, out int index))
                {
                    return Fail($"scénario inconnu : {id}");
                }
                scenario = scenarios[index];
                var bench = new VehicleDuelBench(v,
                    VehicleGeometry.Load(reader, Read(data, "vehicles/vehicle_geometry.json"), "vehicle_geometry.json", v),
                    ShellDefinition.Load(reader, Read(data, "weapons/shells.json"), "shells.json"),
                    BallisticsRules.Load(reader, Read(data, "vehicles/ballistics.json"), "ballistics.json"),
                    DamageRules.Load(reader, Read(data, "vehicles/damage.json"), "damage.json", v),
                    MobilityRules.Load(reader, Read(data, "vehicles/mobility.json"), "mobility.json", v),
                    GunneryRules.Load(reader, Read(data, "vehicles/gunnery.json"), "gunnery.json", v),
                    VehicleAIRules.Load(reader, Read(data, "vehicles/vehicle_ai.json"), "vehicle_ai.json"));
                sums = new VehicleDuelSummary[scenario.DistanceCount];
                for (int d = 0; d < sums.Length; d++)
                {
                    int distance = scenario.DistanceAt(d);
                    sums[d] = threads == 1 ? bench.RunMany(scenario, distance, seed, runs) : Parallel(bench, scenario, distance, seed, runs, threads);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonDataException || e is ArgumentException)
            {
                return Fail(e.Message);
            }
            int perSecond = SoldierMovement.TicksPerSecond;
            for (int d = 0; d < sums.Length; d++)
            {
                VehicleDuelSummary sum = sums[d];
                Console.WriteLine(new JsonOutput()
                    .Add("verb", "simulate")
                    .Add("mode", "vehicle-duel")
                    .Add("scenario", id)
                    .Add("distance_m", scenario.DistanceAt(d))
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
                    .AddRatio("attacker_shots_mean", sum.AttackerShots, runs, 2)
                    .AddRatio("defender_shots_mean", sum.DefenderShots, runs, 2)
                    .AddHash("hash", sum.Hash));
            }
            return 0;
        }

        /// <summary>Duels répartis sur des fils, cumulés ensuite dans l'ordre des graines : même sortie que sans parallélisme (T-S1-12).</summary>
        private static VehicleDuelSummary Parallel(VehicleDuelBench bench, VehicleDuelScenario scenario, int distance, ulong seed, int runs, int threads)
        {
            var results = new VehicleDuelResult[runs];
            System.Threading.Tasks.Parallel.For(0, runs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
                i => results[i] = bench.Run(scenario, distance, unchecked(seed + (ulong)i)));
            var sum = new VehicleDuelSummary();
            foreach (VehicleDuelResult r in results)
            {
                sum.Add(r);
            }
            return sum;
        }

        private static string Read(string data, string relative) =>
            File.ReadAllText(Path.Combine(data, "base", relative).Replace('\\', '/'));

        private static int Fail(string message)
        {
            Console.WriteLine(new JsonOutput().Add("verb", "simulate").Add("mode", "vehicle-duel").Add("error", message));
            return 1;
        }
    }
}
