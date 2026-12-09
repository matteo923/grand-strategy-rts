// T-S4-03 : tests d'acceptation du ciblage et du tir, écrits depuis la roadmap (S4) avant le code : « Score de menace
// (puissance de feu divisée par la distance, prime aux cibles qui nous tirent dessus), temps de visée de 0,5 à 1,5 s selon
// l'entraînement, modes tir à volonté, riposte seulement, ne pas tirer, couvrir un secteur. » Formule du sprint :
// P_touche = clamp(P_base(d) × M_posture × M_mvt × …, 0,02, 0,95) ; couché × 1,15, accroupi × 1,05, debout × 1,0 ; en
// mouvement × 0,6 (course) ou × 0,8 (marche). Une balle qui touche tue, blesse gravement ou légèrement (létalité de l'arme).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class FireControlTests
    {
        private static string Text => NavigationTests.RepoFile("data", "base", "units", "combat.json");

        internal static CombatRules Rules(string? text = null) => CombatRules.Load(new StrictJsonReader(), text ?? Text, "combat.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static Fix M(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        /// <summary>Arme d'essai : 600 coups/min (2 ticks), chargeur de 10, rechargement 3 s, précision plate.</summary>
        private static string Toy(string id, string pHit, string lethality) =>
            "{\"entries\": [{\"id\": \"" + id + "\", \"name\": \"" + id + ".name\", \"type\": \"light_machine_gun\","
            + " \"caliber\": \"essai\", \"rate_rpm\": 600, \"magazine\": 10, \"reload_s\": 3,"
            + " \"accuracy\": [{\"range_m\": 0, \"p_hit\": " + pHit + "}, {\"range_m\": 400, \"p_hit\": " + pHit + "}],"
            + " \"dispersion_mrad\": 5, \"suppression\": 1, \"lethality\": " + lethality + ", \"certainty\": \"incertain\", \"sources\": []}]}";

        internal static DataRegistry<WeaponDefinition> Weapons()
        {
            var reader = new StrictJsonReader();
            JsonValue[] docs =
            {
                reader.Parse(NavigationTests.RepoFile("data", "base", "weapons", "weapons.json"), "weapons.json"),
                reader.Parse(Toy("weapon.test.graze", "0.3", "{\"kill\": 0, \"severe\": 0, \"light\": 1}"), "graze.json"),
                reader.Parse(Toy("weapon.test.lethal", "0.95", "{\"kill\": 1, \"severe\": 0, \"light\": 0}"), "lethal.json"),
                reader.Parse(Toy("weapon.test.maim", "0.95", "{\"kill\": 0, \"severe\": 1, \"light\": 0}"), "maim.json"),
            };
            return DataRegistry<WeaponDefinition>.FromDocuments(docs, WeaponDefinition.Parse);
        }

        private sealed class World
        {
            private long _tick;

            public World(TacticalMap? map = null, int capacity = 16, ulong seed = 7)
            {
                Map = map ?? NavigationTests.Grass();
                var layers = new DerivedLayers(Map, null, null);
                Soldiers = new Soldiers(capacity);
                Movement = new SoldierMovement(Soldiers, Map, layers, Array.Empty<byte>(), NavigationTests.Movement());
                Vision = new Visibility(Soldiers, Map, layers, VisibilityTests.Rules(), 2);
                Registry = Weapons();
                Fire = new FireControl(Soldiers, Movement, Vision, Rules(), Registry, seed);
            }

            public TacticalMap Map { get; }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Visibility Vision { get; }

            public DataRegistry<WeaponDefinition> Registry { get; }

            public FireControl Fire { get; }

            public long Tick => _tick;

            public int Add(FVec2 at, int side, string weapon, FireMode mode = FireMode.FireAtWill, int squad = -1)
            {
                int i = Soldiers.Add(1, squad < 0 ? side : squad, 0, at, Fix.Zero, 100);
                Vision.SetSide(i, side);
                Fire.SetWeapon(i, Registry.IndexOf(weapon));
                Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Movement.Step();
                    Vision.Step(_tick);
                    Fire.Step(_tick);
                    _tick++;
                }
            }

            /// <summary>Ticks jusqu'à ce que <paramref name="soldier"/> vise <paramref name="target"/> (ou −1).</summary>
            public int TicksUntilTarget(int soldier, int target, int max = 800)
            {
                for (int t = 0; t < max; t++)
                {
                    if (Fire.TargetOf(soldier) == target)
                    {
                        return t;
                    }
                    Run(1);
                }
                return -1;
            }
        }

        private const string Kar = "weapon.ger.kar98k";
        private const string Bren = "weapon.gbr.bren";
        private const string Graze = "weapon.test.graze";

        [Test]
        public void Rules_FromData_MatchRoadmap()
        {
            CombatRules r = Rules();
            Assert.That(r.AimTicks(0), Is.EqualTo(30), "1,5 s sans entraînement");
            Assert.That(r.AimTicks(100), Is.EqualTo(10), "0,5 s à l'entraînement maximal");
            Assert.That(r.AimTicks(50), Is.EqualTo(20));
            Assert.That(r.PostureFactor(Posture.Standing), Is.EqualTo(Fix.One));
            Assert.That(r.PostureFactor(Posture.Crouched), Is.EqualTo(M(1.05)));
            Assert.That(r.PostureFactor(Posture.Prone), Is.EqualTo(M(1.15)));
            Assert.That(r.MovingFactor(Gait.Walk), Is.EqualTo(M(0.8)));
            Assert.That(r.MovingFactor(Gait.Run), Is.EqualTo(M(0.6)));
            Assert.That(r.MinHit, Is.EqualTo(M(0.02)));
            Assert.That(r.MaxHit, Is.EqualTo(M(0.95)));
            Assert.That(r.DefaultMode, Is.EqualTo(FireMode.FireAtWill));
        }

        [TestCase("\"certainty\"", "\"inconnue\": 1, \"certainty\"")]
        [TestCase("\"training_100\": 0.5", "\"training_100\": 2")]
        [TestCase("\"min\": 0.02", "\"min\": 0.99")]
        [TestCase("\"default_mode\": \"fire_at_will\"", "\"default_mode\": \"cover_sector\"")]
        public void Rules_InvalidData_Rejected(string from, string to) =>
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace(from, to)));

        [Test]
        public void HitChance_RoadmapFormula_Clamped()
        {
            CombatRules r = Rules();
            WeaponDefinition kar = Weapons()[Weapons().IndexOf(Kar)];
            Assert.That(r.HitChance(kar, (Fix)100, Posture.Standing, false, Gait.Walk), Is.EqualTo(kar.BaseHitChance((Fix)100)));
            Assert.That(r.HitChance(kar, Fix.Zero, Posture.Prone, false, Gait.Walk),
                Is.EqualTo(kar.BaseHitChance(Fix.Zero) * r.PostureFactor(Posture.Prone)));
            Assert.That(r.HitChance(kar, (Fix)50, Posture.Standing, true, Gait.Walk),
                Is.EqualTo(kar.BaseHitChance((Fix)50) * r.MovingFactor(Gait.Walk)));
            Assert.That(r.HitChance(kar, (Fix)400, Posture.Standing, true, Gait.Run), Is.EqualTo(r.MinHit), "plancher de 0,02");
            CombatRules steady = Rules(Text.Replace("\"prone\": 1.15", "\"prone\": 2"));
            Assert.That(steady.HitChance(kar, Fix.Zero, Posture.Prone, false, Gait.Walk), Is.EqualTo(steady.MaxHit), "plafond de 0,95");
        }

        [Test]
        public void Threat_FirepowerOverDistance_BonusWhenFiringAtUs()
        {
            CombatRules r = Rules();
            Fix rifle = (Fix)15, mg = (Fix)500;
            Assert.That(r.Threat(rifle, (Fix)25, false), Is.EqualTo(r.Threat(rifle, (Fix)50, false) * (Fix)2));
            Assert.That(r.Threat(mg, (Fix)50, false), Is.GreaterThan(r.Threat(rifle, (Fix)50, false)));
            Assert.That(r.Threat(rifle, (Fix)50, true), Is.GreaterThan(r.Threat(rifle, (Fix)50, false)));
            Assert.That(r.Threat(rifle, Fix.Zero, false), Is.EqualTo(r.Threat(rifle, r.MinDistance, false)), "distance plancher");
        }

        [Test]
        public void Target_HighestThreatAmongSpottedEnemies()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, Kar);
            w.Add(Cell(150, 100), 1, Kar, FireMode.HoldFire);
            int mg = w.Add(Cell(100, 160), 1, Bren, FireMode.HoldFire);
            Assert.That(w.TicksUntilTarget(a, mg), Is.GreaterThanOrEqualTo(0), "la mitrailleuse à 60 m menace plus que le fusil à 50 m");
            Assert.That(w.Vision.IsVisibleTo(0, mg), Is.True);
        }

        [Test]
        public void Target_NeverUnspottedBehindWallOrOutOfRange()
        {
            TacticalMap map = NavigationTests.Grass();
            for (int y = 80; y <= 120; y++)
            {
                map.SetBlockers(125, y, BlockerFlags.Vision);
            }
            var w = new World(map);
            int a = w.Add(Cell(100, 100), 0, Kar);
            w.Add(Cell(150, 100), 1, Kar, FireMode.HoldFire);
            w.Add(Cell(100, 560), 1, Kar, FireMode.HoldFire);
            w.Run(800);
            Assert.That(w.Fire.TargetOf(a), Is.EqualTo(-1));
            Assert.That(w.Fire.ShotsOf(a), Is.Zero);
        }

        [TestCase(0, 30)]
        [TestCase(50, 20)]
        [TestCase(100, 10)]
        public void Aim_HalfToOneAndHalfSecondByTraining(int training, int expectedTicks)
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, Kar);
            int b = w.Add(Cell(130, 100), 1, Kar, FireMode.HoldFire);
            w.Fire.SetTraining(a, training);
            Assert.That(w.TicksUntilTarget(a, b), Is.GreaterThanOrEqualTo(0));
            long acquired = w.Tick;
            while (w.Fire.ShotsOf(a) == 0)
            {
                Assert.That(w.Soldiers.StateOf(a), Is.EqualTo(SoldierState.Aiming));
                w.Run(1);
                Assert.That(w.Tick - acquired, Is.LessThanOrEqualTo(expectedTicks));
            }
            Assert.That(w.Tick - acquired, Is.EqualTo(expectedTicks));
        }

        [Test]
        public void Cadence_RateOfFireThenReload_StatesForTheView()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, Graze);
            int b = w.Add(Cell(140, 100), 1, Kar, FireMode.HoldFire);
            w.Fire.SetTraining(a, 100);
            Assert.That(w.TicksUntilTarget(a, b), Is.GreaterThanOrEqualTo(0));
            var shots = new long[11];
            int fired = 0;
            for (int t = 0; t < 400 && fired < 11; t++)
            {
                int before = w.Fire.ShotsOf(a);
                w.Run(1);
                if (w.Fire.ShotsOf(a) > before)
                {
                    Assert.That(w.Fire.ShotsOf(a), Is.EqualTo(before + 1), "un coup par tick à 600 coups/min");
                    Assert.That(w.Soldiers.StateOf(a), Is.EqualTo(fired == 9 ? SoldierState.Reloading : SoldierState.Firing));
                    Assert.That(w.Fire.LastShotTargetOf(a), Is.EqualTo(b));
                    Assert.That(w.Fire.LastShotTickOf(a), Is.EqualTo(w.Tick - 1));
                    shots[fired++] = w.Tick;
                }
            }
            Assert.That(fired, Is.EqualTo(11));
            for (int k = 1; k < 10; k++)
            {
                Assert.That(shots[k] - shots[k - 1], Is.EqualTo(2), "600 coups/min = un coup tous les 2 ticks");
            }
            Assert.That(shots[10] - shots[9], Is.EqualTo(60), "chargeur de 10 vide : rechargement de 3 s");
            Assert.That(w.Soldiers.IsDead(b), Is.False, "blessures légères seulement");
        }

        [Test]
        public void Hits_FrequencyMatchesHitChance()
        {
            var w = new World(seed: 11);
            int a = w.Add(Cell(100, 100), 0, Graze);
            w.Add(Cell(140, 100), 1, Kar, FireMode.HoldFire);
            w.Run(8000);
            int shots = w.Fire.ShotsOf(a);
            Assert.That(shots, Is.GreaterThan(900), "10 coups toutes les 78 ticks environ");
            double ratio = (double)w.Fire.HitsOf(a) / shots;
            Assert.That(ratio, Is.InRange(0.25, 0.35), "P_touche = 0,3 (arme plate, debout, immobile)");
        }

        [Test]
        public void Lethality_KillOrSevereWound()
        {
            var w = new World();
            w.Add(Cell(100, 100), 0, "weapon.test.lethal");
            w.Add(Cell(100, 140), 0, "weapon.test.maim");
            int killed = w.Add(Cell(130, 100), 1, Kar, FireMode.HoldFire);
            int maimed = w.Add(Cell(130, 140), 1, Kar, FireMode.HoldFire);
            w.Run(400);
            Assert.That(w.Soldiers.IsDead(killed), Is.True);
            Assert.That(w.Soldiers.StateOf(maimed), Is.EqualTo(SoldierState.Wounded));
            Assert.That(w.Fire.TargetOf(killed), Is.EqualTo(-1));
        }

        [Test]
        public void Mode_HoldFire_NeverShoots()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire);
            int b = w.Add(Cell(140, 100), 1, Graze);
            w.Run(600);
            Assert.That(w.Fire.TargetOf(b), Is.EqualTo(a), "l'ennemi, lui, tire");
            Assert.That(w.Fire.TargetOf(a), Is.EqualTo(-1));
            Assert.That(w.Fire.ShotsOf(a), Is.Zero);
        }

        [Test]
        public void Mode_ReturnFire_OnlyAgainstThoseFiringAtUs()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, Kar, FireMode.ReturnFire);
            w.Add(Cell(100, 103), 0, Kar, FireMode.HoldFire, squad: 0);
            int near = w.Add(Cell(120, 100), 1, Kar, FireMode.HoldFire);
            int shooter = w.Add(Cell(160, 100), 1, Graze, FireMode.HoldFire);
            w.Run(400);
            Assert.That(w.Fire.TargetOf(a), Is.EqualTo(-1), "personne ne nous tire dessus");
            w.Fire.SetMode(shooter, FireMode.FireAtWill, FVec2.Zero);
            Assert.That(w.TicksUntilTarget(a, shooter), Is.GreaterThanOrEqualTo(0), "riposte contre celui qui tire, pas le plus proche");
            Assert.That(w.Fire.TargetOf(a), Is.Not.EqualTo(near));
        }

        [Test]
        public void Mode_CoverSector_IgnoresEnemiesOutsideTheSector()
        {
            World Setup(FireMode mode, out int a, out int north, out int east)
            {
                var w = new World();
                a = w.Add(Cell(100, 100), 0, Kar);
                w.Fire.SetMode(a, mode, Cell(200, 100));
                north = w.Add(Cell(100, 125), 1, Kar, FireMode.HoldFire);
                east = w.Add(Cell(160, 100), 1, Kar, FireMode.HoldFire);
                return w;
            }
            World free = Setup(FireMode.FireAtWill, out int a1, out int north1, out _);
            Assert.That(free.TicksUntilTarget(a1, north1), Is.GreaterThanOrEqualTo(0), "à volonté : le plus proche");
            World sector = Setup(FireMode.CoverSector, out int a2, out int north2, out int east2);
            Assert.That(sector.TicksUntilTarget(a2, east2), Is.GreaterThanOrEqualTo(0), "secteur est");
            sector.Run(200);
            Assert.That(sector.Fire.TargetOf(a2), Is.Not.EqualTo(north2));
        }

        [Test]
        public void Snapshot_RoundTrip_ContinuesIdentically()
        {
            var w = new World();
            w.Add(Cell(100, 100), 0, Kar);
            w.Add(Cell(100, 103), 0, Bren);
            w.Add(Cell(160, 100), 1, Kar);
            w.Add(Cell(160, 104), 1, Graze);
            w.Run(137);
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            w.Fire.Save(writer);
            writer.Complete();
            var copy = new FireControl(w.Soldiers, w.Movement, w.Vision, Rules(), w.Registry, 99);
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            copy.Load(reader);
            reader.ReadEnd();
            Assert.That(Hash(copy), Is.EqualTo(Hash(w.Fire)));
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var w = new World();
            for (int k = 0; k < 8; k++)
            {
                w.Add(Cell(100 + (k * 3), 100 + ((k % 2) * 60)), k % 2, k % 4 == 0 ? Bren : Kar);
            }
            w.Run(200);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(200);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void InfantrySimulation_FireModeCommand_HashAndSnapshot()
        {
            TacticalMap map = NavigationTests.Grass();
            var layers = new DerivedLayers(map, null, null);
            DataRegistry<WeaponDefinition> weapons = Weapons();
            InfantrySimulation Make() => new InfantrySimulation(map, layers, Array.Empty<byte>(), NavigationTests.Movement(), 4,
                visibility: VisibilityTests.Rules(), combat: Rules(), weapons: weapons, seed: 5);
            InfantrySimulation sim = Make();
            Assert.That(sim.Fire, Is.Not.Null);
            int a = sim.Soldiers.Add(1, 0, 0, Cell(100, 100), Fix.Zero, 100);
            int b = sim.Soldiers.Add(1, 1, 0, Cell(140, 100), Fix.Zero, 100);
            sim.Visibility!.SetSide(b, 1);
            sim.Fire!.SetWeapon(a, weapons.IndexOf(Kar));
            sim.Fire.SetWeapon(b, weapons.IndexOf(Kar));
            var hold = new[]
            {
                FireControl.Order(0, 0, 0, sim.Soldiers.UidOf(a), FireMode.HoldFire, FVec2.Zero),
                FireControl.Order(0, 1, 0, sim.Soldiers.UidOf(b), FireMode.HoldFire, FVec2.Zero),
            };
            sim.Tick(hold);
            Assert.That(sim.Fire.ModeOf(a), Is.EqualTo(FireMode.HoldFire));
            for (int t = 0; t < 200; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(sim.Fire.ShotsOf(a) + sim.Fire.ShotsOf(b), Is.Zero);
            sim.Tick(new[] { FireControl.Order(sim.CurrentTick, 0, 1, sim.Soldiers.UidOf(a), FireMode.FireAtWill, FVec2.Zero) });
            for (int t = 0; t < 60; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(sim.Fire.ShotsOf(a), Is.GreaterThan(0));
            var stream = new MemoryStream();
            sim.Save(stream);
            InfantrySimulation copy = Make();
            stream.Position = 0;
            copy.Load(stream);
            Assert.That(copy.Hash(), Is.EqualTo(sim.Hash()));
            for (int t = 0; t < 100; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
                copy.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(copy.Hash(), Is.EqualTo(sim.Hash()));
        }

        [Test]
        public void Demo_TwoSidesAt100m_FirefightWithCasualties()
        {
            // Bout en bout sur la mise en place de la démo (méthode, clôture S3) : deux escouades par camp, écartées de side_gap_m.
            TacticalMap map = NavigationTests.Grass();
            var layers = new DerivedLayers(map, null, null);
            MovementRules movement = NavigationTests.Movement();
            DataRegistry<WeaponDefinition> weapons = Weapons();
            InfantryDemoSetup setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", movement);
            var sim = new InfantrySimulation(map, layers, Array.Empty<byte>(), movement, setup.Total, visibility: VisibilityTests.Rules(),
                combat: Rules(), weapons: weapons, seed: 3);
            Assert.That(setup.Spawn(sim, 256, 256, setup.SideGap), Is.EqualTo(setup.Total));
            int[] shots = new int[2], dead = new int[2];
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                sim.Visibility!.SetSide(i, sim.Soldiers.SquadOf(i) < setup.Squads / 2 ? 0 : 1);
                sim.Fire!.SetWeapon(i, weapons.IndexOf(setup.WeaponForRole(sim.Soldiers.RoleOf(i))));
            }
            Assert.That(sim.Fire!.WeaponOf(0), Is.EqualTo(weapons.IndexOf("weapon.ger.mp40")), "le chef a son arme");
            for (int t = 0; t < 60 * 20; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                int side = sim.Visibility!.SideOf(i);
                shots[side] += sim.Fire.ShotsOf(i);
                dead[side] += sim.Soldiers.IsDead(i) ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"démo 60 s : coups {shots[0]} / {shots[1]}, morts {dead[0]} / {dead[1]}");
            Assert.That(shots[0], Is.GreaterThan(0));
            Assert.That(shots[1], Is.GreaterThan(0));
            Assert.That(dead[0] + dead[1], Is.GreaterThan(0), "en une minute à 100 m, des morts");
        }

        private static ulong Hash(FireControl f)
        {
            var h = new StateHasher();
            f.WriteHash(h);
            return h.Digest();
        }
    }
}
