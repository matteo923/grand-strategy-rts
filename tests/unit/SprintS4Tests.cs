// Clôture du sprint S4 : tests d'acceptation du sprint écrits depuis la spécification (roadmap, ch. 6, S4), en complément de
// DuelBenchTests (moyennes sur DUELS duels, T-S4-09). Ici : la distribution duel par duel (médiane, part dans la fourchette,
// gel sur tous les scénarios) et l'objectif de démo de bout en bout (tous les systèmes du combat branchés comme la scène Unity).
// « Une escouade de 8 fusiliers en terrain découvert attaquant 8 fusiliers en couverture lourde à 100 m perd au moins 70 % du
//   temps. Une mitrailleuse légère cloue une escouade de fusiliers en terrain découvert en 5 à 8 s à 100 m. Un combat entre
//   escouades égales dure entre 40 et 120 s. Aucun soldat ne reste gelé plus de 60 s sans ordre. »
// Objectif : « Deux escouades se battent avec couverture directionnelle, suppression, moral, blessures et brouillard de guerre,
//   dans une scène lisible d'un coup d'œil. »
// DUELS règle le nombre de duels (20 par défaut dans tools/check, 1 000 dans tools/test-sprint-s4.sh) ; duels joués en parallèle
// (un duel ne dépend que de sa graine : le parallélisme ne change que la vitesse).
using System;
using System.Linq;
using System.Threading.Tasks;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SprintS4Tests
    {
        private const int TicksPerSecond = 20;

        private static int Duels() =>
            int.TryParse(Environment.GetEnvironmentVariable("DUELS"), out int n) && n > 0 ? n : 20;

        private static DuelResult[] Play(string id, ulong seed)
        {
            DataRegistry<DuelScenario> all = DuelBenchTests.Scenarios();
            DuelScenario scenario = all[all.IndexOf(id)];
            DuelBench bench = DuelBenchTests.Bench();
            var results = new DuelResult[Duels()];
            Parallel.For(0, results.Length, i => results[i] = bench.Run(scenario, unchecked(seed + (ulong)i)));
            return results;
        }

        private static double Median(double[] values)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            return v.Length % 2 == 1 ? v[v.Length / 2] : (v[(v.Length / 2) - 1] + v[v.Length / 2]) / 2;
        }

        private static double Percentile(double[] values, int p)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            return v[Math.Min(v.Length - 1, v.Length * p / 100)];
        }

        [Test]
        public void Sprint_OpenAttackers_LoseAtLeast70Percent_DrawsCountAsLosses()
        {
            DuelResult[] r = Play("duel.open_vs_heavy_cover", 1000);
            int lost = r.Count(x => x.Winner != 0);
            TestContext.Progress.WriteLine($"S4 critère 1 : l'attaquant à découvert perd {lost} sur {r.Length} ({100.0 * lost / r.Length:F1} %, nuls {r.Count(x => x.Winner < 0)})");
            Assert.That(lost * 10, Is.GreaterThanOrEqualTo(r.Length * 7));
        }

        [Test]
        public void Sprint_LightMachineGun_PinsRiflemen_MedianIn5To8s()
        {
            DuelResult[] r = Play("duel.lmg_vs_riflemen", 500);
            Assert.That(r.All(x => x.DefenderPinnedTicks >= 0), Is.True, "escouade clouée à chaque duel");
            double[] s = r.Select(x => x.DefenderPinnedTicks / (double)TicksPerSecond).ToArray();
            int inRange = s.Count(x => x >= 5 && x <= 8);
            TestContext.Progress.WriteLine($"S4 critère 2 : clouage moyenne {s.Average():F2} s, médiane {Median(s):F2} s, 10e-90e centile {Percentile(s, 10):F2}-{Percentile(s, 90):F2} s, {100.0 * inRange / s.Length:F1} % des duels entre 5 et 8 s ({s.Length} duels)");
            Assert.That(s.Average(), Is.InRange(5.0, 8.0));
            Assert.That(Median(s), Is.InRange(5.0, 8.0));
        }

        [Test]
        public void Sprint_EqualSquads_MedianDuration40To120s()
        {
            DuelResult[] r = Play("duel.equal_riflemen", 2000);
            double[] s = r.Select(x => x.Ticks / (double)TicksPerSecond).ToArray();
            int inRange = s.Count(x => x >= 40 && x <= 120);
            TestContext.Progress.WriteLine($"S4 critère 3 : durée moyenne {s.Average():F1} s, médiane {Median(s):F1} s, 10e-90e centile {Percentile(s, 10):F1}-{Percentile(s, 90):F1} s, {100.0 * inRange / s.Length:F1} % des duels entre 40 et 120 s ({s.Length} duels)");
            Assert.That(s.Average(), Is.InRange(40.0, 120.0));
            Assert.That(Median(s), Is.InRange(40.0, 120.0));
        }

        [TestCase("duel.open_vs_heavy_cover")]
        [TestCase("duel.lmg_vs_riflemen")]
        [TestCase("duel.equal_riflemen")]
        [TestCase("duel.equal_with_lmg")]
        public void Sprint_NoSoldierFrozenOver60s_AllScenarios(string id)
        {
            DuelResult[] r = Play(id, 3000);
            int max = r.Max(x => x.FrozenMaxTicks);
            TestContext.Progress.WriteLine($"S4 critère 4 : {id} : gel le plus long {max / (double)TicksPerSecond:F2} s ({r.Length} duels)");
            Assert.That(max, Is.LessThanOrEqualTo(60 * TicksPerSecond));
        }

        [Test]
        public void Demo_OpenVsEntrenched_AllSystems_FogSuppressionMoraleWounds_LoserReadable()
        {
            Demo a = new Demo(3), b = new Demo(3);
            Assert.That(a.VisibleEnemiesOfSide0, Is.LessThan(a.EnemiesOfSide0), "brouillard : au premier tick, l'ennemi n'est pas tout vu");
            int maxVisible = 0, shots = 0;
            bool suppressed = false;
            for (int t = 0; t < 120 * TicksPerSecond; t++)
            {
                a.Sim.Tick(ReadOnlySpan<Command>.Empty);
                b.Sim.Tick(ReadOnlySpan<Command>.Empty);
                maxVisible = Math.Max(maxVisible, a.VisibleEnemiesOfSide0);
                for (int i = 0; i < a.Sim.Soldiers.Count && !suppressed; i++)
                {
                    suppressed = a.Sim.Fire!.Morale!.SuppressionOf(i) > Fix.Zero;
                }
            }
            int[] dead = new int[2], wounded = new int[2];
            for (int i = 0; i < a.Sim.Soldiers.Count; i++)
            {
                int side = a.Sim.Visibility!.SideOf(i);
                shots += a.Sim.Fire!.ShotsOf(i);
                dead[side] += a.Sim.Soldiers.IsDead(i) ? 1 : 0;
                wounded[side] += a.Sim.Fire.Casualties!.WoundOf(i) != WoundStatus.None ? 1 : 0;
            }
            bool moraleLost = false;
            for (int q = 0; q < a.Setup.Squads; q++)
            {
                moraleLost |= a.Sim.Fire!.Morale!.MoraleOf(q) < a.InitialMorale[q];
            }
            var readout = new SquadReadout(a.Sim.Soldiers, a.Sim.Visibility!, a.Sim.Fire!, a.Setup.Squads);
            readout.Update();
            TestContext.Progress.WriteLine($"S4 démo 120 s : ennemis vus {maxVisible} / {a.EnemiesOfSide0}, coups {shots}, morts {dead[0]} / {dead[1]}, blessés {wounded[0]} / {wounded[1]}, force {readout.SideStrength(0)} / {readout.SideStrength(1)}, perdant désigné {readout.LosingSide()}, hash {a.Sim.Hash():x16}");
            Assert.That(maxVisible, Is.GreaterThan(0), "repérage : la jauge finit par montrer l'ennemi");
            Assert.That(shots, Is.GreaterThan(0));
            Assert.That(suppressed, Is.True, "suppression");
            Assert.That(moraleLost, Is.True, "moral entamé");
            Assert.That(wounded[0] + wounded[1], Is.GreaterThan(0), "blessures");
            Assert.That(dead[1] + wounded[1], Is.LessThan(dead[0] + wounded[0]), "couverture directionnelle : le camp retranché perd moins");
            Assert.That(readout.LosingSide(), Is.EqualTo(0), "lisibilité : le relevé désigne le camp à découvert");
            Assert.That(b.Sim.Hash(), Is.EqualTo(a.Sim.Hash()), "déterminisme : deux exécutions, même hash");
        }

        /// <summary>Démo sur herbe, montée comme <c>SoldierDemoView</c> : camp 1 retranché, médecins, armes, évacuation.</summary>
        private sealed class Demo
        {
            public Demo(ulong seed)
            {
                TacticalMap map = NavigationTests.Grass();
                MovementRules movement = NavigationTests.Movement();
                DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
                Setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                    NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", movement);
                var cover = new CoverPoints(FireControlTests.Rules(), map.Width, map.Height, Setup.Total);
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement,
                    Setup.Total + Setup.Squads, orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(),
                    combat: FireControlTests.Rules(), weapons: weapons, seed: seed, cover: cover, morale: MoraleTests.Rules(),
                    wounds: WoundTests.Rules());
                Setup.Spawn(Sim, 256, 256, Setup.SideGap);
                Setup.Entrench(Sim, cover);
                Setup.DeployMedics(Sim);
                Setup.Arm(Sim, weapons);
                Setup.SetEvacuationPoints(Sim);
                InitialMorale = new Fix[Setup.Squads];
                for (int q = 0; q < Setup.Squads; q++)
                {
                    InitialMorale[q] = Sim.Fire!.Morale!.MoraleOf(q);
                }
            }

            public InfantrySimulation Sim { get; }

            public InfantryDemoSetup Setup { get; }

            public Fix[] InitialMorale { get; }

            public int EnemiesOfSide0
            {
                get
                {
                    int n = 0;
                    for (int i = 0; i < Sim.Soldiers.Count; i++)
                    {
                        n += Sim.Visibility!.SideOf(i) == 1 ? 1 : 0;
                    }
                    return n;
                }
            }

            public int VisibleEnemiesOfSide0
            {
                get
                {
                    int n = 0;
                    for (int i = 0; i < Sim.Soldiers.Count; i++)
                    {
                        n += Sim.Visibility!.SideOf(i) == 1 && Sim.Visibility.IsVisibleTo(0, i) ? 1 : 0;
                    }
                    return n;
                }
            }
        }
    }
}
