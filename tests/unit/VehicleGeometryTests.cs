// T-S5-02 : tests d'acceptation de la géométrie des véhicules, écrits depuis la spécification du ticket et la roadmap (S5) :
// boîtes orientées pour la coque et la tourelle, boîtes internes pour les composants (et les postes d'équipage, touchés
// après pénétration), lancer de rayon qui rend la face de blindage touchée et sa normale (pente incluse : cos θ = -d·n),
// présélection par grille (piège du sprint : jamais de test de toutes les boîtes), même résultat que la force brute.
// Les documents jouets ci-dessous ne sont pas des données de jeu.
using System;
using System.IO;
using System.Linq;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class VehicleGeometryTests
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

        private static DataRegistry<VehicleDefinition> Vehicles() =>
            VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DataRegistry<VehicleGeometry> Geometries(DataRegistry<VehicleDefinition> vehicles) =>
            VehicleGeometry.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", vehicles);

        private static (VehicleDefinition, VehicleGeometry) Shipped(string vehicleId)
        {
            DataRegistry<VehicleDefinition> vehicles = Vehicles();
            DataRegistry<VehicleGeometry> geometries = Geometries(vehicles);
            VehicleDefinition v = vehicles[vehicles.IndexOf(vehicleId)];
            for (int i = 0; i < geometries.Count; i++)
            {
                if (geometries[i].VehicleId == vehicleId)
                {
                    return (v, geometries[i]);
                }
            }
            Assert.Fail("géométrie absente : " + vehicleId);
            return default;
        }

        private static Fix F(int v) => (Fix)v;

        private static Fix R(int num, int den) => Fix.FromRatio(num, den);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static VehiclePose At(int x, int y, Fix hullYaw, Fix turretYaw) => new VehiclePose(new FVec3(F(x), F(y), Fix.Zero), hullYaw, turretYaw);

        // ---- Données livrées ----

        [Test]
        public void Shipped_UneGeometrieParVehicule_ChargeeContreLesDefinitions()
        {
            DataRegistry<VehicleDefinition> vehicles = Vehicles();
            DataRegistry<VehicleGeometry> geometries = Geometries(vehicles);
            string[] covered = Enumerable.Range(0, geometries.Count).Select(i => geometries[i].VehicleId).OrderBy(s => s, StringComparer.Ordinal).ToArray();
            string[] expected = Enumerable.Range(0, vehicles.Count).Select(i => vehicles.IdAt(i)).OrderBy(s => s, StringComparer.Ordinal).ToArray();
            Assert.That(covered, Is.EqualTo(expected));
            for (int i = 0; i < geometries.Count; i++)
            {
                VehicleGeometry g = geometries[i];
                VehicleDefinition v = vehicles[vehicles.IndexOf(g.VehicleId)];
                Assert.That(g.HasTurret, Is.EqualTo(v.HasTurret), g.Id);
                Assert.That(g.Components.Count, Is.EqualTo(v.Components.Count), g.Id + " : une boîte par composant");
                Assert.That(g.Crew.Count, Is.EqualTo(v.Crew.Count), g.Id + " : une boîte par poste");
                Assert.That(g.BoundingRadius, Is.GreaterThan(g.HullSize.X / F(2)), g.Id + " : rayon englobant");
            }
        }

        [Test]
        public void Shipped_DimensionsRenvoyeesADocsHistorical_AvecCertitude()
        {
            string table = RepoFile("docs", "historical", "vehicules.md");
            string json = RepoFile("data", "base", "vehicles", "vehicle_geometry.json");
            DataRegistry<VehicleGeometry> geometries = Geometries(Vehicles());
            for (int i = 0; i < geometries.Count; i++)
            {
                Assert.That(table, Does.Contain(geometries[i].Id), "ligne de dimensions dans docs/historical/vehicules.md");
            }
            Assert.That(json, Does.Contain("\"certainty\": \"incertain\""));
            Assert.That(json, Does.Contain("docs/historical/vehicules.md"));
        }

        // ---- Contrôles du chargeur (documents jouets) ----

        private const string Box = "{\"at_m\": [0, 0, 0], \"size_m\": [0.2, 0.2, 0.2]}";

        private static string ToyT70(string turret = ", \"turret\": {\"size_m\": [1.6, 1.3, 0.6], \"offset_m\": [0, 0]}", int components = 6, string first = Box) =>
            "{\"entries\": [{\"id\": \"geometry.test.t_70\", \"vehicle\": \"vehicle.sov.t_70\", \"hull\": {\"size_m\": [4, 2, 1.4]}" + turret
            + ", \"components\": [" + string.Join(", ", Enumerable.Repeat(Box, components - 1).Prepend(first)) + "]"
            + ", \"crew\": [" + Box + ", " + Box + "], \"certainty\": \"incertain\", \"sources\": []}]}";

        private static void Refused(string text, string what) =>
            Assert.Throws<JsonDataException>(() => VehicleGeometry.Load(new StrictJsonReader(), text, "toy.json", Vehicles()), what);

        [Test]
        public void Load_DocumentJouetValide_Accepte()
        {
            VehicleGeometry g = VehicleGeometry.Load(new StrictJsonReader(), ToyT70(), "toy.json", Vehicles())[0];
            Assert.That(g.HullSize, Is.EqualTo(new FVec3(F(4), F(2), R(14, 10))));
            Assert.That(g.Components[4].Part, Is.EqualTo(VehiclePart.Turret), "le canon du T-70 est en tourelle (T-S5-01)");
        }

        [Test]
        public void Load_Incoherences_Refusees()
        {
            Refused(ToyT70(components: 5), "nombre de boîtes de composants différent de la définition");
            Refused(ToyT70(turret: ""), "tourelle obligatoire pour un véhicule à tourelle");
            Refused(ToyT70(first: "{\"at_m\": [1.95, 0, 0], \"size_m\": [0.2, 0.2, 0.2]}"), "boîte interne qui dépasse de sa partie");
            Refused(ToyT70(first: "{\"at_m\": [0, 0], \"size_m\": [0.2, 0.2, 0.2]}"), "vecteur à deux composantes");
            Refused(ToyT70().Replace("vehicle.sov.t_70", "vehicle.sov.inconnu"), "véhicule inconnu");
            Refused(ToyT70().Replace("\"hull\": {\"size_m\": [4, 2, 1.4]}", "\"hull\": {\"size_m\": [4, 0, 1.4]}"), "dimension nulle");
        }

        // ---- Lancer de rayon contre un véhicule ----

        [Test]
        public void Raycast_FacesDeCoque_SelonLaDirectionDuTir()
        {
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.ger.panzer_iv_f2");
            VehiclePose pose = At(100, 100, Fix.Zero, Fix.Zero);
            Fix z = g.HullSize.Z / F(3);
            (FVec3 from, ArmorSide side)[] shots =
            {
                (new FVec3(F(600), F(100), z), ArmorSide.Front),
                (new FVec3(F(-400), F(100), z), ArmorSide.Rear),
                (new FVec3(F(100), F(600), z), ArmorSide.Side),
                (new FVec3(F(100), F(-400), z), ArmorSide.Side),
            };
            foreach ((FVec3 from, ArmorSide side) in shots)
            {
                Assert.That(VehicleHitTest.Raycast(v, g, pose, from, new FVec3(F(100), F(100), z), out ArmorHit hit), Is.True, side.ToString());
                Assert.That(hit.Part, Is.EqualTo(VehiclePart.Hull));
                Assert.That(hit.Side, Is.EqualTo(side));
                Assert.That(hit.Face.ThicknessMm, Is.EqualTo(v.Armor(VehiclePart.Hull, side).ThicknessMm));
            }
            Assert.That(VehicleHitTest.Raycast(v, g, pose, new FVec3(F(103) + g.HullSize.X / F(4), F(100), F(50)),
                new FVec3(F(100) + g.HullSize.X / F(4), F(100), Fix.Zero), out ArmorHit top), Is.True);
            Assert.That((top.Part, top.Side), Is.EqualTo((VehiclePart.Hull, ArmorSide.Top)), "tir plongeant sur la plage arrière");
        }

        [Test]
        public void Raycast_TourelleAuDessusDeLaCoque_EtTourneeIndependamment()
        {
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.ger.panzer_iv_f2");
            Fix z = g.HullSize.Z + (g.TurretSize.Z / F(2));
            FVec3 from = new FVec3(F(600), F(100) + g.TurretOffset.Y, z), to = new FVec3(F(100) + g.TurretOffset.X, F(100) + g.TurretOffset.Y, z);
            Assert.That(VehicleHitTest.Raycast(v, g, At(100, 100, Fix.Zero, Fix.Zero), from, to, out ArmorHit hit), Is.True);
            Assert.That((hit.Part, hit.Side), Is.EqualTo((VehiclePart.Turret, ArmorSide.Front)));
            Assert.That(VehicleHitTest.Raycast(v, g, At(100, 100, Fix.Zero, Fix.Pi), from, to, out hit), Is.True);
            Assert.That((hit.Part, hit.Side), Is.EqualTo((VehiclePart.Turret, ArmorSide.Rear)), "tourelle tournée vers l'arrière");
            Assert.That(VehicleHitTest.Raycast(v, g, At(100, 100, Fix.Zero, Fix.Zero), new FVec3(F(600), F(100), F(10)), new FVec3(F(100), F(100), F(10)), out _),
                Is.False, "au-dessus du véhicule");
        }

        [Test]
        public void Raycast_CoqueTournee_FaceAvantVersLeTireur()
        {
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.sov.t_70");
            Fix z = g.HullSize.Z / F(3);
            // Cap π/2 : l'avant regarde +Y ; un tireur au nord (+Y) voit l'avant, un tireur à l'est (+X) voit le flanc.
            Assert.That(VehicleHitTest.Raycast(v, g, At(50, 50, Fix.HalfPi, Fix.Zero), new FVec3(F(50), F(550), z), new FVec3(F(50), F(50), z), out ArmorHit hit), Is.True);
            Assert.That(hit.Side, Is.EqualTo(ArmorSide.Front));
            Assert.That(VehicleHitTest.Raycast(v, g, At(50, 50, Fix.HalfPi, Fix.Zero), new FVec3(F(550), F(50), z), new FVec3(F(50), F(50), z), out hit), Is.True);
            Assert.That(hit.Side, Is.EqualTo(ArmorSide.Side));
        }

        [Test]
        public void Raycast_NormaleAvecPente_CosinusEgalAuCosinusDeLaPente()
        {
            // Tir horizontal de face : cos θ = -d·n = cos(pente) ; T-70 : avant de coque incliné (T-S5-01).
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.sov.t_70");
            foreach (Fix yaw in new[] { Fix.Zero, R(7, 10), Fix.Pi + R(1, 3) })
            {
                Fix c = FixMath.Cos(yaw), s = FixMath.Sin(yaw);
                Fix z = g.HullSize.Z / F(3);
                var target = new FVec3(F(200), F(200), z);
                var from = new FVec3(F(200) + (c * F(400)), F(200) + (s * F(400)), z);
                Assert.That(VehicleHitTest.Raycast(v, g, new VehiclePose(new FVec3(F(200), F(200), Fix.Zero), yaw, Fix.Zero), from, target, out ArmorHit hit), Is.True);
                Assert.That(hit.Side, Is.EqualTo(ArmorSide.Front));
                FVec3 d = (target - from).Normalized();
                double cosTheta = -D(FVec3.Dot(d, hit.Normal));
                double slope = D(v.Armor(VehiclePart.Hull, ArmorSide.Front).SlopeDeg) * System.Math.PI / 180;
                Assert.That(cosTheta, Is.EqualTo(System.Math.Cos(slope)).Within(1e-3), "cap " + D(yaw));
                Assert.That(D(hit.Normal.Length), Is.EqualTo(1).Within(1e-3), "normale unitaire");
                Assert.That(D((hit.Point - (from + ((target - from) * hit.T))).Length), Is.LessThan(1e-3), "point = from + t (to - from)");
            }
        }

        [Test]
        public void InternalHits_TirParLArriere_MoteurDAbord_TriesLeLongDeLaTrajectoire()
        {
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.ger.panzer_iv_f2");
            int engine = Enumerable.Range(0, v.Components.Count).Single(i => v.Components[i].Kind == ComponentKind.Engine);
            FVec3 center = g.Components[engine].Center;
            var pose = At(300, 300, Fix.Zero, Fix.Zero);
            Fix z = (g.HullSize.Z / F(2)) + center.Z;
            var from = new FVec3(F(-200), F(300) + center.Y, z);
            var to = new FVec3(F(800), F(300) + center.Y, z);
            Span<InternalHit> hits = stackalloc InternalHit[g.Components.Count + g.Crew.Count];
            int n = VehicleHitTest.InternalHits(g, pose, from, to, hits);
            Assert.That(n, Is.GreaterThan(0));
            Assert.That((hits[0].Kind, hits[0].Index), Is.EqualTo((InternalKind.Component, engine)));
            for (int i = 1; i < n; i++)
            {
                Assert.That(hits[i].Enter, Is.GreaterThanOrEqualTo(hits[i - 1].Enter));
                Assert.That(hits[i].Exit, Is.GreaterThanOrEqualTo(hits[i].Enter));
            }
            Assert.That(VehicleHitTest.InternalHits(g, pose, new FVec3(F(-200), F(320), z), new FVec3(F(800), F(320), z), hits), Is.Zero, "tir qui passe à côté");
        }

        // ---- Présélection par grille ----

        private const int Count = 40;

        private static VehiclePose[] Scene(Pcg32 rng, int side)
        {
            var poses = new VehiclePose[Count];
            for (int i = 0; i < Count; i++)
            {
                poses[i] = new VehiclePose(new FVec3(F(rng.NextInt(0, side)), F(rng.NextInt(0, side)), Fix.Zero),
                    rng.NextFix() * Fix.TwoPi, rng.NextFix() * Fix.TwoPi);
            }
            return poses;
        }

        [Test]
        public void Grille_MemeResultatQueLaForceBrute_QuelleQueSoitLaTailleDeCellule()
        {
            DataRegistry<VehicleDefinition> vehicles = Vehicles();
            DataRegistry<VehicleGeometry> geometries = Geometries(vehicles);
            var defs = new VehicleDefinition[Count];
            var geoms = new VehicleGeometry[Count];
            for (int i = 0; i < Count; i++)
            {
                geoms[i] = geometries[i % geometries.Count];
                defs[i] = vehicles[vehicles.IndexOf(geoms[i].VehicleId)];
            }
            const int side = 160;
            var rng = Pcg32.ForStream(52, "test");
            foreach (int cell in new[] { 2, 8, 33 })
            {
                var grid = new VehicleGrid(Count, (side / cell) + 1, (side / cell) + 1, F(cell), F(6));
                for (int round = 0; round < 25; round++)
                {
                    VehiclePose[] poses = Scene(rng, side);
                    grid.Clear();
                    for (int i = 0; i < Count; i++)
                    {
                        grid.Add(i, new FVec2(poses[i].Position.X, poses[i].Position.Y), geoms[i].BoundingRadius);
                    }
                    grid.Build();
                    for (int shot = 0; shot < 40; shot++)
                    {
                        int shooter = rng.NextInt(0, Count);
                        var from = new FVec3(F(rng.NextInt(-20, side + 20)), F(rng.NextInt(-20, side + 20)), rng.NextFix() * F(3));
                        var to = new FVec3(F(rng.NextInt(-20, side + 20)), F(rng.NextInt(-20, side + 20)), rng.NextFix() * F(3));
                        bool found = grid.Raycast(from, to, shooter, defs, geoms, poses, out int vehicle, out ArmorHit hit);
                        int bestVehicle = -1;
                        ArmorHit best = default;
                        for (int i = 0; i < Count; i++)
                        {
                            if (i != shooter && VehicleHitTest.Raycast(defs[i], geoms[i], poses[i], from, to, out ArmorHit h) && (bestVehicle < 0 || h.T < best.T))
                            {
                                bestVehicle = i;
                                best = h;
                            }
                        }
                        Assert.That(found, Is.EqualTo(bestVehicle >= 0), $"cellule {cell}, tour {round}, tir {shot}");
                        if (found)
                        {
                            Assert.That((vehicle, hit.T, hit.Part, hit.Side), Is.EqualTo((bestVehicle, best.T, best.Part, best.Side)), $"cellule {cell}, tour {round}, tir {shot}");
                        }
                    }
                }
            }
        }

        [Test]
        public void Grille_PreselectionneSeulementLesVehiculesProchesDuTrajet()
        {
            var grid = new VehicleGrid(Count, 64, 64, F(8), F(6));
            for (int i = 0; i < Count; i++)
            {
                grid.Add(i, new FVec2(F(20 + (12 * i)), F(20 + (12 * (i % 4)))), F(4));
            }
            grid.Build();
            var candidates = new int[Count];
            int n = grid.Candidates(new FVec2(F(10), F(20)), new FVec2(F(500), F(20)), candidates);
            Assert.That(n, Is.EqualTo(10), "seuls les véhicules de la rangée y = 20 sont candidats");
            Assert.That(candidates.Take(n).Distinct().Count(), Is.EqualTo(n), "candidats uniques");
            Assert.That(candidates.Take(n).All(c => c % 4 == 0), Is.True);
            Assert.That(grid.Candidates(new FVec2(F(10), F(500)), new FVec2(F(500), F(500)), candidates), Is.Zero);
        }

        [Test]
        public void Grille_LancerDeRayon_SansAllocation()
        {
            DataRegistry<VehicleDefinition> vehicles = Vehicles();
            (VehicleDefinition v, VehicleGeometry g) = Shipped("vehicle.ger.panzer_iv_f2");
            var defs = Enumerable.Repeat(v, Count).ToArray();
            var geoms = Enumerable.Repeat(g, Count).ToArray();
            VehiclePose[] poses = Scene(Pcg32.ForStream(7, "test"), 200);
            var grid = new VehicleGrid(Count, 32, 32, F(8), F(6));
            Span<InternalHit> hits = stackalloc InternalHit[16];
            var from = new FVec3(F(-10), F(-10), F(1));
            var to = new FVec3(F(210), F(210), F(1));
            grid.Build();
            grid.Raycast(from, to, -1, defs, geoms, poses, out _, out _);
            VehicleHitTest.InternalHits(g, poses[0], from, to, hits);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 100; k++)
            {
                grid.Clear();
                for (int i = 0; i < Count; i++)
                {
                    grid.Add(i, new FVec2(poses[i].Position.X, poses[i].Position.Y), g.BoundingRadius);
                }
                grid.Build();
                grid.Raycast(from, to, -1, defs, geoms, poses, out _, out _);
                VehicleHitTest.InternalHits(g, poses[0], from, to, hits);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
