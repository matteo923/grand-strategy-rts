// T-S5-03 : tests d'acceptation de la balistique, écrits depuis la spécification du ticket et la roadmap (S5) :
// T_eff = t / cos θ avec cos θ = -d·n ; m = P(d) × U / (T_eff × K_mat), U ~ U(0,9 ; 1,1) ; percée si m ≥ 1 ; ricochet
// au-delà de 70° (perforant) ou 72° (charge creuse) sauf surcalibre (calibre ≥ 3 × t) ; charge creuse constante avec la
// distance, explosif proportionnel au calibre ; après pénétration, 1 à 3 composants le long de la trajectoire et des
// équipiers d'autant plus nombreux que m est grand. Cas de référence : tests/golden/penetration_cases.json.
using System;
using System.Collections.Generic;
using System.IO;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class BallisticsTests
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

        private static string RulesText => RepoFile("data", "base", "vehicles", "ballistics.json");

        internal static BallisticsRules Rules() => BallisticsRules.Load(new StrictJsonReader(), RulesText, "ballistics.json");

        private static DataRegistry<VehicleDefinition> Vehicles() =>
            VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DataRegistry<ShellDefinition> Shells() =>
            ShellDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "shells.json"), "shells.json");

        private static (VehicleDefinition, VehicleGeometry) Shipped(string vehicleId)
        {
            DataRegistry<VehicleDefinition> vehicles = Vehicles();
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

        private static ShellDefinition Shell(string id)
        {
            DataRegistry<ShellDefinition> shells = Shells();
            return shells[shells.IndexOf(id)];
        }

        private static Fix F(int v) => (Fix)v;

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static Fix Parse(JsonValue v) => v.AsFix();

        // ---- Cas de référence (golden) ----

        [Test]
        public void Golden_CasDeReference_ResultatsAttendus()
        {
            JsonValue doc = new StrictJsonReader().Parse(RepoFile("tests", "golden", "penetration_cases.json"), "penetration_cases.json");
            var shells = new Dictionary<string, ShellDefinition>(StringComparer.Ordinal);
            JsonValue list = doc.Get("shells");
            for (int i = 0; i < list.Count; i++)
            {
                ShellDefinition s = ShellDefinition.Parse(list[i]);
                shells.Add(s.Id, s);
            }
            BallisticsRules rules = Rules();
            string[] materials = { "rolled", "cast", "face_hardened" };
            string[] outcomes = { "ricochet", "stopped", "penetrated" };
            JsonValue cases = doc.Get("cases");
            Assert.That(cases.Count, Is.GreaterThanOrEqualTo(15), "tableau de cas de référence");
            var failures = new List<string>();
            for (int i = 0; i < cases.Count; i++)
            {
                JsonValue c = cases[i];
                string name = c.Get("name").AsString();
                var face = new ArmorFace(Parse(c.Get("thickness_mm")), Fix.Zero, (ArmorMaterial)Array.IndexOf(materials, c.Get("material").AsString()));
                Fix cos = Ballistics.CosOfDegrees(Parse(c.Get("angle_deg")));
                ShotResult r = Ballistics.Penetrate(shells[c.Get("shell").AsString()], Parse(c.Get("range_m")), cos, face, rules, Parse(c.Get("roll")));
                string expected = c.Get("outcome").AsString();
                string actual = outcomes[(int)r.Outcome];
                JsonValue margin = c.Get("margin");
                bool marginOk = margin.Kind == JsonKind.Null ? r.Margin == Fix.MaxValue : Math.Abs(D(r.Margin) - D(margin.AsFix())) < 1e-3;
                if (actual != expected || !marginOk)
                {
                    failures.Add($"{name} : attendu {expected} m = {(margin.Kind == JsonKind.Null ? "∞" : margin.NumberText)}, obtenu {actual} m = {D(r.Margin):F4}");
                }
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        // ---- Règles livrées ----

        [Test]
        public void Rules_Livrees_ValeursDeLaRoadmap()
        {
            BallisticsRules r = Rules();
            Assert.That(r.MaterialFactor(ArmorMaterial.Rolled), Is.EqualTo(Fix.One));
            Assert.That(r.MaterialFactor(ArmorMaterial.Cast), Is.EqualTo(Fix.FromRatio(95, 100)));
            Assert.That(r.MaterialFactor(ArmorMaterial.FaceHardened), Is.EqualTo(Fix.FromRatio(110, 100)));
            Assert.That(r.RicochetDeg(ShellKind.ArmorPiercing), Is.EqualTo(F(70)));
            Assert.That(r.RicochetDeg(ShellKind.HollowCharge), Is.EqualTo(F(72)));
            Assert.That(r.OvermatchRatio, Is.EqualTo(F(3)));
            Assert.That(r.RollMin, Is.EqualTo(Fix.FromRatio(9, 10)));
            Assert.That(r.RollMax, Is.EqualTo(Fix.FromRatio(11, 10)));
            Assert.That((r.MinComponentHits, r.MaxComponentHits), Is.EqualTo((1, 3)));
            Assert.That(RulesText, Does.Contain("\"certainty\""));
            Assert.That(RulesText, Does.Contain("docs/design/roadmap.md"));
        }

        [Test]
        public void Rules_Incoherences_Refusees()
        {
            Assert.Throws<JsonDataException>(() => BallisticsRules.Load(new StrictJsonReader(),
                RulesText.Replace("\"min\": 0.9", "\"min\": 1.2"), "ballistics.json"), "tirage minimal au-dessus du maximal");
            Assert.Throws<JsonDataException>(() => BallisticsRules.Load(new StrictJsonReader(),
                RulesText.Replace("\"overmatch_ratio\"", "\"overmatch\""), "ballistics.json"), "clé inconnue");
        }

        [Test]
        public void CrewHitCount_MargePlusGrande_PlusDEquipiers()
        {
            BallisticsRules r = Rules();
            int previous = 0;
            for (int tenth = 10; tenth <= 100; tenth++)
            {
                int n = Ballistics.CrewHitCount(Fix.FromRatio(tenth, 10), r);
                Assert.That(n, Is.GreaterThanOrEqualTo(Math.Max(1, previous)), $"m = {tenth / 10.0}");
                Assert.That(n, Is.LessThanOrEqualTo(r.MaxCrewHits));
                previous = n;
            }
            Assert.That(Ballistics.CrewHitCount(F(10), r), Is.GreaterThan(Ballistics.CrewHitCount(Fix.One, r)));
            Assert.That(Ballistics.CrewHitCount(Fix.MaxValue, r), Is.EqualTo(r.MaxCrewHits), "face ouverte");
        }

        // ---- ResolveShot sur les véhicules livrés ----

        // Tir horizontal de shooter vers le centre de la coque à mi-hauteur ; faux si le tir manque.
        private static bool Fire(VehicleDefinition v, VehicleGeometry g, VehiclePose pose, FVec3 shooter, out ArmorHit hit)
        {
            FVec3 aim = pose.Position + new FVec3(Fix.Zero, Fix.Zero, g.HullSize.Z / F(3));
            FVec3 to = shooter + ((aim - shooter) * F(2));
            return VehicleHitTest.Raycast(v, g, pose, shooter, to, out hit);
        }

        [Test]
        public void ResolveShot_TirDeFlanc_PerceDesQuePdDepasseLEpaisseurEffective()
        {
            BallisticsRules rules = Rules();
            (VehicleDefinition t70, VehicleGeometry gT70) = Shipped("vehicle.sov.t_70");
            (VehicleDefinition pz, VehicleGeometry gPz) = Shipped("vehicle.ger.panzer_iv_f2");
            var duels = new[]
            {
                (Shell("shell.ger.pzgr39_kwk40_l43"), t70, gT70),
                (Shell("shell.ger.pzgr_kwk30"), t70, gT70),
                (Shell("shell.sov.br240_20k"), pz, gPz),
            };
            Span<int> components = stackalloc int[rules.MaxComponentHits];
            Span<int> crew = stackalloc int[rules.MaxCrewHits];
            int guaranteed = 0, impossible = 0;
            foreach ((ShellDefinition shell, VehicleDefinition v, VehicleGeometry g) in duels)
            {
                var pose = new VehiclePose(new FVec3(F(3000), F(3000), Fix.Zero), Fix.Zero, Fix.Zero);
                for (int range = 100; range <= 2000; range += 100)
                {
                    for (int offset = -30; offset <= 30; offset += 15)
                    {
                        // Flanc gauche (+Y), décalé de offset degrés autour de la normale.
                        Fix a = Ballistics.CosOfDegrees(F(90 + offset)), b = Ballistics.CosOfDegrees(F(offset));
                        FVec3 shooter = pose.Position + new FVec3(a * F(range), b * F(range), g.HullSize.Z / F(3));
                        Assert.That(Fire(v, g, pose, shooter, out ArmorHit hit), Is.True);
                        Assert.That(hit.Side, Is.EqualTo(ArmorSide.Side), "tir de flanc");
                        for (ulong seed = 0; seed < 8; seed++)
                        {
                            var rng = Pcg32.ForStream(seed, "tir");
                            ShotResult r = Ballistics.ResolveShot(shell, shooter, g, pose, hit, rules, rng, components, crew);
                            Fix resisted = r.EffectiveThicknessMm * rules.MaterialFactor(hit.Face.Material);
                            Assert.That(r.Roll, Is.InRange(rules.RollMin, rules.RollMax));
                            Assert.That(r.Outcome, Is.Not.EqualTo(ShotOutcome.Ricochet), "flanc à moins de 70° : pas de ricochet");
                            if (r.PenetrationMm * rules.RollMin > resisted)
                            {
                                guaranteed++;
                                Assert.That(r.Outcome, Is.EqualTo(ShotOutcome.Penetrated), $"{shell.Id} à {range} m, {offset}° : P(d) dépasse T_eff");
                            }
                            else if (r.PenetrationMm * rules.RollMax < resisted)
                            {
                                impossible++;
                                Assert.That(r.Outcome, Is.EqualTo(ShotOutcome.Stopped), $"{shell.Id} à {range} m, {offset}°");
                            }
                            Assert.That(r.Outcome == ShotOutcome.Penetrated, Is.EqualTo(r.Margin >= Fix.One), "percée si et seulement si m ≥ 1");
                        }
                    }
                }
            }
            Assert.That(guaranteed, Is.GreaterThan(0));
            Assert.That(impossible, Is.GreaterThan(0));
        }

        [Test]
        public void ResolveShot_Penetration_ComposantsLeLongDeLaTrajectoireEtEquipage()
        {
            BallisticsRules rules = Rules();
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.sov.t_70");
            ShellDefinition shell = Shell("shell.ger.pzgr39_kwk40_l43");
            var pose = new VehiclePose(new FVec3(F(1000), F(1000), Fix.Zero), Fix.Zero, Fix.Zero);
            FVec3 shooter = pose.Position + new FVec3(Fix.Zero, F(500), g.HullSize.Z / F(3));
            Assert.That(Fire(v, g, pose, shooter, out ArmorHit hit), Is.True);
            int[] components = new int[rules.MaxComponentHits];
            int[] crew = new int[rules.MaxCrewHits];
            var counts = new HashSet<int>();
            for (ulong seed = 0; seed < 40; seed++)
            {
                ShotResult r = Ballistics.ResolveShot(shell, shooter, g, pose, hit, rules, Pcg32.ForStream(seed, "tir"), components, crew);
                Assert.That(r.Outcome, Is.EqualTo(ShotOutcome.Penetrated), "105 mm contre 15 mm de flanc");
                Assert.That(r.ComponentHits, Is.InRange(0, rules.MaxComponentHits));
                Assert.That(r.CrewHits, Is.EqualTo(Math.Min(Ballistics.CrewHitCount(r.Margin, rules), CrewIn(g, hit.Part))));

                // Composants : préfixe des boîtes de composants traversées, dans l'ordre de la trajectoire.
                FVec3 dir = (hit.Point - shooter).Normalized();
                var path = new InternalHit[g.Components.Count + g.Crew.Count];
                int n = VehicleHitTest.InternalHits(g, pose, hit.Point, hit.Point + (dir * (g.BoundingRadius * F(2))), path);
                var along = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    if (path[i].Kind == InternalKind.Component)
                    {
                        along.Add(path[i].Index);
                    }
                }
                Assert.That(along, Is.Not.Empty, "le tir de flanc traverse des composants");
                Assert.That(r.ComponentHits, Is.InRange(Math.Min(rules.MinComponentHits, along.Count), Math.Min(rules.MaxComponentHits, along.Count)));
                for (int i = 0; i < r.ComponentHits; i++)
                {
                    Assert.That(components[i], Is.EqualTo(along[i]));
                }
                counts.Add(r.ComponentHits);
                for (int i = 0; i < r.CrewHits; i++)
                {
                    Assert.That(g.Crew[crew[i]].Part, Is.EqualTo(hit.Part), "équipiers de la partie percée");
                }
            }
            Assert.That(counts.Count, Is.GreaterThan(1), "1 à 3 composants : le nombre varie avec le tirage");
        }

        private static int CrewIn(VehicleGeometry g, VehiclePart part)
        {
            int n = 0;
            for (int i = 0; i < g.Crew.Count; i++)
            {
                n += g.Crew[i].Part == part ? 1 : 0;
            }
            return n;
        }

        [Test]
        public void ResolveShot_FaceAvantNonPercee_AucunDegat()
        {
            BallisticsRules rules = Rules();
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.ger.panzer_iv_f2");
            var pose = new VehiclePose(new FVec3(F(1000), F(1000), Fix.Zero), Fix.Zero, Fix.Zero);
            FVec3 shooter = pose.Position + new FVec3(F(1000), Fix.Zero, g.HullSize.Z / F(3));
            Assert.That(Fire(v, g, pose, shooter, out ArmorHit hit), Is.True);
            Assert.That(hit.Side, Is.EqualTo(ArmorSide.Front));
            Span<int> components = stackalloc int[rules.MaxComponentHits];
            Span<int> crew = stackalloc int[rules.MaxCrewHits];
            ShotResult r = Ballistics.ResolveShot(Shell("shell.sov.br240_20k"), shooter, g, pose, hit, rules, Pcg32.ForStream(1, "tir"), components, crew);
            Assert.That(r.Outcome, Is.EqualTo(ShotOutcome.Stopped), "35 mm à 1 000 m contre 50 mm");
            Assert.That((r.ComponentHits, r.CrewHits), Is.EqualTo((0, 0)));
            Assert.That(D(r.RangeM), Is.EqualTo(1000 - D(g.HullSize.X) / 2).Within(0.01));
        }

        [Test]
        public void ResolveShot_MemeEtatDuFlux_MemeResultat_SansAllocation()
        {
            BallisticsRules rules = Rules();
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.sov.t_70");
            ShellDefinition shell = Shell("shell.ger.pzgr39_kwk40_l43");
            var pose = new VehiclePose(new FVec3(F(1000), F(1000), Fix.Zero), Fix.Zero, Fix.Zero);
            FVec3 shooter = pose.Position + new FVec3(F(300), F(400), g.HullSize.Z / F(3));
            Assert.That(Fire(v, g, pose, shooter, out ArmorHit hit), Is.True);
            int[] c1 = new int[rules.MaxComponentHits], k1 = new int[rules.MaxCrewHits];
            int[] c2 = new int[rules.MaxComponentHits], k2 = new int[rules.MaxCrewHits];
            ShotResult a = Ballistics.ResolveShot(shell, shooter, g, pose, hit, rules, Pcg32.ForStream(7, "tir"), c1, k1);
            ShotResult b = Ballistics.ResolveShot(shell, shooter, g, pose, hit, rules, Pcg32.ForStream(7, "tir"), c2, k2);
            Assert.That((a.Outcome, a.Roll, a.Margin, a.ComponentHits, a.CrewHits), Is.EqualTo((b.Outcome, b.Roll, b.Margin, b.ComponentHits, b.CrewHits)));
            Assert.That(c1, Is.EqualTo(c2));
            Assert.That(k1, Is.EqualTo(k2));

            Pcg32 rng = Pcg32.ForStream(3, "tir");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
            {
                Ballistics.ResolveShot(shell, shooter, g, pose, hit, rules, rng, c1, k1);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
