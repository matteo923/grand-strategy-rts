// T-S4-04 : tests d'acceptation de la couverture directionnelle, écrits depuis la roadmap (S4) avant le code : « Chaque point
// de couverture (décor, fenêtre, pli de terrain) a une normale ; la protection se calcule par l'angle entre la direction du
// tir et cette normale. Un décor détruit perd un niveau de couverture. » Formule du sprint : M_couv = 1,0 sans couverture,
// 0,65 en couverture légère, 0,35 en couverture lourde, seulement si le tireur est dans l'arc de protection (±60° autour de
// la normale de l'abri). Test du sprint : 8 fusiliers à découvert contre 8 en couverture lourde à 100 m perdent ≥ 70 %.
using System;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class CoverTests
    {
        private static string Text => NavigationTests.RepoFile("data", "base", "units", "combat.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static FVec2 At(double x, double y) => new FVec2(M(x), M(y));

        private static Fix M(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static Fix Degrees(int d) => (Fix)d * Fix.Pi / (Fix)180;

        private static DataRegistry<PropDefinition> PropTypes() => PropDefinition.Load(new StrictJsonReader(),
            NavigationTests.RepoFile("data", "base", "props", "props.json"), "props.json");

        private static DataRegistry<BuildingDefinition> BuildingTypes() => BuildingDefinition.Load(new StrictJsonReader(),
            NavigationTests.RepoFile("data", "base", "props", "buildings.json"), "buildings.json");

        private static CoverPoints Empty(int capacity = 16, PropLayer? props = null, BuildingLayer? buildings = null) =>
            new CoverPoints(FireControlTests.Rules(), 512, 512, capacity, props, buildings);

        /// <summary>Point de pli de terrain en (101, 100,5), normale vers l'est ; le soldat est juste derrière, en (100,5, 100,5).</summary>
        private static CoverPoints EastFold(CoverLevel level)
        {
            CoverPoints cover = Empty();
            cover.AddTerrain(At(101.5, 100.5), Fix.Zero, level);
            return cover;
        }

        [Test]
        public void Rules_FromData_MatchRoadmap()
        {
            CombatRules r = FireControlTests.Rules();
            Assert.That(r.CoverFactor(CoverLevel.None), Is.EqualTo(Fix.One));
            Assert.That(r.CoverFactor(CoverLevel.Light), Is.EqualTo(M(0.65)));
            Assert.That(r.CoverFactor(CoverLevel.Heavy), Is.EqualTo(M(0.35)));
            Assert.That((double)r.CoverArcCos.Raw / 4294967296.0, Is.EqualTo(0.5).Within(1e-4), "arc de ± 60°");
            Assert.That(r.DestroyedCoverLoss, Is.EqualTo(1), "un décor détruit perd un niveau");
            Assert.That(r.WindowCover, Is.EqualTo(CoverLevel.Heavy));
            Assert.That(r.CoverRadius, Is.GreaterThan(Fix.Zero));
        }

        [TestCase("\"heavy\": 0.35", "\"heavy\": 1.5")]
        [TestCase("\"window_level\": 2", "\"window_level\": 3")]
        [TestCase("\"arc_half_angle_deg\": 60", "\"arc_half_angle_deg\": 0")]
        [TestCase("\"destroyed_level_loss\": 1", "\"destroyed_level_loss\": 1, \"inconnue\": 1")]
        public void Rules_InvalidData_Rejected(string from, string to)
        {
            Assert.That(Text, Does.Contain(from));
            Assert.Throws<JsonDataException>(() => FireControlTests.Rules(Text.Replace(from, to)));
        }

        [Test]
        public void Props_CoverFacing_FromData_OrientationByDefault()
        {
            DataRegistry<PropDefinition> types = PropTypes();
            Assert.That(types[types.IndexOf("prop.tree_deciduous")].CoverAllAround, Is.True, "un arbre protège de tous côtés");
            Assert.That(types[types.IndexOf("prop.bush")].CoverAllAround, Is.True);
            Assert.That(types[types.IndexOf("prop.stone_wall_low")].CoverAllAround, Is.False, "un muret protège face à sa normale");
            Assert.That(types[types.IndexOf("prop.sandbags")].CoverAllAround, Is.False);
            DataRegistry<PropDefinition> legacy = PropDefinition.Load(new StrictJsonReader(), PropDataTests.Props, "props.json");
            Assert.That(legacy[legacy.IndexOf("prop.wall")].CoverAllAround, Is.False, "champ absent : orientation");
            Assert.Throws<JsonDataException>(() => PropDefinition.Load(new StrictJsonReader(),
                PropDataTests.Props.Replace("\"cover\": 2,", "\"cover\": 2, \"cover_facing\": \"partout\","), "props.json"));
        }

        [TestCase(0, CoverLevel.Heavy)]
        [TestCase(30, CoverLevel.Heavy)]
        [TestCase(-55, CoverLevel.Heavy)]
        [TestCase(65, CoverLevel.None)]
        [TestCase(-70, CoverLevel.None)]
        [TestCase(180, CoverLevel.None)]
        public void Protection_ByAngleBetweenShotAndNormal(int shooterDegrees, CoverLevel expected)
        {
            CoverPoints cover = EastFold(CoverLevel.Heavy);
            FVec2 soldier = At(100.5, 100.5);
            Fix a = Degrees(shooterDegrees);
            FVec2 shooter = soldier + (new FVec2(FixMath.Cos(a), FixMath.Sin(a)) * (Fix)100);
            Assert.That(cover.ProtectionAt(soldier, shooter), Is.EqualTo(expected), $"tireur à {shooterDegrees}° de la normale");
        }

        [Test]
        public void Protection_OnlyNearThePoint()
        {
            CoverPoints cover = EastFold(CoverLevel.Light);
            FVec2 shooter = At(200.5, 100.5);
            Assert.That(cover.ProtectionAt(At(100.5, 100.5), shooter), Is.EqualTo(CoverLevel.Light), "à 1 m de l'abri");
            Assert.That(cover.ProtectionAt(At(98.5, 100.5), shooter), Is.EqualTo(CoverLevel.None), "à 3 m : hors de l'abri");
            Assert.That(cover.ProtectionAt(At(101.5, 104.5), shooter), Is.EqualTo(CoverLevel.None), "à 4 m sur le côté");
        }

        [Test]
        public void Protection_BestLevelAmongPointsInArc()
        {
            DataRegistry<PropDefinition> types = PropTypes();
            var props = new PropLayer(types, 4);
            props.Add(types.IndexOf("prop.bush"), At(100.5, 101.5), Fix.Zero); // léger, tout autour, au nord du soldat
            CoverPoints cover = Empty(8, props);
            Assert.That(cover.AddProps(), Is.EqualTo(1));
            cover.AddTerrain(At(101.5, 100.5), Fix.Zero, CoverLevel.Heavy); // lourd, face à l'est
            FVec2 soldier = At(100.5, 100.5);
            Assert.That(cover.ProtectionAt(soldier, At(200.5, 100.5)), Is.EqualTo(CoverLevel.Heavy), "tir de l'est");
            Assert.That(cover.ProtectionAt(soldier, At(100.5, 200.5)), Is.EqualTo(CoverLevel.Light), "tir du nord : le buisson");
            Assert.That(cover.ProtectionAt(soldier, At(160.5, 160.5)), Is.EqualTo(CoverLevel.Heavy), "45° : dans les deux arcs");
            Assert.That(cover.ProtectionAt(soldier, At(0.5, 100.5)), Is.EqualTo(CoverLevel.None), "tir de l'ouest : à découvert");
        }

        [Test]
        public void Props_AllAroundFacesTheSoldier_OrientedFacesItsNormal()
        {
            DataRegistry<PropDefinition> types = PropTypes();
            var props = new PropLayer(types, 4);
            int tree = props.Add(types.IndexOf("prop.tree_deciduous"), At(110.5, 100.5), Fix.Zero);
            int wall = props.Add(types.IndexOf("prop.stone_wall_low"), At(150.5, 101.5), Fix.Pi / (Fix)2); // normale vers le nord
            CoverPoints cover = Empty(8, props);
            Assert.That(cover.AddProps(), Is.EqualTo(2));
            Assert.That(cover.KindOf(0), Is.EqualTo(CoverKind.Prop));
            Assert.That(cover.SourceOf(0), Is.EqualTo(tree));
            Assert.That(cover.SourceOf(1), Is.EqualTo(wall));
            FVec2 behindTree = At(109.5, 100.5);
            Assert.That(cover.ProtectionAt(behindTree, At(300.5, 100.5)), Is.EqualTo(CoverLevel.Light), "l'arbre entre le soldat et le tireur");
            Assert.That(cover.ProtectionAt(behindTree, At(300.5, 250.5)), Is.EqualTo(CoverLevel.Light), "37° : encore dans l'arc");
            Assert.That(cover.ProtectionAt(behindTree, At(0.5, 100.5)), Is.EqualTo(CoverLevel.None), "l'arbre dans le dos");
            FVec2 behindWall = At(150.5, 100.5);
            Assert.That(cover.ProtectionAt(behindWall, At(150.5, 300.5)), Is.EqualTo(CoverLevel.Heavy), "tir du nord, face au muret");
            Assert.That(cover.ProtectionAt(behindWall, At(350.5, 100.5)), Is.EqualTo(CoverLevel.None), "tir de l'est : de flanc");
        }

        [Test]
        public void DestroyedProp_LosesOneLevel()
        {
            DataRegistry<PropDefinition> types = PropTypes();
            var props = new PropLayer(types, 4);
            int wall = props.Add(types.IndexOf("prop.stone_wall_low"), At(101.5, 100.5), Fix.Zero);
            int tree = props.Add(types.IndexOf("prop.tree_deciduous"), At(101.5, 200.5), Fix.Zero);
            CoverPoints cover = Empty(8, props);
            cover.AddProps();
            Assert.That(cover.LevelOf(0), Is.EqualTo(CoverLevel.Heavy));
            Assert.That(cover.LevelOf(1), Is.EqualTo(CoverLevel.Light));
            ulong before = Hash(cover);
            props.ApplyDamage(wall, props.HitPointsOf(wall));
            props.ApplyDamage(tree, props.HitPointsOf(tree));
            Assert.That(cover.LevelOf(0), Is.EqualTo(CoverLevel.Light), "muret détruit : lourd → léger");
            Assert.That(cover.LevelOf(1), Is.EqualTo(CoverLevel.None), "arbre détruit : léger → aucun");
            Assert.That(cover.ProtectionAt(At(100.5, 100.5), At(200.5, 100.5)), Is.EqualTo(CoverLevel.Light));
            Assert.That(Hash(cover), Is.Not.EqualTo(before), "l'état de la couverture est dans le hash");
        }

        [Test]
        public void Windows_NormalOutOfTheNearestWall_LoseALevelWithTheirWall()
        {
            DataRegistry<BuildingDefinition> types = BuildingTypes();
            var buildings = new BuildingLayer(types, 2);
            int farm = buildings.Add(types.IndexOf("building.farmhouse"), At(200, 200), Fix.Zero); // 10 × 8 m
            CoverPoints cover = Empty(16, null, buildings);
            Assert.That(cover.AddWindows(), Is.EqualTo(8), "6 fenêtres au rez-de-chaussée, 2 à l'étage");
            Assert.That(cover.KindOf(0), Is.EqualTo(CoverKind.Window));
            Assert.That(cover.SourceOf(0), Is.EqualTo(farm));
            Assert.That(cover.PositionOf(0), Is.EqualTo(At(202.5, 200)), "fenêtre (250 cm, 0) du mur sud");
            Assert.That(cover.LevelOf(0), Is.EqualTo(CoverLevel.Heavy), "niveau des fenêtres (données)");
            FVec2 inside = At(202.5, 200.5);
            Assert.That(cover.ProtectionAt(inside, At(202.5, 100)), Is.EqualTo(CoverLevel.Heavy), "tir du sud, par la fenêtre");
            Assert.That(cover.ProtectionAt(At(200.5, 204), At(50, 204)), Is.EqualTo(CoverLevel.Heavy), "fenêtre ouest (0, 400 cm)");
            Assert.That(cover.ProtectionAt(At(200.5, 204), At(350, 204)), Is.EqualTo(CoverLevel.None), "tir de l'est : dans le dos");
            buildings.ApplySegmentDamage(farm, 0, buildings.SegmentHitPointsOf(farm, 0));
            Assert.That(cover.LevelOf(0), Is.EqualTo(CoverLevel.Light), "mur détruit : la fenêtre perd un niveau");
        }

        [Test]
        public void AddTerrain_InvalidArguments_Rejected()
        {
            CoverPoints cover = Empty(1);
            Assert.Throws<ArgumentOutOfRangeException>(() => cover.AddTerrain(At(-1, 5), Fix.Zero, CoverLevel.Light), "hors carte");
            Assert.Throws<ArgumentOutOfRangeException>(() => cover.AddTerrain(At(5, 5), Fix.TwoPi, CoverLevel.Light), "angle");
            cover.AddTerrain(At(5, 5), Fix.Zero, CoverLevel.Light);
            Assert.Throws<InvalidOperationException>(() => cover.AddTerrain(At(6, 5), Fix.Zero, CoverLevel.Light), "capacité");
            Assert.Throws<InvalidOperationException>(() => cover.AddProps(), "pas de décors");
        }

        [Test]
        public void HitChance_CoverFactorThenClamp()
        {
            CombatRules r = FireControlTests.Rules();
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            WeaponDefinition kar = weapons[weapons.IndexOf("weapon.ger.kar98k")];
            Fix open = r.HitChance(kar, (Fix)100, Posture.Standing, false, Gait.Walk);
            Assert.That(r.HitChance(kar, (Fix)100, Posture.Standing, false, Gait.Walk, CoverLevel.None), Is.EqualTo(open));
            Assert.That(r.HitChance(kar, (Fix)100, Posture.Standing, false, Gait.Walk, CoverLevel.Light), Is.EqualTo(open * M(0.65)));
            Assert.That(r.HitChance(kar, (Fix)100, Posture.Standing, false, Gait.Walk, CoverLevel.Heavy), Is.EqualTo(open * M(0.35)));
            Assert.That(r.HitChance(kar, (Fix)400, Posture.Standing, true, Gait.Run, CoverLevel.Heavy), Is.EqualTo(r.MinHit), "plancher");
        }

        [TestCase(0, 0.105)]
        [TestCase(90, 0.3)]
        public void Hits_TargetInHeavyCover_OnlyWhenShooterInArc(int fromNormalDegrees, double expected)
        {
            // Cible derrière un pli lourd face à l'est ; tireur à 40 m, dans l'axe de la normale ou de flanc (90°).
            CoverPoints cover = EastFold(CoverLevel.Heavy);
            var w = new Duel(cover, seed: 13);
            Fix a = Degrees(fromNormalDegrees);
            FVec2 target = At(100.5, 100.5);
            FVec2 from = target + (new FVec2(FixMath.Cos(a), FixMath.Sin(a)) * (Fix)40);
            int shooter = w.Add(from, 0, "weapon.test.graze");
            w.Add(target, 1, "weapon.ger.kar98k", FireMode.HoldFire);
            w.Run(8000);
            int shots = w.Fire.ShotsOf(shooter);
            Assert.That(shots, Is.GreaterThan(900));
            Assert.That((double)w.Fire.HitsOf(shooter) / shots, Is.EqualTo(expected).Within(0.035), "P_touche = 0,3 × M_couv");
        }

        [Test]
        public void ProtectionAndFire_AllocateNothing()
        {
            DataRegistry<PropDefinition> types = PropTypes();
            var props = new PropLayer(types, 64);
            for (int k = 0; k < 64; k++)
            {
                props.Add(types.IndexOf(k % 2 == 0 ? "prop.bush" : "prop.sandbags"), Cell(100 + (k % 8), 100 + (k / 8)), Fix.Zero);
            }
            CoverPoints cover = Empty(64, props);
            cover.AddProps();
            var w = new Duel(cover);
            for (int k = 0; k < 8; k++)
            {
                w.Add(Cell(100 + k, 100 + ((k % 2) * 50)), k % 2, "weapon.ger.kar98k");
            }
            w.Run(200);
            long before = GC.GetAllocatedBytesForCurrentThread();
            CoverLevel sum = CoverLevel.None;
            for (int k = 0; k < 1000; k++)
            {
                sum |= cover.ProtectionAt(Cell(100 + (k % 8), 100 + (k % 8)), Cell(300, 300));
            }
            w.Run(200);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(sum, Is.Not.EqualTo(CoverLevel.None));
        }

        [Test]
        public void InfantrySimulation_CoverGoesToFire_InHashAndSnapshot()
        {
            TacticalMap map = NavigationTests.Grass();
            var layers = new DerivedLayers(map, null, null);
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            DataRegistry<PropDefinition> types = PropTypes();
            var props = new PropLayer(types, 1);
            int wall = props.Add(types.IndexOf("prop.stone_wall_low"), At(141.5, 100.5), Fix.Pi);
            var cover = new CoverPoints(FireControlTests.Rules(), map.Width, map.Height, 1, props, null);
            cover.AddProps();
            InfantrySimulation Make() => new InfantrySimulation(map, layers, Array.Empty<byte>(), NavigationTests.Movement(), 4,
                visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: weapons, seed: 5, cover: cover);
            InfantrySimulation sim = Make();
            Assert.That(sim.Fire!.Cover, Is.SameAs(cover));
            int a = sim.Soldiers.Add(1, 0, 0, Cell(100, 100), Fix.Zero, 100);
            int b = sim.Soldiers.Add(1, 1, 0, Cell(142, 100), Fix.Zero, 100);
            sim.Visibility!.SetSide(b, 1);
            sim.Fire.SetWeapon(a, weapons.IndexOf("weapon.ger.kar98k"));
            sim.Fire.SetWeapon(b, weapons.IndexOf("weapon.ger.kar98k"));
            for (int t = 0; t < 100; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            var stream = new System.IO.MemoryStream();
            sim.Save(stream);
            InfantrySimulation copy = Make();
            stream.Position = 0;
            copy.Load(stream);
            Assert.That(copy.Fire!.Cover, Is.SameAs(cover), "la couverture survit au rechargement");
            Assert.That(copy.Hash(), Is.EqualTo(sim.Hash()));
            ulong intact = sim.Hash();
            props.ApplyDamage(wall, props.HitPointsOf(wall));
            Assert.That(sim.Hash(), Is.Not.EqualTo(intact), "décor détruit : hash différent");
        }

        [Test]
        public void Duel_EightInOpenAgainstEightInHeavyCoverAt100m_DefendersWinMostly()
        {
            // Test du sprint (version statique, sans suppression ni moral : T-S4-05, banc complet T-S4-09) : 8 fusiliers à
            // découvert contre 8 retranchés derrière un pli lourd face à eux, à 100 m. DUELS=N élargit l'échantillon.
            int duels = int.TryParse(Environment.GetEnvironmentVariable("DUELS"), out int n) && n > 0 ? n : 5;
            int defenderWins = 0;
            for (int d = 0; d < duels; d++)
            {
                CoverPoints cover = Empty(8);
                var w = new Duel(cover, seed: 1000 + (ulong)d);
                int[] attackers = new int[8], defenders = new int[8];
                for (int k = 0; k < 8; k++)
                {
                    attackers[k] = w.Add(Cell(100, 90 + (k * 3)), 0, "weapon.ger.kar98k");
                    defenders[k] = w.Add(Cell(200, 90 + (k * 3)), 1, "weapon.ger.kar98k");
                    cover.AddTerrain(Cell(199, 90 + (k * 3)), Fix.Pi, CoverLevel.Heavy); // normale vers l'ouest
                }
                for (int t = 0; t < 20 * 600 && Standing(w, attackers) > 0 && Standing(w, defenders) > 0; t++)
                {
                    w.Run(1);
                }
                defenderWins += Standing(w, defenders) > Standing(w, attackers) ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"duels : les retranchés gagnent {defenderWins} sur {duels}");
            Assert.That(defenderWins, Is.GreaterThanOrEqualTo((int)Math.Ceiling(duels * 0.7)));
        }

        [Test]
        public void Demo_EastSideEntrenched_LosesFewerSoldiers()
        {
            // Bout en bout sur la mise en place de la démo (méthode, clôture S3) : le camp 1 derrière un pli lourd face à l'ouest.
            TacticalMap map = NavigationTests.Grass();
            var layers = new DerivedLayers(map, null, null);
            MovementRules movement = NavigationTests.Movement();
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            InfantryDemoSetup setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", movement);
            Assert.That(setup.EntrenchedLevel, Is.EqualTo(CoverLevel.Heavy));
            var cover = new CoverPoints(FireControlTests.Rules(), map.Width, map.Height, setup.Total);
            var sim = new InfantrySimulation(map, layers, Array.Empty<byte>(), movement, setup.Total, visibility: VisibilityTests.Rules(),
                combat: FireControlTests.Rules(), weapons: weapons, seed: 3, cover: cover);
            Assert.That(setup.Spawn(sim, 256, 256, setup.SideGap), Is.EqualTo(setup.Total));
            Assert.That(setup.Entrench(sim, cover), Is.EqualTo(setup.Total / 2), "un pli par soldat du camp 1");
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                sim.Visibility!.SetSide(i, sim.Soldiers.SquadOf(i) < setup.Squads / 2 ? 0 : 1);
                sim.Fire!.SetWeapon(i, weapons.IndexOf(setup.WeaponForRole(sim.Soldiers.RoleOf(i))));
            }
            for (int t = 0; t < 60 * 20; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            int[] dead = new int[2];
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                dead[sim.Visibility!.SideOf(i)] += sim.Soldiers.IsDead(i) ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"démo 60 s, camp 1 retranché : morts {dead[0]} / {dead[1]}");
            Assert.That(dead[1], Is.LessThan(dead[0]), "le camp retranché perd moins de soldats");
        }

        private static int Standing(Duel w, int[] soldiers)
        {
            int count = 0;
            foreach (int s in soldiers)
            {
                SoldierState state = w.Soldiers.StateOf(s);
                count += state == SoldierState.Dead || state == SoldierState.Wounded ? 0 : 1;
            }
            return count;
        }

        private static ulong Hash(CoverPoints cover)
        {
            var h = new StateHasher();
            cover.WriteHash(h);
            return h.Digest();
        }

        /// <summary>Petit monde de tir sur herbe, avec couverture (comme celui de <see cref="FireControlTests"/>).</summary>
        private sealed class Duel
        {
            private long _tick;

            public Duel(CoverPoints cover, ulong seed = 7)
            {
                TacticalMap map = NavigationTests.Grass();
                var layers = new DerivedLayers(map, null, null);
                Soldiers = new Soldiers(32);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), NavigationTests.Movement());
                Vision = new Visibility(Soldiers, map, layers, VisibilityTests.Rules(), 2);
                Registry = FireControlTests.Weapons();
                Fire = new FireControl(Soldiers, Movement, Vision, FireControlTests.Rules(), Registry, seed, cover);
            }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Visibility Vision { get; }

            public DataRegistry<WeaponDefinition> Registry { get; }

            public FireControl Fire { get; }

            public int Add(FVec2 at, int side, string weapon, FireMode mode = FireMode.FireAtWill)
            {
                int i = Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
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
        }
    }
}
