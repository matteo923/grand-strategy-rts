// T-S4-06 : tests d'acceptation des blessures et des soins, écrits depuis la roadmap (S4) avant le code. Blessure légère : le
// soldat continue avec une précision × 0,7. Blessure grave : au sol, perd 1 PV par seconde, meurt en 90 s sans soin. Le médecin
// soigne un blessé en 8 s à moins de 5 m. Un blessé évacué vers l'arrière devient récupérable (clé du rapport de bataille, S15).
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
    public class WoundTests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const string Graze = "weapon.test.graze";
        private const string Maim = "weapon.test.maim";

        private static string Text => NavigationTests.RepoFile("data", "base", "units", "wounds.json");

        internal static WoundRules Rules(string? text = null) =>
            WoundRules.Load(new StrictJsonReader(), text ?? Text, "wounds.json", NavigationTests.Movement());

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        [Test]
        public void Rules_FromData_MatchRoadmap()
        {
            WoundRules r = Rules();
            Assert.That(D(r.LightHitFactor), Is.EqualTo(0.7).Within(1e-6));
            Assert.That(r.BleedHitPointsPerSecond, Is.EqualTo(1));
            Assert.That(r.BleedOutSeconds, Is.EqualTo(90));
            Assert.That(r.SevereHitPoints, Is.EqualTo(90), "1 PV par seconde pendant 90 s");
            Assert.That(r.TreatTicks, Is.EqualTo(8 * 20));
            Assert.That(r.MedicRange, Is.EqualTo((Fix)5));
            Assert.That(r.MedicRole, Is.EqualTo(NavigationTests.Movement().RoleIndexOf("role.medic")));
            Assert.That(r.EvacuationRadius, Is.GreaterThan(Fix.Zero));
        }

        [Test]
        public void Rules_BadData_Throw()
        {
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"light\": {", "\"x\": 1, \"light\": {")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"hit_factor\": 0.7", "\"hit_factor\": 1.5")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"bleed_out_s\": 90", "\"bleed_out_s\": 0")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"role.medic\"", "\"role.inconnu\"")));
        }

        [Test]
        public void LightWound_KeepsFighting_AccuracyTimesPointSeven()
        {
            double Rate(bool wounded)
            {
                var w = new World(seed: 11);
                int s = w.Add(Cell(100, 100), 0, Graze);
                w.Add(Cell(100, 150), 1, Graze, FireMode.HoldFire);
                if (wounded)
                {
                    w.Casualties.Inflict(s, WoundStatus.Light);
                }
                w.Run(20 * 1000);
                Assert.That(w.Casualties.WoundOf(s), Is.EqualTo(wounded ? WoundStatus.Light : WoundStatus.None));
                Assert.That(w.Soldiers.StateOf(s), Is.Not.EqualTo(SoldierState.Wounded), "le blessé léger reste debout");
                Assert.That(w.Casualties.CanFire(s), Is.True);
                return (double)w.Fire.HitsOf(s) / w.Fire.ShotsOf(s);
            }
            Assert.That(Rate(false), Is.EqualTo(0.3).Within(0.025));
            Assert.That(Rate(true), Is.EqualTo(0.3 * 0.7).Within(0.025), "précision × 0,7");
        }

        [Test]
        public void SevereWound_OnGround_LosesOneHpPerSecond_DiesAt90s()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar);
            w.Movement.SetDestination(s, Cell(140, 100), Gait.Run);
            w.Casualties.Inflict(s, WoundStatus.Severe);
            Assert.That(w.Soldiers.StateOf(s), Is.EqualTo(SoldierState.Wounded));
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(90), "réserve de 90 s");
            w.Run(19);
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(90));
            w.Run(1);
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(89), "1 PV par seconde");
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(Cell(100, 100)), "au sol : ne bouge plus");
            Assert.That(w.Soldiers.PostureOf(s), Is.EqualTo(Posture.Prone));
            Assert.That(w.Casualties.CanFire(s), Is.False);
            w.Run((90 * 20) - 21);
            Assert.That(w.Soldiers.IsDead(s), Is.False, "vivant à 90 s moins un tick");
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(1));
            w.Run(1);
            Assert.That(w.Soldiers.IsDead(s), Is.True, "mort en 90 s sans soin");
            Assert.That(w.Casualties.IsRecoverable(s), Is.False);
        }

        [Test]
        public void SevereWound_AlreadyLow_KeepsItsHitPoints()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar);
            w.Soldiers.ApplyDamage(s, 70);
            w.Casualties.Inflict(s, WoundStatus.Severe);
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(30), "jamais plus de PV qu'avant la blessure");
        }

        [Test]
        public void Medic_Within5m_StabilizesIn8s_ThenBleedingStops()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar);
            int medic = w.Add(Cell(104, 100), 0, Kar, role: w.Wounds.MedicRole);
            int enemy = w.Add(Cell(100, 160), 1, Kar, FireMode.HoldFire);
            Assert.That(w.Casualties.IsMedic(medic), Is.True);
            w.Casualties.Inflict(s, WoundStatus.Severe);
            w.Run(8 * 20 - 1);
            Assert.That(w.Casualties.WoundOf(s), Is.EqualTo(WoundStatus.Severe), "pas avant 8 s");
            Assert.That(w.Casualties.PatientOf(medic), Is.EqualTo(s));
            Assert.That(w.Casualties.CanFire(medic), Is.False, "le médecin soigne au lieu de tirer");
            w.Run(1);
            Assert.That(w.Casualties.WoundOf(s), Is.EqualTo(WoundStatus.Stabilized), "soigné en 8 s");
            Assert.That(w.Casualties.PatientOf(medic), Is.EqualTo(-1));
            int hp = w.Soldiers.HitPointsOf(s);
            w.Run(20 * 120);
            Assert.That(w.Soldiers.IsDead(s), Is.False, "plus de saignement");
            Assert.That(w.Soldiers.HitPointsOf(s), Is.EqualTo(hp));
            Assert.That(w.Casualties.CanFire(s), Is.False, "toujours hors de combat");
            w.Soldiers.ApplyDamage(medic, 100);
            w.Fire.SetMode(enemy, FireMode.FireAtWill, FVec2.Zero);
            w.Run(20 * 5);
            Assert.That(w.Fire.TargetOf(enemy), Is.EqualTo(-1), "un blessé n'est pas une cible");
            Assert.That(w.Soldiers.PostureOf(s), Is.EqualTo(Posture.Prone));
            w.Movement.SetDestination(s, Cell(90, 100), Gait.Walk);
            w.Run(20);
            Assert.That(w.Soldiers.PositionOf(s).X, Is.LessThan(Cell(100, 100).X), "le blessé soigné rampe");
        }

        [Test]
        public void Medic_Beyond5m_OrOtherSide_DoesNotTreat()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire);
            int far = w.Add(Cell(106, 100), 0, Kar, FireMode.HoldFire, w.Wounds.MedicRole);
            int enemy = w.Add(Cell(100, 103), 1, Kar, FireMode.HoldFire, w.Wounds.MedicRole);
            w.Casualties.Inflict(s, WoundStatus.Severe);
            w.Run(20 * 30);
            Assert.That(w.Casualties.PatientOf(far), Is.EqualTo(-1), "à 6 m : trop loin");
            Assert.That(w.Casualties.PatientOf(enemy), Is.EqualTo(-1), "médecin de l'autre camp");
            w.Run(20 * 60);
            Assert.That(w.Soldiers.IsDead(s), Is.True);
        }

        [Test]
        public void Medic_LeavingRange_RestartsTreatment()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire);
            int medic = w.Add(Cell(103, 100), 0, Kar, FireMode.HoldFire, w.Wounds.MedicRole);
            w.Casualties.Inflict(s, WoundStatus.Severe);
            w.Run(100);
            Assert.That(w.Casualties.TreatmentTicksOf(medic), Is.EqualTo(100));
            w.Soldiers.SetPosition(medic, Cell(120, 100));
            w.Run(1);
            Assert.That(w.Casualties.PatientOf(medic), Is.EqualTo(-1));
            Assert.That(w.Casualties.TreatmentTicksOf(medic), Is.EqualTo(0));
            w.Soldiers.SetPosition(medic, Cell(103, 100));
            w.Run(159);
            Assert.That(w.Casualties.WoundOf(s), Is.EqualTo(WoundStatus.Severe), "les 8 s recommencent");
            w.Run(1);
            Assert.That(w.Casualties.WoundOf(s), Is.EqualTo(WoundStatus.Stabilized));
        }

        [Test]
        public void Evacuated_ToRear_BecomesRecoverable()
        {
            var w = new World();
            FVec2 rear = Cell(60, 100);
            w.Casualties.SetEvacuationPoint(0, rear);
            int light = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire);
            int severe = w.Add(Cell(100, 104), 0, Kar, FireMode.HoldFire);
            int medic = w.Add(Cell(102, 104), 0, Kar, FireMode.HoldFire, w.Wounds.MedicRole);
            int healthy = w.Add(Cell(100, 108), 0, Kar, FireMode.HoldFire);
            int enemy = w.Add(Cell(200, 100), 1, Kar, FireMode.HoldFire);
            w.Casualties.Inflict(light, WoundStatus.Light);
            w.Casualties.Inflict(severe, WoundStatus.Severe);
            w.Run(8 * 20);
            Assert.That(w.Casualties.WoundOf(severe), Is.EqualTo(WoundStatus.Stabilized));
            w.Movement.SetDestination(light, rear, Gait.Walk);
            w.Movement.SetDestination(severe, rear, Gait.Walk);
            w.Movement.SetDestination(healthy, rear, Gait.Walk);
            w.Movement.SetDestination(medic, rear, Gait.Walk);
            w.Run(20 * 200);
            Assert.That(w.Casualties.IsRecoverable(light), Is.True, "blessé léger évacué");
            Assert.That(w.Casualties.IsRecoverable(severe), Is.True, "blessé grave soigné puis évacué");
            Assert.That(w.Casualties.WoundOf(light), Is.EqualTo(WoundStatus.Evacuated));
            Assert.That(w.Casualties.IsRecoverable(healthy), Is.False, "un soldat valide à l'arrière n'est pas récupérable");
            Assert.That(w.Casualties.IsRecoverable(medic), Is.False);
            Assert.That(w.Casualties.RecoverableCount(0), Is.EqualTo(2));
            Assert.That(w.Casualties.RecoverableCount(1), Is.EqualTo(0));
            Assert.That(w.Soldiers.IsDead(light), Is.False);
            Assert.That(w.Casualties.CanFire(light), Is.False, "évacué : hors de la bataille");
            w.Fire.SetMode(enemy, FireMode.FireAtWill, FVec2.Zero);
            w.Run(20 * 3);
            Assert.That(w.Fire.TargetOf(enemy), Is.Not.EqualTo(light));
            Assert.That(w.Fire.TargetOf(enemy), Is.Not.EqualTo(severe));
        }

        [Test]
        public void Evacuation_WithoutPoint_NeverRecoverable()
        {
            var w = new World();
            int light = w.Add(Cell(100, 100), 1, Kar, FireMode.HoldFire);
            w.Casualties.SetEvacuationPoint(0, Cell(100, 100));
            w.Casualties.Inflict(light, WoundStatus.Light);
            w.Run(20);
            Assert.That(w.Casualties.IsRecoverable(light), Is.False, "le point d'évacuation de l'autre camp ne compte pas");
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Casualties.SetEvacuationPoint(2, Cell(1, 1)));
        }

        [Test]
        public void FireControl_HitsWoundThroughCasualties()
        {
            var w = new World(seed: 5);
            int grazer = w.Add(Cell(100, 100), 0, Graze);
            int maimer = w.Add(Cell(100, 160), 0, Maim);
            int a = w.Add(Cell(140, 100), 1, Kar, FireMode.HoldFire);
            int b = w.Add(Cell(140, 160), 1, Kar, FireMode.HoldFire);
            w.Fire.SetMode(grazer, FireMode.CoverSector, Cell(140, 100));
            w.Fire.SetMode(maimer, FireMode.CoverSector, Cell(140, 160));
            w.Run(20 * 10);
            Assert.That(w.Casualties.WoundOf(a), Is.EqualTo(WoundStatus.Light), "balle « légère » : blessé léger");
            Assert.That(w.Soldiers.StateOf(a), Is.Not.EqualTo(SoldierState.Wounded));
            Assert.That(w.Casualties.WoundOf(b), Is.EqualTo(WoundStatus.Severe), "balle « grave » : blessé grave");
            Assert.That(w.Soldiers.HitPointsOf(b), Is.LessThanOrEqualTo(90));
            Assert.That(w.Soldiers.StateOf(b), Is.EqualTo(SoldierState.Wounded));
        }

        [Test]
        public void InfantrySimulation_HashSnapshotAndNoAllocation()
        {
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            InfantrySimulation Make()
            {
                TacticalMap map = NavigationTests.Grass();
                var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: weapons,
                    seed: 9, morale: MoraleTests.Rules(), wounds: Rules());
                for (int k = 0; k < 6; k++)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        int role = k == 5 ? Rules().MedicRole : 0;
                        int i = sim.Soldiers.Add(1, side, role, Cell(100 + (side * 60), 100 + (k * 3)), Fix.Zero, 100);
                        sim.Visibility!.SetSide(i, side);
                        sim.Fire!.SetWeapon(i, weapons.IndexOf(Kar));
                    }
                }
                sim.Fire!.Casualties!.SetEvacuationPoint(0, Cell(40, 100));
                return sim;
            }
            InfantrySimulation w = Make();
            ulong before = w.Hash();
            w.Fire!.Casualties!.Inflict(0, WoundStatus.Light);
            Assert.That(w.Hash(), Is.Not.EqualTo(before), "blessures dans le hash");
            for (int t = 0; t < 400; t++)
            {
                w.Tick(ReadOnlySpan<Command>.Empty);
            }
            var stream = new MemoryStream();
            w.Save(stream);
            InfantrySimulation copy = Make();
            stream.Position = 0;
            copy.Load(stream);
            Assert.That(copy.Hash(), Is.EqualTo(w.Hash()));
            for (int t = 0; t < 400; t++)
            {
                w.Tick(ReadOnlySpan<Command>.Empty);
                copy.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(copy.Hash(), Is.EqualTo(w.Hash()), "même suite après rechargement");
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 200; t++)
            {
                w.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - bytes, Is.Zero);
        }

        [Test]
        public void Demo_MedicsAndEvacuation()
        {
            // Bout en bout sur la mise en place de la démo (règle 10) : un médecin par escouade, un point d'évacuation par camp.
            TacticalMap map = NavigationTests.Grass();
            MovementRules movement = NavigationTests.Movement();
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            InfantryDemoSetup setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", movement);
            WoundRules rules = Rules();
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement,
                setup.Total + setup.Squads, orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(),
                combat: FireControlTests.Rules(), weapons: weapons, seed: 3, morale: MoraleTests.Rules(), wounds: rules);
            setup.Spawn(sim, 256, 256, setup.SideGap);
            Assert.That(setup.DeployMedics(sim), Is.EqualTo(setup.Squads));
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                sim.Visibility!.SetSide(i, setup.SideOf(sim.Soldiers.SquadOf(i)));
                sim.Fire!.SetWeapon(i, weapons.IndexOf(setup.WeaponForRole(sim.Soldiers.RoleOf(i))));
            }
            setup.SetEvacuationPoints(sim);
            int medics = 0;
            for (int i = setup.Total; i < sim.Soldiers.Count; i++)
            {
                medics += sim.Soldiers.RoleOf(i) == rules.MedicRole ? 1 : 0;
                Assert.That(sim.Soldiers.SquadOf(i), Is.EqualTo(i - setup.Total), "un médecin par escouade");
            }
            Assert.That(medics, Is.EqualTo(setup.Squads));
            Assert.That(sim.Fire!.Casualties!.HasEvacuationPoint(0) && sim.Fire.Casualties.HasEvacuationPoint(1), Is.True);
            Assert.That(sim.Fire.Casualties.EvacuationPointOf(0).X, Is.LessThan(sim.Fire.Casualties.EvacuationPointOf(1).X),
                "camp 0 à l'ouest : son arrière est à l'ouest");
            int wounded = 0;
            for (int t = 0; t < 60 * 20; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                wounded += sim.Fire.Casualties.WoundOf(i) != WoundStatus.None ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"démo 60 s avec blessures : {wounded} blessés");
            Assert.That(wounded, Is.GreaterThan(0), "des blessés en 60 s");
        }

        /// <summary>Monde de tir sur herbe avec blessures, sans moral (escouade = camp).</summary>
        private sealed class World
        {
            public World(ulong seed = 7, int capacity = 16)
            {
                TacticalMap map = NavigationTests.Grass();
                var layers = new DerivedLayers(map, null, null);
                Soldiers = new Soldiers(capacity);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), NavigationTests.Movement());
                Vision = new Visibility(Soldiers, map, layers, VisibilityTests.Rules(), 2);
                Registry = FireControlTests.Weapons();
                Wounds = Rules();
                Fire = new FireControl(Soldiers, Movement, Vision, FireControlTests.Rules(), Registry, seed, wounds: Wounds);
            }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Visibility Vision { get; }

            public DataRegistry<WeaponDefinition> Registry { get; }

            public WoundRules Wounds { get; }

            public FireControl Fire { get; }

            public Casualties Casualties => Fire.Casualties!;

            public long Tick { get; private set; }

            public int Add(FVec2 at, int side, string weapon, FireMode mode = FireMode.FireAtWill, int role = 0)
            {
                int i = Soldiers.Add(1, side, role, at, Fix.Zero, 100);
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
                    Vision.Step(Tick);
                    Fire.Step(Tick);
                    Tick++;
                }
            }
        }
    }
}
