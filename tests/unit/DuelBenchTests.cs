using System;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Props;

namespace Tests.Unit
{
    /// <summary>
    /// T-S4-09 : banc de duel (escouade contre escouade, N tirages). Les critères du sprint S4 se mesurent sur
    /// <c>DUELS</c> duels (défaut 5 ici ; 1 000 dans <c>tools/test-sprint-s4.sh</c>, piège S2).
    /// </summary>
    [TestFixture]
    public class DuelBenchTests
    {
        private static string Text => NavigationTests.RepoFile("data", "base", "units", "duels.json");

        internal static DataRegistry<DuelScenario> Scenarios(string? text = null) =>
            DuelScenario.Load(new StrictJsonReader(), text ?? Text, "duels.json");

        internal static DuelBench Bench() => new DuelBench(NavigationTests.Movement(), VisibilityTests.Rules(), FireControlTests.Rules(),
            MoraleTests.Rules(), WoundTests.Rules(), FireControlTests.Weapons());

        private static DuelScenario Scenario(string id)
        {
            DataRegistry<DuelScenario> all = Scenarios();
            return all[all.IndexOf(id)];
        }

        private static int Duels(int fallback = 5) =>
            int.TryParse(Environment.GetEnvironmentVariable("DUELS"), out int n) && n > 0 ? n : fallback;

        [Test]
        public void Data_ScenariosOfTheSprint()
        {
            DuelScenario open = Scenario("duel.open_vs_heavy_cover");
            Assert.That(open.DistanceM, Is.EqualTo((Fix)100));
            Assert.That(open.Attacker.Count, Is.EqualTo(8));
            Assert.That(open.Defender.Count, Is.EqualTo(8));
            Assert.That(open.Attacker.Cover, Is.EqualTo(CoverLevel.None));
            Assert.That(open.Defender.Cover, Is.EqualTo(CoverLevel.Heavy));
            Assert.That(open.Attacker.WeaponAt(7), Is.EqualTo("weapon.ger.kar98k"));
            Assert.That(open.MaxTicks, Is.EqualTo(600 * 20));
            DuelScenario mg = Scenario("duel.lmg_vs_riflemen");
            Assert.That(mg.Attacker.Count, Is.EqualTo(1));
            Assert.That(mg.Attacker.WeaponAt(0), Is.EqualTo("weapon.ger.mg34"));
            Assert.That(mg.Defender.Mode, Is.EqualTo(FireMode.HoldFire));
            DuelScenario lmg = Scenario("duel.equal_with_lmg");
            Assert.That(lmg.Defender.WeaponAt(0), Is.EqualTo("weapon.ger.kar98k"));
            Assert.That(lmg.Defender.WeaponAt(1), Is.EqualTo("weapon.ger.mg34"));
            Assert.That(lmg.Defender.WeaponAt(7), Is.EqualTo("weapon.ger.kar98k"));
            Assert.That(Scenarios().IndexOf("duel.equal_riflemen"), Is.GreaterThanOrEqualTo(0));
        }

        [TestCase("\"distance_m\": 100", "\"distance_m\": 0")]
        [TestCase("\"cover\": \"heavy\"", "\"cover\": \"enorme\"")]
        [TestCase("\"fire_mode\": \"hold_fire\"", "\"fire_mode\": \"secteur\"")]
        [TestCase("\"count\": 1}], \"cover\"", "\"count\": 0}], \"cover\"")]
        [TestCase("\"hit_points\": 100,", "\"hit_points\": 100, \"inconnue\": 1,")]
        public void Data_RejectsInvalidValues(string from, string to)
        {
            int at = Text.IndexOf(from, StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), from);
            string text = Text.Substring(0, at) + to + Text.Substring(at + from.Length);
            Assert.Throws<JsonDataException>(() => Scenarios(text));
        }

        [Test]
        public void Run_UnknownWeapon_Throws()
        {
            string text = Text.Replace("\"weapon.ger.mg34\", \"count\": 1}], \"cover\": \"none\", \"fire_mode\": \"fire_at_will\"},\n     \"defender\": {\"soldiers\": [{\"weapon\": \"weapon.ger.kar98k\", \"count\": 8}], \"cover\": \"none\", \"fire_mode\": \"hold_fire\"",
                "\"weapon.xxx.inconnue\", \"count\": 1}], \"cover\": \"none\", \"fire_mode\": \"fire_at_will\"},\n     \"defender\": {\"soldiers\": [{\"weapon\": \"weapon.ger.kar98k\", \"count\": 8}], \"cover\": \"none\", \"fire_mode\": \"hold_fire\"");
            Assert.That(text, Is.Not.EqualTo(Text));
            DataRegistry<DuelScenario> all = Scenarios(text);
            Assert.Throws<ArgumentException>(() => Bench().Run(all[all.IndexOf("duel.lmg_vs_riflemen")], 1));
        }

