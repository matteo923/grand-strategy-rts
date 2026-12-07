// T-S3-02 : tests d'acceptation du mouvement, écrits depuis la spécification du ticket : vitesses de départ (marche
// 1,4 m/s, course 3,0, accroupi 0,9, rampant 0,5), multiplicateurs de terrain (route 1,0, herbe 0,95, bois dense 0,7,
// neige 0,7, boue 0,6, pente au-delà de 30 % 0,6), rôle lourd (mitrailleur) × 0,9, séparation entre soldats par un pas
// d'évitement en point fixe. Critères du sprint repris ici : aucun chevauchement durable supérieur à 0,3 m, hash
// identique sur deux exécutions, 300 soldats en mouvement sous 1,5 ms par tick. Simulation à 20 ticks par seconde.
using System;
using System.Diagnostics;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class MovementTests
    {
        private const double Tolerance = 1e-6;

        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return File.ReadAllText(Path.Combine(dir!.FullName, Path.Combine(parts)));
        }

        private static string MovementText => RepoFile("data", "base", "units", "movement.json");

        private static string RolesText => RepoFile("data", "base", "units", "roles.json");

        private static MovementRules Rules(string? movement = null) =>
            MovementRules.Load(new StrictJsonReader(), movement ?? MovementText, "movement.json", RolesText, "roles.json");

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static FVec2 At(double x, double y) =>
            new FVec2(Fix.FromRaw((long)Math.Round(x * 4294967296.0)), Fix.FromRaw((long)Math.Round(y * 4294967296.0)));

        private static TacticalMap Map(GroundType ground)
        {
            var map = new TacticalMap(512, 512);
            map.Grounds.Fill(ground);
            return map;
        }

        private sealed class World
        {
            public World(TacticalMap map, int capacity, byte[]? woods = null, MovementRules? rules = null)
            {
                Map = map;
                Rules = rules ?? MovementTests.Rules();
                Soldiers = new Soldiers(capacity);
                Layers = new DerivedLayers(map, null, null);
                Movement = new SoldierMovement(Soldiers, map, Layers, woods ?? Array.Empty<byte>(), Rules);
            }

            public TacticalMap Map { get; }

            public MovementRules Rules { get; }

            public Soldiers Soldiers { get; }

            public DerivedLayers Layers { get; }

            public SoldierMovement Movement { get; }

            public int Add(double x, double y, string role = "role.rifleman") =>
                Soldiers.Add(1, 0, Rules.RoleIndexOf(role), At(x, y), Fix.Zero, 100);

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Movement.Step();
                }
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Soldiers.WriteHash(h);
                Movement.WriteHash(h);
                return h.Digest();
            }
        }

        /// <summary>Distance parcourue vers l'est en une seconde (20 ticks), départ au centre de la cellule (100, 100).</summary>
        private static double MetresInOneSecond(World w, Posture posture, Gait gait, string role = "role.rifleman")
        {
            int s = w.Add(100.5, 100.5, role);
            w.Soldiers.SetPosture(s, posture);
            w.Movement.SetDestination(s, At(150.5, 100.5), gait);
            w.Run(SoldierMovement.TicksPerSecond);
            Assert.That(D(w.Soldiers.PositionOf(s).Y), Is.EqualTo(100.5).Within(Tolerance));
            return D(w.Soldiers.PositionOf(s).X) - 100.5;
        }

        [Test]
        public void Donnees_ValeursDeDepartDuTicket()
        {
            MovementRules r = Rules();
            Assert.That(D(r.BaseSpeed(Posture.Standing, Gait.Walk)), Is.EqualTo(1.4).Within(Tolerance));
            Assert.That(D(r.BaseSpeed(Posture.Standing, Gait.Run)), Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(D(r.BaseSpeed(Posture.Crouched, Gait.Walk)), Is.EqualTo(0.9).Within(Tolerance));
            Assert.That(D(r.BaseSpeed(Posture.Prone, Gait.Walk)), Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(D(r.GroundMultiplier(GroundType.Road)), Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(D(r.GroundMultiplier(GroundType.Grass)), Is.EqualTo(0.95).Within(Tolerance));
            Assert.That(D(r.GroundMultiplier(GroundType.Snow)), Is.EqualTo(0.7).Within(Tolerance));
            Assert.That(D(r.GroundMultiplier(GroundType.Mud)), Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(D(r.DenseWoodMultiplier), Is.EqualTo(0.7).Within(Tolerance));
            Assert.That(r.SteepSlopeAbovePercent, Is.EqualTo(30));
            Assert.That(D(r.SteepSlopeMultiplier), Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(D(r.HeavyRoleMultiplier), Is.EqualTo(0.9).Within(Tolerance));
            Assert.That(r.IsHeavy(r.RoleIndexOf("role.machine_gunner")), Is.True);
            Assert.That(r.IsHeavy(r.RoleIndexOf("role.rifleman")), Is.False);
        }

        [Test]
        public void Donnees_SolAbsent_ErreurLocalisee()
        {
            string text = MovementText.Replace("    {\"ground\": \"mud\", \"multiplier\": 0.6},\n", "");
            Assert.That(text, Is.Not.EqualTo(MovementText));
            Assert.Throws<JsonDataException>(() => Rules(text));
        }

        [TestCase(Posture.Standing, Gait.Walk, 1.4)]
        [TestCase(Posture.Standing, Gait.Run, 3.0)]
        [TestCase(Posture.Crouched, Gait.Walk, 0.9)]
        [TestCase(Posture.Crouched, Gait.Run, 0.9)]
        [TestCase(Posture.Prone, Gait.Walk, 0.5)]
        [TestCase(Posture.Prone, Gait.Run, 0.5)]
        public void Step_RouteHorizontale_VitesseDeLAllure(Posture posture, Gait gait, double metresPerSecond)
        {
            var w = new World(Map(GroundType.Road), 1);
            Assert.That(MetresInOneSecond(w, posture, gait), Is.EqualTo(metresPerSecond).Within(Tolerance));
        }

        [TestCase(GroundType.Road, 1.4)]
        [TestCase(GroundType.Grass, 1.4 * 0.95)]
        [TestCase(GroundType.Snow, 1.4 * 0.7)]
        [TestCase(GroundType.Mud, 1.4 * 0.6)]
        public void Step_Sol_MultiplicateurDeTerrain(GroundType ground, double metresPerSecond)
        {
            var w = new World(Map(ground), 1);
            Assert.That(MetresInOneSecond(w, Posture.Standing, Gait.Walk), Is.EqualTo(metresPerSecond).Within(Tolerance));
        }

        [Test]
        public void Step_BoisDense_MultiplicateurSurLeSol()
        {
            TacticalMap map = Map(GroundType.Grass);
            var woods = new byte[map.CellCount];
            woods.AsSpan().Fill(1);
            var w = new World(map, 1, woods);
            Assert.That(MetresInOneSecond(w, Posture.Standing, Gait.Walk), Is.EqualTo(1.4 * 0.95 * 0.7).Within(Tolerance));
        }

        [TestCase(30, 1.4)]
        [TestCase(31, 1.4 * 0.6)]
        public void Step_Pente_SeuilFrancAuDelaDe30Pourcent(int slopePercent, double metresPerSecond)
        {
            TacticalMap map = Map(GroundType.Road);
            for (int i = 0; i < map.CellCount; i++)
            {
                map.Heights[i] = slopePercent * (i / map.Width); // pente vers le nord, déplacement vers l'est
            }
            var w = new World(map, 1);
            Assert.That(w.Layers.SlopeAt(120, 100), Is.EqualTo(slopePercent));
            Assert.That(MetresInOneSecond(w, Posture.Standing, Gait.Walk), Is.EqualTo(metresPerSecond).Within(Tolerance));
        }

        [Test]
        public void Step_Mitrailleur_RoleLourd()
        {
            var w = new World(Map(GroundType.Road), 1);
            Assert.That(MetresInOneSecond(w, Posture.Standing, Gait.Run, "role.machine_gunner"), Is.EqualTo(3.0 * 0.9).Within(Tolerance));
        }

        [Test]
        public void Step_EnRoute_EtatOrientationVitesse_PuisArriveeExacte()
        {
            var w = new World(Map(GroundType.Road), 1);
            int s = w.Add(100.5, 100.5);
            w.Movement.SetDestination(s, At(100.5, 103.5), Gait.Run); // vers le nord : π/2
            Assert.That(w.Movement.HasDestination(s), Is.True);
            w.Movement.Step();
            Assert.That(w.Soldiers.StateOf(s), Is.EqualTo(SoldierState.Moving));
            Assert.That(D(w.Soldiers.FacingOf(s)), Is.EqualTo(Math.PI / 2).Within(1e-3));
            Assert.That(D(w.Soldiers.VelocityOf(s).Y), Is.EqualTo(3.0 / 20).Within(Tolerance));
            w.Run(40);
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(At(100.5, 103.5)));
            Assert.That(w.Soldiers.StateOf(s), Is.EqualTo(SoldierState.Idle));
            Assert.That(w.Soldiers.VelocityOf(s), Is.EqualTo(FVec2.Zero));
            Assert.That(w.Movement.HasDestination(s), Is.False);
        }

        [Test]
        public void Step_CelluleInfranchissable_SArreteDevant()
        {
            TacticalMap map = Map(GroundType.Road);
            map.SetGround(103, 100, GroundType.DeepWater);
            map.SetBlockers(100, 103, BlockerFlags.Movement);
            var w = new World(map, 2);
            int east = w.Add(100.5, 100.5);
            int north = w.Add(100.5, 100.5 - 50);
            w.Soldiers.SetPosition(north, At(100.5, 100.5));
            w.Movement.SetDestination(east, At(110.5, 100.5), Gait.Run);
            w.Movement.SetDestination(north, At(100.5, 110.5), Gait.Run);
            w.Run(100);
            Assert.That(D(w.Soldiers.PositionOf(east).X), Is.LessThan(103.0));
            Assert.That(D(w.Soldiers.PositionOf(north).Y), Is.LessThan(103.0));
        }

        [Test]
        public void Step_SoldatMort_NeBougePas()
        {
            var w = new World(Map(GroundType.Road), 1);
            int s = w.Add(100.5, 100.5);
            w.Movement.SetDestination(s, At(110.5, 100.5), Gait.Walk);
            w.Soldiers.ApplyDamage(s, 1000);
            w.Run(20);
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(At(100.5, 100.5)));
            Assert.That(w.Soldiers.StateOf(s), Is.EqualTo(SoldierState.Dead));
        }

        [Test]
        public void Separation_DeuxSoldatsSuperposes_SEcartentJusquADeuxRayons()
        {
            var w = new World(Map(GroundType.Grass), 2);
            int a = w.Add(200.5, 200.5);
            int b = w.Add(200.5, 200.5);
            w.Run(1);
            Assert.That(w.Soldiers.PositionOf(a), Is.Not.EqualTo(w.Soldiers.PositionOf(b)));
            w.Run(60);
            double gap = D(FVec2.DistanceSquared(w.Soldiers.PositionOf(a), w.Soldiers.PositionOf(b)));
            double diameter = 2 * D(w.Rules.SeparationRadius);
            Assert.That(Math.Sqrt(gap), Is.GreaterThan(diameter - 0.01).And.LessThan(diameter + 0.01));
        }

        [Test]
        public void Separation_DeuxSoldatsFaceAFace_SeContournentEtArrivent()
        {
            var w = new World(Map(GroundType.Grass), 2);
            int a = w.Add(200.5, 200.5);
            int b = w.Add(210.5, 200.5);
            w.Movement.SetDestination(a, At(210.5, 200.5), Gait.Walk);
            w.Movement.SetDestination(b, At(200.5, 200.5), Gait.Walk);
            w.Run(20 * SoldierMovement.TicksPerSecond);
            Assert.That(w.Movement.HasDestination(a) || w.Movement.HasDestination(b), Is.False, "bloqués face à face");
            Assert.That(w.Soldiers.PositionOf(a), Is.EqualTo(At(210.5, 200.5)));
            Assert.That(w.Soldiers.PositionOf(b), Is.EqualTo(At(200.5, 200.5)));
        }

        /// <summary>
        /// 300 soldats : deux groupes de 150 tassés dans 5 m × 5 m se croisent vers des emplacements à 1 m d'écart.
        /// Rend le plus long chevauchement de plus de 0,3 m (en ticks consécutifs) et le chevauchement maximal final.
        /// </summary>
        private static (int longestTicks, double finalOverlap, ulong hash) Crossing(int ticks, int saveAt = -1)
        {
            var w = new World(Map(GroundType.Grass), 300);
            var rng = new Random(1933);
            for (int i = 0; i < 300; i++)
            {
                bool west = i < 150;
                int s = w.Add((west ? 100 : 130) + rng.NextDouble() * 5, 100 + rng.NextDouble() * 5);
                int k = i % 150;
                w.Movement.SetDestination(s, At((west ? 130 : 100) + k % 10, 95 + k / 10), i % 3 == 0 ? Gait.Run : Gait.Walk);
            }
            double diameter = 2 * D(w.Rules.SeparationRadius);
            var run = new int[300 * 300];
            int longest = 0;
            for (int t = 0; t < ticks; t++)
            {
                if (t == saveAt)
                {
                    var ms = new MemoryStream();
                    var writer = new SnapshotWriter(ms, 1);
                    w.Movement.Save(writer);
                    writer.Complete();
                    ms.Position = 0;
                    w.Movement.SetDestination(0, At(300, 300), Gait.Run); // écrasé par le chargement
                    var reader = new SnapshotReader(ms);
                    w.Movement.Load(reader);
                    reader.ReadEnd();
                }
                w.Movement.Step();
                for (int i = 0; i < 300; i++)
                {
                    for (int j = i + 1; j < 300; j++)
                    {
                        double overlap = diameter - Math.Sqrt(D(FVec2.DistanceSquared(w.Soldiers.PositionOf(i), w.Soldiers.PositionOf(j))));
                        int p = i * 300 + j;
                        run[p] = overlap > 0.3 ? run[p] + 1 : 0;
                        longest = Math.Max(longest, run[p]);
                    }
                }
            }
            double final = 0;
            for (int i = 0; i < 300; i++)
            {
                for (int j = i + 1; j < 300; j++)
                {
                    final = Math.Max(final, diameter - Math.Sqrt(D(FVec2.DistanceSquared(w.Soldiers.PositionOf(i), w.Soldiers.PositionOf(j)))));
                }
            }
            return (longest, final, w.Hash());
        }

        [Test]
        public void Separation_300SoldatsQuiSeCroisent_AucunChevauchementDurableDePlusDe03m()
        {
            (int longest, double final, _) = Crossing(600);
            TestContext.WriteLine($"plus long chevauchement > 0,3 m : {longest} ticks ; chevauchement final : {final:F3} m");
            Assert.That(longest, Is.LessThanOrEqualTo(SoldierMovement.TicksPerSecond), "chevauchement > 0,3 m pendant plus d'une seconde");
            Assert.That(final, Is.LessThanOrEqualTo(0.3));
        }

        [Test]
        public void Determinisme_DeuxExecutions_EtSnapshotEnCours_MemeHash()
        {
            ulong a = Crossing(200).hash;
            Assert.That(Crossing(200).hash, Is.EqualTo(a));
            Assert.That(Crossing(200, saveAt: 90).hash, Is.EqualTo(a));
        }

        [Test]
        public void Hash_DestinationOuAllureDifferente_HashDifferent()
        {
            var a = new World(Map(GroundType.Road), 1);
            var b = new World(Map(GroundType.Road), 1);
            a.Add(10.5, 10.5);
            b.Add(10.5, 10.5);
            a.Movement.SetDestination(0, At(20.5, 10.5), Gait.Walk);
            b.Movement.SetDestination(0, At(20.5, 10.5), Gait.Run);
            Assert.That(a.Hash(), Is.Not.EqualTo(b.Hash()));
        }

        private static World Moving300()
        {
            var w = new World(Map(GroundType.Grass), 300);
            for (int i = 0; i < 300; i++)
            {
                int s = w.Add(50 + (i % 20) * 0.7, 50 + (i / 20) * 0.7);
                w.Movement.SetDestination(s, At(400 + (i % 20), 400 + (i / 20)), i % 2 == 0 ? Gait.Walk : Gait.Run);
            }
            return w;
        }

        [Test]
        public void Step_ApresChauffe_AucuneAllocation()
        {
            World w = Moving300();
            w.Run(5);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(50);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Step_300SoldatsEnMouvement_SousUneMillisecondeEtDemieParTick()
        {
            World w = Moving300();
            w.Run(20);
            var watch = Stopwatch.StartNew();
            w.Run(200);
            watch.Stop();
            double msPerTick = watch.Elapsed.TotalMilliseconds / 200;
            TestContext.WriteLine($"300 soldats : {msPerTick:F3} ms par tick");
            Assert.That(msPerTick, Is.LessThan(1.5));
        }

        [Test]
        public void SetDestination_SoldatInconnu_Refuse()
        {
            var w = new World(Map(GroundType.Road), 2);
            w.Add(10, 10);
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Movement.SetDestination(1, At(1, 1), Gait.Walk));
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Movement.SetDestination(0, At(1, 1), (Gait)7));
        }
    }
}
