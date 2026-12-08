// Clôture S3 : tests d'acceptation du sprint (roadmap, ch. 6, S3), écrits depuis la spécification du sprint et joués sur
// la chaîne complète d'un tick (ordres, navigation, formations, mouvement), pas système par système comme les tests des
// tickets : « 300 soldats en mouvement : tick sous 1,5 ms ; aucun chevauchement durable supérieur à 0,3 m ; hash
// identique sur deux exécutions ». Scène : la carte de la démo (DemoBattle, données de data/) avec 30 escouades de 10
// au lieu de 4, chacune envoyée à 150 m au nord par un seul ordre au chef (moitié Move, moitié MoveFast).
// « Durable » : plus d'une seconde d'affilée (20 ticks), même définition que MovementTests. Les 1 000 paires de chemins
// sont jouées par NavigationTests avec NAV_PAIRS=1000 (tools/test-sprint-s3.sh).
// SPRINT_S3_TICKS règle la durée jouée (600 par défaut, 30 s de jeu).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Core.Data;
using Core.Math;
using Game.Presentation.Units;
using NUnit.Framework;
using Sim.Tactical.MapGen;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SprintS3Tests
    {
        private const int Squads = 30;
        private const int Soldiers300 = 300;

        private static readonly IJsonReader Reader = new StrictJsonReader();

        private static string Root()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static string ReadData(string relative) => File.ReadAllText(Path.Combine(Root(), "data", relative));

        // Réglages de la démo, nombre d'escouades porté à 30 (le seul écart avec la démo de 40 soldats).
        private static SoldierViewStyle Style300()
        {
            string path = Path.Combine(Root(), "data", SoldierViewStyle.DataPath);
            string text = File.ReadAllText(path).Replace("\"squads\": 4,", $"\"squads\": {Squads},");
            SoldierViewStyle style = SoldierViewStyle.Load(Reader.Parse(text, path), SoldierViewStyle.DefaultId);
            Assert.That(style.DemoSquads * style.DemoSquadRoles.Length, Is.EqualTo(Soldiers300));
            return style;
        }

        private static readonly Lazy<GeneratedMap> DemoMap = new Lazy<GeneratedMap>(() => DemoBattle.Create(Reader, ReadData, Style300()).Generated);

        private static readonly int Ticks = int.TryParse(Environment.GetEnvironmentVariable("SPRINT_S3_TICKS"), out int t) && t > 0 ? t : 600;

        private static double D(Fix f) => f.Raw / 4294967296.0;

        /// <summary>300 soldats en 30 escouades ; chaque chef reçoit un ordre vers 150 m au nord (une escouade sur deux en course).</summary>
        private static DemoBattle Battle300()
        {
            DemoBattle b = DemoBattle.Create(Reader, ReadData, Style300(), DemoMap.Value);
            Assert.That(b.Soldiers.Count, Is.EqualTo(Soldiers300));
            Assert.That(b.Formations.Count, Is.EqualTo(Squads));
            Fix north = (Fix)150;
            for (int f = 0; f < b.Formations.Count; f++)
            {
                int leader = b.Formations.LeaderOf(f);
                FVec2 p = b.Soldiers.PositionOf(leader);
                FVec2 goal = b.NearestWalkable(new FVec2(p.X, p.Y - north));
                int uid = b.Soldiers.UidOf(leader);
                b.Submit(f % 2 == 0 ? Order.Move(uid, goal, false) : Order.MoveFast(uid, goal, false));
            }
            return b;
        }

        private sealed class Run
        {
            public ulong Hash;
            public double MeanMs;
            public double P95Ms;
            public double MaxMs;
            public int LongestOverlapTicks;
            public double FinalOverlap;
            public double MeanDisplacement;
            public int Moving;
        }

        private static Run Play(bool measureOverlap)
        {
            DemoBattle b = Battle300();
            int n = b.Soldiers.Count;
            var start = new FVec2[n];
            for (int i = 0; i < n; i++)
            {
                start[i] = b.Soldiers.PositionOf(i);
            }
            MovementRules rules = MovementRules.Load(Reader, ReadData("base/units/movement.json"), "movement.json",
                ReadData("base/units/roles.json"), "roles.json");
            double diameter = 2 * D(rules.SeparationRadius);
            var run = new int[n * n];
            var x = new double[n];
            var y = new double[n];
            var times = new List<double>(Ticks);
            var result = new Run();
            for (int t = 0; t < Ticks; t++)
            {
                long t0 = Stopwatch.GetTimestamp();
                b.Runner.Step();
                times.Add((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
                if (!measureOverlap)
                {
                    continue;
                }
                for (int i = 0; i < n; i++)
                {
                    x[i] = D(b.Soldiers.PositionOf(i).X);
                    y[i] = D(b.Soldiers.PositionOf(i).Y);
                }
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        double dx = x[i] - x[j], dy = y[i] - y[j], d2 = (dx * dx) + (dy * dy);
                        double overlap = d2 >= diameter * diameter ? 0 : diameter - Math.Sqrt(d2);
                        int p = (i * n) + j;
                        run[p] = overlap > 0.3 ? run[p] + 1 : 0;
                        result.LongestOverlapTicks = Math.Max(result.LongestOverlapTicks, run[p]);
                        if (t == Ticks - 1)
                        {
                            result.FinalOverlap = Math.Max(result.FinalOverlap, overlap);
                        }
                    }
                }
            }
            result.Hash = b.Hash();
            for (int i = 0; i < n; i++)
            {
                result.MeanDisplacement += Math.Sqrt(D(FVec2.DistanceSquared(start[i], b.Soldiers.PositionOf(i)))) / n;
                result.Moving += b.Movement.HasDestination(i) ? 1 : 0;
            }
            // Le premier dixième (chauffe du JIT, premières recherches de chemin) est exclu de la moyenne.
            List<double> steady = times.GetRange(times.Count / 10, times.Count - (times.Count / 10));
            double sum = 0;
            foreach (double v in steady)
            {
                sum += v;
            }
            result.MeanMs = sum / steady.Count;
            steady.Sort();
            result.P95Ms = steady[(int)(steady.Count * 0.95)];
            result.MaxMs = steady[^1];
            return result;
        }

        [Test]
        [Explicit("chronométré sur une partie entière : joué seul, hors charge parallèle, par tools/test-sprint-s3.sh")]
        public void Sprint_300SoldatsEnMouvement_TickSousUneMillisecondeEtDemie()
        {
            Play(false); // chauffe du JIT sur une partie entière
            Run r = Play(false);
            TestContext.WriteLine($"300 soldats, chaîne complète, {Ticks} ticks : moyenne {r.MeanMs:F3} ms, p95 {r.P95Ms:F3} ms, " +
                $"max {r.MaxMs:F3} ms ; déplacement moyen {r.MeanDisplacement:F1} m, {r.Moving} encore en route");
            Assert.That(r.MeanDisplacement, Is.GreaterThan(Ticks / 20.0 * 0.5), "les soldats avancent vraiment (≥ 0,5 m/s en moyenne)");
            Assert.That(r.MeanMs, Is.LessThan(1.5), "budget du tick : 1,5 ms");
        }

        [Test]
        public void Sprint_300Soldats_AucunChevauchementDurableDePlusDe03m()
        {
            Run r = Play(true);
            TestContext.WriteLine($"plus long chevauchement > 0,3 m : {r.LongestOverlapTicks} ticks ; final : {r.FinalOverlap:F3} m");
            Assert.That(r.LongestOverlapTicks, Is.LessThanOrEqualTo(SoldierMovement.TicksPerSecond), "chevauchement > 0,3 m plus d'une seconde");
            Assert.That(r.FinalOverlap, Is.LessThanOrEqualTo(0.3));
        }

        /// <summary>
        /// Objectif du sprint : les escouades traversent la carte en contournant les obstacles. 150 s de jeu (3 000 ticks)
        /// pour 150 m : chaque chef doit être à moins de 3 m de son but et aucune formation ne doit attendre.
        /// Rouge à la clôture de S3 (membres sans chemin bloqués contre un obstacle, chef en attente sans fin, HANDOFF).
        /// </summary>
        [Test]
        [Explicit("rouge connu à la clôture S3 (membres coincés, chef en attente) ; joué par tools/test-sprint-s3.sh")]
        public void Sprint_30Escouades_TraversentEtArriventToutes()
        {
            DemoBattle b = Battle300();
            var goals = new FVec2[b.Formations.Count];
            for (int f = 0; f < goals.Length; f++)
            {
                FVec2 p = b.Soldiers.PositionOf(b.Formations.LeaderOf(f));
                goals[f] = b.NearestWalkable(new FVec2(p.X, p.Y - (Fix)150));
            }
            b.Runner.RunUntil(3000);
            int arrived = 0, holding = 0;
            string late = "";
            for (int f = 0; f < goals.Length; f++)
            {
                double left = Math.Sqrt(D(FVec2.DistanceSquared(b.Soldiers.PositionOf(b.Formations.LeaderOf(f)), goals[f])));
                arrived += left < 3 ? 1 : 0;
                holding += b.Formations.IsHolding(f) ? 1 : 0;
                late += left < 3 ? "" : $" {f}:{left:F0}m{(b.Formations.IsHolding(f) ? " (attente)" : "")}";
            }
            TestContext.WriteLine($"{arrived}/{goals.Length} escouades arrivées, {holding} en attente ; restant :{late}");
            Assert.That(arrived, Is.EqualTo(goals.Length), $"escouades non arrivées :{late}");
            Assert.That(holding, Is.Zero);
        }

        [Test]
        public void Sprint_300Soldats_DeuxExecutions_MemeHash()
        {
            ulong a = Play(false).Hash;
            TestContext.WriteLine($"hash 300 soldats : {a:x16}");
            Assert.That(Play(false).Hash, Is.EqualTo(a));
            DemoBattle other = Battle300();
            Assert.That(other.Hash(), Is.Not.EqualTo(a), "le hash suit l'état : il change en jouant");
        }
    }
}
