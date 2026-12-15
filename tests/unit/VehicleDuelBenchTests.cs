using System;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    /// <summary>
    /// T-S5-10 : banc de duel de véhicules, matrice de duels à 200, 500 et 1 000 m. Le critère du sprint S5 (« un char moyen à
    /// canon long bat un char léger à 500 m dans au moins 90 % des duels ») se mesure sur <c>DUELS</c> duels (défaut 30 ici,
    /// davantage dans la clôture du sprint, piège S2).
    /// </summary>
    [TestFixture]
    public class VehicleDuelBenchTests
    {
        private const string PanzerVsT70 = "vduel.panzer_iv_vs_t_70";
        private const int Tps = SoldierMovement.TicksPerSecond;

        private static string Text => NavigationTests.RepoFile("data", "base", "vehicles", "vehicle_duels.json");

        private static string Data(params string[] parts) => NavigationTests.RepoFile(parts);

        private static DataRegistry<VehicleDefinition>? _vehicles;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), Data("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        internal static DataRegistry<VehicleDuelScenario> Scenarios(string? text = null) =>
            VehicleDuelScenario.Load(new StrictJsonReader(), text ?? Text, "vehicle_duels.json", Vehicles());

        internal static VehicleDuelBench Bench()
        {
            var reader = new StrictJsonReader();
            DataRegistry<VehicleDefinition> v = Vehicles();
            return new VehicleDuelBench(v,
                VehicleGeometry.Load(reader, Data("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", v),
                ShellDefinition.Load(reader, Data("data", "base", "weapons", "shells.json"), "shells.json"),
                BallisticsRules.Load(reader, Data("data", "base", "vehicles", "ballistics.json"), "ballistics.json"),
                DamageRules.Load(reader, Data("data", "base", "vehicles", "damage.json"), "damage.json", v),
                MobilityRules.Load(reader, Data("data", "base", "vehicles", "mobility.json"), "mobility.json", v),
                GunneryRules.Load(reader, Data("data", "base", "vehicles", "gunnery.json"), "gunnery.json", v),
                VehicleAIRules.Load(reader, Data("data", "base", "vehicles", "vehicle_ai.json"), "vehicle_ai.json"));
        }

        private static VehicleDuelScenario Scenario(string id, string? text = null)
        {
            DataRegistry<VehicleDuelScenario> all = Scenarios(text);
            return all[all.IndexOf(id)];
        }

        private static int Duels(int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable("DUELS"), out int n) && n > 0 ? n : fallback;

        private static string Replace(string text, string from, string to)
        {
            Assert.That(text, Does.Contain(from), "texte à remplacer absent");
            return text.Replace(from, to);
        }

        [Test]
        public void Data_MatriceA200_500_1000m_PourLesTroisPaires()
        {
            DataRegistry<VehicleDuelScenario> all = Scenarios();
            Assert.That(all.Count, Is.EqualTo(3));
            for (int s = 0; s < all.Count; s++)
            {
                Assert.That(all[s].DistanceCount, Is.EqualTo(3), all[s].Id);
                Assert.That(new[] { all[s].DistanceAt(0), all[s].DistanceAt(1), all[s].DistanceAt(2) }, Is.EqualTo(new[] { 200, 500, 1000 }));
            }
            VehicleDuelScenario pz = Scenario(PanzerVsT70);
            Assert.That(pz.Attacker, Is.EqualTo("vehicle.ger.panzer_iv_f2"));
            Assert.That(pz.Defender, Is.EqualTo("vehicle.sov.t_70"));
            Assert.That(pz.AttackerTraining, Is.EqualTo(50));
            Assert.That(pz.MaxTicks, Is.EqualTo(300 * Tps));
        }

        [TestCase("\"vehicle.sov.t_70\", \"training\": 50}", "\"vehicle.sov.t_99\", \"training\": 50}", TestName = "Load_VehiculeInconnu_Refuse")]
        [TestCase("{\"vehicle\": \"vehicle.ger.panzer_iv_f2\", \"training\": 50}", "{\"vehicle\": \"vehicle.ger.opel_blitz\", \"training\": 50}",
            TestName = "Load_VehiculeSansCanon_Refuse")]
        [TestCase("[200, 500, 1000]", "[500, 200, 1000]", TestName = "Load_DistancesNonCroissantes_Refuse")]
        [TestCase("\"margin_m\": 12", "\"margin_m\": 13", TestName = "Load_CarteTropGrande_Refuse")]
        [TestCase("{\"vehicle\": \"vehicle.ger.panzer_iv_f2\", \"training\": 50}", "{\"vehicle\": \"vehicle.ger.panzer_iv_f2\", \"training\": 101}",
            TestName = "Load_EntrainementHorsBornes_Refuse")]
        [TestCase("\"max_duration_s\": 300,", "\"max_duration_s\": 300, \"crew\": 3,", TestName = "Load_CleInconnue_Refuse")]
        public void Load_Refus(string from, string to)
        {
            string text = Replace(Text, from, to);
            Assert.Throws<JsonDataException>(() => Scenarios(text));
        }

        [Test]
        public void Run_DistanceHorsMatrice_Refuse()
        {
            Assert.Throws<ArgumentException>(() => Bench().Run(Scenario(PanzerVsT70), 300, 1));
        }

        [Test]
        public void Run_MemeGraine_MemeResultat_QuelQueSoitLOrdre()
        {
            VehicleDuelBench bench = Bench();
            VehicleDuelScenario s = Scenario(PanzerVsT70);
            VehicleDuelResult a = bench.Run(s, 500, 3);
            bench.Run(s, 200, 9);
            VehicleDuelResult b = bench.Run(s, 500, 3);
            VehicleDuelResult c = Bench().Run(s, 500, 3);
            Assert.That(b, Is.EqualTo(a));
            Assert.That(c, Is.EqualTo(a));
            VehicleDuelSummary many = bench.RunMany(s, 500, 3, 2);
            var sum = new VehicleDuelSummary();
            sum.Add(a);
            sum.Add(bench.Run(s, 500, 4));
            Assert.That(many.Hash, Is.EqualTo(sum.Hash), "RunMany = Run graine par graine, dans l'ordre");
        }

        [Test]
        public void Duel_FinitQuandUnCampNePeutPlusTirer()
        {
            VehicleDuel duel = Bench().Start(Scenario(PanzerVsT70), 500, 5);
            Assert.That(duel.IsOver, Is.False);
            Assert.That(FVec2.DistanceSquared(duel.Movement.PositionOf(VehicleDuel.Attacker), duel.Movement.PositionOf(VehicleDuel.Defender)),
                Is.EqualTo((Fix)(500 * 500)));
            while (!duel.IsOver)
            {
                duel.Step();
            }
            VehicleDuelResult r = duel.Result;
            Assert.That(r.Ticks, Is.EqualTo(duel.Tick));
            Assert.That(r.Winner, Is.EqualTo(VehicleDuel.Attacker), "graine 5 : le Panzer IV gagne");
            Assert.That(duel.Damage.CanFireMainGun(VehicleDuel.Defender), Is.False);
            Assert.That(duel.Damage.CanFireMainGun(VehicleDuel.Attacker), Is.True);
            Assert.That(r.AttackerShots, Is.EqualTo(duel.Gunnery.ShotsFiredOf(VehicleDuel.Attacker)));
            Assert.That(r.AttackerShots, Is.GreaterThan(0));
            duel.Step();
            Assert.That(duel.Tick, Is.EqualTo(r.Ticks), "plus rien ne bouge après la fin");
        }

        [Test]
        public void Duel_PlafondDeDuree_Nul()
        {
            string text = Replace(Text, "\"max_duration_s\": 300,", "\"max_duration_s\": 1,");
            VehicleDuelResult r = Bench().Run(Scenario(PanzerVsT70, text), 1000, 1);
            Assert.That(r.Winner, Is.EqualTo(-1));
            Assert.That(r.Ticks, Is.EqualTo(Tps));
        }

        [Test]
        public void Matrice_ChaqueCaseSeJoue_EtLesDeuxCampsTirent()
        {
            VehicleDuelBench bench = Bench();
            DataRegistry<VehicleDuelScenario> all = Scenarios();
            for (int s = 0; s < all.Count; s++)
            {
                for (int d = 0; d < all[s].DistanceCount; d++)
                {
                    VehicleDuelSummary sum = bench.RunMany(all[s], all[s].DistanceAt(d), 1, 2);
                    TestContext.WriteLine($"{all[s].Id} à {all[s].DistanceAt(d)} m : {sum.AttackerWins}/{sum.DefenderWins}/{sum.Draws}, "
                        + $"{sum.TotalTicks / (2.0 * Tps):F1} s, coups {sum.AttackerShots}/{sum.DefenderShots}");
                    Assert.That(sum.Runs, Is.EqualTo(2));
                    Assert.That(sum.AttackerWins + sum.DefenderWins + sum.Draws, Is.EqualTo(2));
                    Assert.That(sum.AttackerShots, Is.GreaterThan(0), $"{all[s].Id} à {all[s].DistanceAt(d)} m : l'attaquant tire");
                    Assert.That(sum.MinTicks, Is.GreaterThan(0));
                    Assert.That(sum.MaxTicks, Is.LessThanOrEqualTo(all[s].MaxTicks));
                }
            }
        }

        [Test]
        public void Sprint_CharMoyenBatCharLegerA500m_AuMoins90Pourcent()
        {
            int runs = Duels(30);
            VehicleDuelSummary sum = Bench().RunMany(Scenario(PanzerVsT70), 500, 1, runs);
            TestContext.WriteLine($"S5 critère 2 : Panzer IV bat T-70 à 500 m dans {sum.AttackerWins}/{runs} duels "
                + $"({sum.DefenderWins} défaites, {sum.Draws} nuls ; durée moyenne {sum.TotalTicks / (double)(runs * Tps):F1} s)");
            Assert.That(sum.AttackerWins * 10, Is.GreaterThanOrEqualTo(runs * 9), "nuls comptés comme défaites");
        }

        [Test]
        public void Step_ZeroAllocationParTick()
        {
            VehicleDuel duel = Bench().Start(Scenario("vduel.panzer_iv_vs_m42"), 1000, 2);
            duel.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 10 * Tps && !duel.IsOver; t++)
            {
                duel.Step();
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