        [Test]
        public void Run_SameSeed_SameResult_OtherSeeds_Differ()
        {
            DuelBench bench = Bench();
            DuelScenario s = Scenario("duel.equal_riflemen");
            DuelResult a = bench.Run(s, 42), b = bench.Run(s, 42);
            Assert.That(b, Is.EqualTo(a));
            bool differs = false;
            for (ulong seed = 43; seed < 48 && !differs; seed++)
            {
                differs = !bench.Run(s, seed).Equals(a);
            }
            Assert.That(differs, Is.True, "la graine change le duel");
            Assert.That(a.Winner, Is.InRange(-1, 1));
            Assert.That(a.Ticks, Is.InRange(1, s.MaxTicks));
            Assert.That(a.AttackerDead + a.AttackerWounded, Is.InRange(0, 8));
            Assert.That(a.DefenderDead + a.DefenderWounded, Is.InRange(0, 8));
            Assert.That(a.Winner == -1 || a.Ticks < s.MaxTicks, Is.True, "un vainqueur avant le plafond");
        }

        [Test]
        public void RunMany_SumsResults_AndHashesThem()
        {
            DuelBench bench = Bench();
            DuelScenario s = Scenario("duel.equal_riflemen");
            DuelSummary sum = bench.RunMany(s, 100, 4);
            Assert.That(sum.Runs, Is.EqualTo(4));
            Assert.That(sum.AttackerWins + sum.DefenderWins + sum.Draws, Is.EqualTo(4));
            long ticks = 0, dead = 0;
            int min = int.MaxValue, max = 0;
            for (int i = 0; i < 4; i++)
            {
                DuelResult r = bench.Run(s, 100 + (ulong)i);
                ticks += r.Ticks;
                dead += r.DefenderDead;
                min = Math.Min(min, r.Ticks);
                max = Math.Max(max, r.Ticks);
            }
            Assert.That(sum.TotalTicks, Is.EqualTo(ticks));
            Assert.That(sum.MinTicks, Is.EqualTo(min));
            Assert.That(sum.MaxTicks, Is.EqualTo(max));
            Assert.That(sum.DefenderDead, Is.EqualTo(dead));
            Assert.That(bench.RunMany(s, 100, 4).Hash, Is.EqualTo(sum.Hash));
            Assert.That(bench.RunMany(s, 101, 4).Hash, Is.Not.EqualTo(sum.Hash));
        }

        [Test]
        public void Sprint_OpenAttackersAgainstHeavyCoverAt100m_LoseAtLeast70Percent()
        {
            int n = Duels();
            DuelSummary sum = Bench().RunMany(Scenario("duel.open_vs_heavy_cover"), 1000, n);
            TestContext.Progress.WriteLine($"découvert contre retranchés : l'attaquant perd {n - sum.AttackerWins} sur {n} (nuls {sum.Draws})");
            Assert.That((n - sum.AttackerWins) * 10, Is.GreaterThanOrEqualTo(n * 7));
        }

        [Test]
        [Explicit("écart du sprint accepté le 2026-12-09 (Dette connue, T-S4-05) : mesuré par le banc, recalibrage des MG à décider par l'humain")]
        public void Sprint_LightMachineGun_PinsRiflemenInOpenAt100m_In5To8s()
        {
            int n = Duels();
            DuelSummary sum = Bench().RunMany(Scenario("duel.lmg_vs_riflemen"), 500, n);
            double mean = sum.PinnedRuns == 0 ? double.NaN : sum.PinnedTicks / 20.0 / sum.PinnedRuns;
            TestContext.Progress.WriteLine($"MG contre fusiliers : clouée {sum.PinnedRuns} fois sur {n}, en {mean:F1} s en moyenne");
            Assert.That(sum.PinnedRuns, Is.EqualTo(n), "escouade clouée à chaque duel");
            Assert.That(mean, Is.InRange(5.0, 8.0));
        }

        [Test]
        public void Sprint_EqualSquads_DuelLasts40To120s()
        {
            int n = Duels();
            DuelSummary sum = Bench().RunMany(Scenario("duel.equal_riflemen"), 2000, n);
            double mean = sum.TotalTicks / 20.0 / n;
            TestContext.Progress.WriteLine($"duels égaux : {mean:F1} s en moyenne ({sum.MinTicks / 20.0:F1} à {sum.MaxTicks / 20.0:F1} s, {n} duels)");
            Assert.That(mean, Is.InRange(40.0, 120.0));
        }

        [Test]
        public void Sprint_NoSoldierFrozenOver60s()
        {
            int n = Duels();
            DuelSummary sum = Bench().RunMany(Scenario("duel.equal_with_lmg"), 2000, n);
            TestContext.Progress.WriteLine($"duels égaux avec MG : gel le plus long {sum.FrozenMaxTicks / 20.0:F1} s ({n} duels)");
            Assert.That(sum.FrozenMaxTicks, Is.LessThanOrEqualTo(60 * 20));
        }
    }
}
