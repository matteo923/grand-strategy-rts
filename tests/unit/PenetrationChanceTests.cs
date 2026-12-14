// T-S5-09 : tests d'acceptation de la jauge de pénétration, écrits depuis la spécification du ticket et la roadmap (S5) :
// EstimatePenetrationChance est pure et sans aléatoire ; elle donne la probabilité que la face soit percée, U étant uniforme
// entre les bornes de ballistics.json : percée si m = P(d) × U / (T_eff × K_mat) ≥ 1, jamais en cas de ricochet (au-delà de
// 70° pour un perforant, 72° pour une charge creuse, sauf surcalibre), toujours contre une face ouverte. Elle doit annoncer
// ce que ResolveShot fera : même distance, même angle, même issue en moyenne.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class PenetrationChanceTests
    {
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

        private static string RepoFile(params string[] parts) => File.ReadAllText(Path.Combine(Root(), Path.Combine(parts)));

        private static BallisticsRules Rules() =>
            BallisticsRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "ballistics.json"), "ballistics.json");

        private static ShellDefinition Shell(string id)
        {
            DataRegistry<ShellDefinition> shells = ShellDefinition.Load(new StrictJsonReader(),
                RepoFile("data", "base", "weapons", "shells.json"), "shells.json");
            return shells[shells.IndexOf(id)];
        }

        private static (VehicleDefinition, VehicleGeometry) Shipped(string vehicleId)
        {
            DataRegistry<VehicleDefinition> vehicles = VehicleDefinition.Load(new StrictJsonReader(),
                RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");
            DataRegistry<VehicleGeometry> geometries = VehicleGeometry.Load(new StrictJsonReader(),
                RepoFile("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", vehicles);
            for (int i = 0; i < geometries.Count; i++)
            {
                if (geometries[i].VehicleId == vehicleId)
                {
                    return (vehicles[vehicles.IndexOf(vehicleId)], geometries[i]);
                }
            }
            Assert.Fail("géométrie absente : " + vehicleId);
            return default;
        }

        private static Fix F(int v) => (Fix)v;

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static readonly string[] AllShells =
        {
            "shell.ger.pzgr39_kwk40_l43", "shell.sov.br240_m42", "shell.sov.br240_20k", "shell.ger.rpzb_54", "shell.ger.sprgr34_75",
        };

        [Test]
        public void Estimate_FaceOuverte_Certaine()
        {
            var open = new ArmorFace(Fix.Zero, Fix.Zero, ArmorMaterial.Rolled);
            Assert.That(Ballistics.EstimatePenetrationChance(Shell("shell.sov.br240_20k"), F(2000), Fix.FromRatio(1, 10), open, Rules()),
                Is.EqualTo(Fix.One));
        }

        [Test]
        public void Estimate_Ricochet_Nulle_SaufSurcalibre()
        {
            BallisticsRules rules = Rules();
            Fix cos75 = Ballistics.CosOfDegrees(F(75));
            // Perforant de 75 mm contre 30 mm à 75° : ricochet, même si la pénétration suffirait sans lui.
            var face = new ArmorFace(F(30), Fix.Zero, ArmorMaterial.Rolled);
            Assert.That(Ballistics.EstimatePenetrationChance(Shell("shell.ger.pzgr39_kwk40_l43"), F(100), cos75, face, rules), Is.EqualTo(Fix.Zero));
            // Surcalibre (75 ≥ 3 × 10) : pas de ricochet, 10 mm à 75° (38,6 mm effectifs) toujours percés.
            var thin = new ArmorFace(F(10), Fix.Zero, ArmorMaterial.Rolled);
            Assert.That(Ballistics.EstimatePenetrationChance(Shell("shell.ger.pzgr39_kwk40_l43"), F(100), cos75, thin, rules), Is.EqualTo(Fix.One));
            // Charge creuse : seuil à 72°, donc 71° ne ricoche pas et 73° ricoche.
            var thick = new ArmorFace(F(40), Fix.Zero, ArmorMaterial.Rolled); // 88 < 3 × 40 : pas de surcalibre
            ShellDefinition rocket = Shell("shell.ger.rpzb_54");
            Assert.That(Ballistics.EstimatePenetrationChance(rocket, F(100), Ballistics.CosOfDegrees(F(71)), thick, rules), Is.GreaterThan(Fix.Zero));
            Assert.That(Ballistics.EstimatePenetrationChance(rocket, F(100), Ballistics.CosOfDegrees(F(73)), thick, rules), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void Estimate_EgaleLaFractionDesTiragesQuiPercent()
        {
            // Pour chaque cas, la jauge vaut la fraction des tirages U (grille fine sur [min, max)) que Penetrate perce,
            // à 1/400 près ; elle vaut exactement 1 quand le tirage le plus bas perce et 0 quand le plus haut ne perce pas.
            BallisticsRules rules = Rules();
            const int Steps = 400;
            Fix width = rules.RollMax - rules.RollMin;
            int intermediate = 0;
            foreach (string id in AllShells)
            {
                ShellDefinition shell = Shell(id);
                foreach (int range in new[] { 100, 400, 800, 1200, 1700, 2000 })
                {
                    foreach (int angle in new[] { 0, 20, 45, 60, 69 })
                    {
                        foreach (int t in new[] { 8, 15, 30, 45, 60, 80 })
                        {
                            foreach (ArmorMaterial material in new[] { ArmorMaterial.Rolled, ArmorMaterial.Cast, ArmorMaterial.FaceHardened })
                            {
                                var face = new ArmorFace(F(t), Fix.Zero, material);
                                Fix cos = Ballistics.CosOfDegrees(F(angle));
                                Fix chance = Ballistics.EstimatePenetrationChance(shell, F(range), cos, face, rules);
                                Assert.That(chance, Is.InRange(Fix.Zero, Fix.One));
                                int pierced = 0;
                                for (int k = 0; k < Steps; k++)
                                {
                                    Fix roll = rules.RollMin + (width * Fix.FromRatio((2 * k) + 1, 2 * Steps));
                                    if (Ballistics.Penetrate(shell, F(range), cos, face, rules, roll).Outcome == ShotOutcome.Penetrated)
                                    {
                                        pierced++;
                                    }
                                }
                                string what = $"{id} {range} m {angle}° {t} mm {material}";
                                Assert.That(D(chance), Is.EqualTo(pierced / (double)Steps).Within(1.0 / Steps), what);
                                if (Ballistics.Penetrate(shell, F(range), cos, face, rules, rules.RollMin).Outcome == ShotOutcome.Penetrated)
                                {
                                    Assert.That(chance, Is.EqualTo(Fix.One), what + " : tirage le plus bas percé");
                                }
                                if (pierced > 0 && pierced < Steps)
                                {
                                    intermediate++;
                                }
                            }
                        }
                    }
                }
            }
            Assert.That(intermediate, Is.GreaterThan(20), "trop peu de cas incertains pour éprouver l'estimation");
        }

        [Test]
        public void Estimate_TirDeFlanc_CertainQuandPdDepasseLEpaisseurEffective()
        {
            // Critère du sprint, vu par la jauge : P(d) × U_min ≥ T_eff × K_mat → 1 ; P(d) × U_max < T_eff × K_mat → 0.
            BallisticsRules rules = Rules();
            ShellDefinition shell = Shell("shell.ger.pzgr39_kwk40_l43");
            var side = new ArmorFace(F(30), Fix.Zero, ArmorMaterial.Rolled);
            Assert.That(Ballistics.EstimatePenetrationChance(shell, F(2000), Fix.One, side, rules), Is.EqualTo(Fix.One));
            var thick = new ArmorFace(F(150), Fix.Zero, ArmorMaterial.Rolled);
            Assert.That(Ballistics.EstimatePenetrationChance(shell, F(100), Fix.One, thick, rules), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void Estimate_DecroitAvecDistanceEpaisseurEtAngle()
        {
            BallisticsRules rules = Rules();
            ShellDefinition shell = Shell("shell.sov.br240_m42");
            var face = new ArmorFace(F(50), Fix.Zero, ArmorMaterial.Rolled);
            Fix previous = Fix.One;
            for (int range = 100; range <= 2000; range += 50)
            {
                Fix c = Ballistics.EstimatePenetrationChance(shell, F(range), Fix.One, face, rules);
                Assert.That(c, Is.LessThanOrEqualTo(previous), $"{range} m");
                previous = c;
            }
            previous = Fix.One;
            for (int t = 30; t <= 90; t++)
            {
                Fix c = Ballistics.EstimatePenetrationChance(shell, F(800), Fix.One, new ArmorFace(F(t), Fix.Zero, ArmorMaterial.Rolled), rules);
                Assert.That(c, Is.LessThanOrEqualTo(previous), $"{t} mm");
                previous = c;
            }
            previous = Fix.One;
            for (int angle = 0; angle <= 69; angle++)
            {
                Fix c = Ballistics.EstimatePenetrationChance(shell, F(300), Ballistics.CosOfDegrees(F(angle)),
                    new ArmorFace(F(25), Fix.Zero, ArmorMaterial.Rolled), rules);
                Assert.That(c, Is.LessThanOrEqualTo(previous), $"{angle}°");
                previous = c;
            }
        }

        [Test]
        public void Estimate_AnnonceCeQueResolveShotFera()
        {
            // Canon M-42 contre l'avant de coque du Panzer IV : on cherche une distance où la jauge hésite, puis 3 000 tirs
            // ResolveShot (graines différentes) percent dans la proportion annoncée, à 3 points près.
            BallisticsRules rules = Rules();
            ShellDefinition shell = Shell("shell.sov.br240_m42");
            (VehicleDefinition def, VehicleGeometry geo) = Shipped("vehicle.ger.panzer_iv_f2");
            var pose = new VehiclePose(FVec3.Zero, Fix.Zero, Fix.Zero);
            FVec3 aim = new FVec3(geo.HullSize.X / F(2), Fix.Zero, Fix.FromRatio(1, 2));
            bool found = false;
            for (int range = 100; range <= 2000 && !found; range += 25)
            {
                var shooter = new FVec3(F(range), Fix.Zero, Fix.One);
                Assert.That(VehicleHitTest.Raycast(def, geo, pose, shooter, aim - (shooter - aim), out ArmorHit hit), Is.True);
                Assert.That(hit.Part == VehiclePart.Hull && hit.Side == ArmorSide.Front, Is.True);
                Fix chance = Ballistics.EstimatePenetrationChance(shell, shooter, hit, rules);
                if (chance < Fix.FromRatio(1, 5) || chance > Fix.FromRatio(4, 5))
                {
                    continue;
                }
                found = true;
                int[] components = new int[rules.MaxComponentHits];
                int[] crew = new int[rules.MaxCrewHits];
                const int Shots = 3000;
                int pierced = 0;
                for (int s = 0; s < Shots; s++)
                {
                    var rng = Pcg32.ForStream((ulong)s + 1, "tir");
                    if (Ballistics.ResolveShot(shell, shooter, geo, pose, hit, rules, rng, components, crew).Outcome == ShotOutcome.Penetrated)
                    {
                        pierced++;
                    }
                }
                Assert.That(pierced / (double)Shots, Is.EqualTo(D(chance)).Within(0.03), $"{range} m");
            }
            Assert.That(found, Is.True, "aucune distance incertaine pour le M-42 contre l'avant du Panzer IV");
        }

        [Test]
        public void Estimate_SurchargeDuPointDImpact_MemeTermesQueResolveShot()
        {
            BallisticsRules rules = Rules();
            ShellDefinition shell = Shell("shell.ger.pzgr39_kwk40_l43");
            (VehicleDefinition def, VehicleGeometry geo) = Shipped("vehicle.sov.t_70");
            var pose = new VehiclePose(FVec3.Zero, Fix.FromRatio(1, 3), Fix.Zero);
            var shooter = new FVec3(F(-600), F(250), F(2));
            Assert.That(VehicleHitTest.Raycast(def, geo, pose, shooter, new FVec3(F(5), F(-2), Fix.One), out ArmorHit hit), Is.True);
            ShotResult r = Ballistics.ResolveShot(shell, shooter, geo, pose, hit, rules, Pcg32.ForStream(7, "tir"), new int[8], new int[8]);
            Fix expected = Ballistics.EstimatePenetrationChance(shell, r.RangeM, r.CosAngle, hit.Face, rules);
            Assert.That(Ballistics.EstimatePenetrationChance(shell, shooter, hit, rules), Is.EqualTo(expected));
        }

        [Test]
        public void Estimate_PureEtSansAllocation()
        {
            BallisticsRules rules = Rules();
            ShellDefinition shell = Shell("shell.sov.br240_m42");
            var face = new ArmorFace(F(50), F(9), ArmorMaterial.Rolled);
            Fix first = Ballistics.EstimatePenetrationChance(shell, F(1100), Fix.One, face, rules);
            Ballistics.EstimatePenetrationChance(shell, F(1100), Fix.One, face, rules);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Fix sum = Fix.Zero;
            for (int i = 0; i < 1000; i++)
            {
                sum += Ballistics.EstimatePenetrationChance(shell, F(1100), Fix.One, face, rules);
            }
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(after - before, Is.EqualTo(0), "allocation dans EstimatePenetrationChance");
            Assert.That(sum, Is.EqualTo(first * F(1000)), "même entrée, même résultat");
        }
    }
}
