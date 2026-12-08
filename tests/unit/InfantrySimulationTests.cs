using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    /// <summary>
    /// Tests d'acceptation de la démo jouable de S3 (T-S3-07 partie a), écrits depuis le brief : 40 soldats en
    /// 4 escouades posés sur des cellules franchissables, ordres « aller à » sous forme de commandes appliquées au tick
    /// où elles sont horodatées, commandes invalides ignorées, hash identique sur deux exécutions et après snapshot.
    /// </summary>
    [TestFixture]
    public class InfantrySimulationTests
    {
        private const int TicksPerSecond = 20;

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

        private static MovementRules Rules() => MovementRules.Load(new StrictJsonReader(),
            RepoFile("data", "base", "units", "movement.json"), "movement.json",
            RepoFile("data", "base", "units", "roles.json"), "roles.json");

        private static InfantryDemoSetup Setup(MovementRules rules) => InfantryDemoSetup.Load(new StrictJsonReader(),
            RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", rules);

        // Carte d'herbe 512×512 avec un étang d'eau profonde au centre : la mise en place doit le contourner.
        private static InfantrySimulation World(out InfantryDemoSetup setup, bool pond = true)
        {
            var map = new TacticalMap(512, 512);
            map.Grounds.Fill(GroundType.Grass);
            if (pond)
            {
                for (int y = 250; y < 262; y++)
                {
                    for (int x = 240; x < 272; x++)
                    {
                        map.Grounds[y * 512 + x] = GroundType.DeepWater;
                    }
                }
            }
            MovementRules rules = Rules();
            setup = Setup(rules);
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), rules, setup.Total);
            Assert.That(setup.Spawn(sim, 256, 256), Is.EqualTo(setup.Total));
            return sim;
        }

        private static FVec2 Cell(int x, int y) => new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2));

        [Test]
        public void Spawn_DonneesDeLaDemo_QuaranteSoldatsEnQuatreEscouadesDeDix()
        {
            InfantrySimulation sim = World(out InfantryDemoSetup setup);
            Assert.That(setup.Total, Is.EqualTo(40));
            Assert.That(sim.Soldiers.Count, Is.EqualTo(40));
            var perSquad = new int[4];
            for (int i = 0; i < 40; i++)
            {
                perSquad[sim.Soldiers.SquadOf(i)]++;
            }
            Assert.That(perSquad, Is.EqualTo(new[] { 10, 10, 10, 10 }));
        }

        [Test]
        public void Spawn_Roles_ChefPuisRoleLourdPuisFusiliers()
        {
            InfantrySimulation sim = World(out InfantryDemoSetup setup);
            for (int i = 0; i < 40; i++)
            {
                int expected = i % 10 == 0 ? setup.LeaderRole : i % 10 == 1 ? setup.HeavyRole : setup.RiflemanRole;
                Assert.That(sim.Soldiers.RoleOf(i), Is.EqualTo(expected), $"soldat {i}");
            }
        }

        [Test]
        public void Spawn_EtangAuCentre_ChaqueSoldatSurUneCelluleFranchissableDistincte()
        {
            InfantrySimulation sim = World(out _);
            for (int i = 0; i < 40; i++)
            {
                FVec2 p = sim.Soldiers.PositionOf(i);
                Assert.That(sim.IsPassableCell((int)p.X, (int)p.Y), Is.True, $"soldat {i} sur une cellule infranchissable");
                for (int j = 0; j < i; j++)
                {
                    FVec2 q = sim.Soldiers.PositionOf(j);
                    Assert.That((int)p.X == (int)q.X && (int)p.Y == (int)q.Y, Is.False, $"soldats {j} et {i} sur la même cellule");
                }
            }
        }

        [Test]
        public void Move_CommandeHorodatee_AppliqueeAuTickPrevuSeulement()
        {
            InfantrySimulation sim = World(out _);
            var runner = new SimRunner(sim, new CommandQueue(), TicksPerSecond);
            int uid = sim.Soldiers.UidOf(0);
            runner.Queue.Enqueue(InfantryCommands.Move(5, 0, 0, uid, Cell(100, 100), Gait.Walk));
            runner.RunUntil(5);
            Assert.That(sim.Movement.HasDestination(0), Is.False, "ordre appliqué avant son tick");
            runner.RunUntil(6);
            Assert.That(sim.Movement.HasDestination(0), Is.True, "ordre non appliqué à son tick");
            Assert.That(sim.Movement.DestinationOf(0), Is.EqualTo(Cell(100, 100)));
        }

        [Test]
        public void Move_TerrainLibre_SoldatArriveADestination()
        {
            InfantrySimulation sim = World(out _, pond: false);
            var runner = new SimRunner(sim, new CommandQueue(), TicksPerSecond);
            FVec2 start = sim.Soldiers.PositionOf(0);
            FVec2 target = new FVec2(start.X - (Fix)20, start.Y - (Fix)20); // vers le nord-ouest, loin des autres
            runner.Queue.Enqueue(InfantryCommands.Move(0, 0, 0, sim.Soldiers.UidOf(0), target, Gait.Run));
            runner.RunUntil(20 * TicksPerSecond);
            Assert.That((double)FVec2.DistanceSquared(sim.Soldiers.PositionOf(0), target).Raw / 4294967296.0, Is.LessThan(0.25));
        }

        [Test]
        public void Move_CommandesInvalides_IgnoreesSansException()
        {
            InfantrySimulation sim = World(out _);
            ulong reference = sim.Hash();
            var invalid = new[]
            {
                new Command(0, 0, 0, 999, sim.Soldiers.UidOf(0), Cell(1, 1).X.Raw, Cell(1, 1).Y.Raw, 0), // type inconnu
                InfantryCommands.Move(0, 0, 1, 9999, Cell(1, 1), Gait.Walk),                          // soldat absent
                InfantryCommands.Move(0, 0, 2, sim.Soldiers.UidOf(1), Cell(600, 1), Gait.Walk),        // hors carte
                new Command(0, 0, 3, InfantryCommands.MoveType, sim.Soldiers.UidOf(2), Cell(1, 1).X.Raw, Cell(1, 1).Y.Raw, 7),
            };
            Assert.DoesNotThrow(() => sim.Tick(invalid));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(sim.Movement.HasDestination(i), Is.False, $"soldat {i}");
            }
            Assert.That(reference, Is.Not.EqualTo(0UL));
        }

        private static ulong[] Play(int saveAt)
        {
            InfantrySimulation sim = World(out _);
            var runner = new SimRunner(sim, new CommandQueue(), TicksPerSecond);
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                // Toute l'infanterie traverse l'étang en diagonale : séparation et obstacles sollicités.
                runner.Queue.Enqueue(InfantryCommands.Move(10, 0, i, sim.Soldiers.UidOf(i), Cell(300 - i, 220 + i), i % 2 == 0 ? Gait.Walk : Gait.Run));
            }
            var hashes = new ulong[300];
            for (int t = 0; t < hashes.Length; t++)
            {
                if (t == saveAt)
                {
                    var ms = new MemoryStream();
                    sim.Save(ms);
                    ms.Position = 0;
                    sim.Load(ms);
                }
                runner.Step();
                hashes[t] = sim.Hash();
            }
            return hashes;
        }

        [Test]
        public void Hash_DeuxExecutions_Identiques()
        {
            Assert.That(Play(-1), Is.EqualTo(Play(-1)));
        }

        [Test]
        public void Hash_SnapshotRechargeAuTick150_SuiteIdentique()
        {
            Assert.That(Play(150), Is.EqualTo(Play(-1)));
        }

        [Test]
        public void Load_VersionInconnue_Refusee()
        {
            InfantrySimulation sim = World(out _);
            var ms = new MemoryStream();
            var writer = new SnapshotWriter(ms, InfantrySimulation.SnapshotVersion + 1);
            writer.WriteInt64(0);
            writer.Complete();
            ms.Position = 0;
            Assert.Throws<InvalidDataException>(() => sim.Load(ms));
        }
    }
}
