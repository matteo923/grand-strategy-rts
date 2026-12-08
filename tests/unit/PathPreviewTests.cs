// T-S3-06 : tests d'acceptation de l'aperçu du trajet, écrits depuis la spécification du ticket (« tracé des chemins,
// aperçu du trajet ») : avant de donner un ordre, la présentation demande le chemin qu'un soldat prendrait jusqu'au
// curseur. La demande est une lecture : elle ne change ni l'état, ni le hash, ni la suite de la simulation ; elle a un
// budget de travail (pas de pic de calcul) et rend « introuvable » si le but est inaccessible ou le budget trop court.
using System;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class PathPreviewTests
    {
        private const int Budget = 100_000;

        private static TacticalMap WalledMap()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 200, 150, 202, 300); // mur nord-sud à contourner
            return map;
        }

        private static InfantrySimulation World()
        {
            TacticalMap map = WalledMap();
            MovementRules movement = NavigationTests.Movement();
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement, 8,
                NavigationTests.Rules());
            sim.Soldiers.Add(1, 0, movement.RoleIndexOf("role.rifleman"), NavigationTests.Cell(190, 200), Fix.Zero, 100);
            return sim;
        }

        [Test]
        public void PreviewPath_AroundWall_EndsAtGoalOnPassableCells()
        {
            InfantrySimulation sim = World();
            FVec2 start = NavigationTests.Cell(190, 200), goal = NavigationTests.Cell(215, 200);
            var waypoints = new FVec2[64];

            int count = sim.PreviewPath(start, goal, Budget, waypoints);

            Assert.That(count, Is.GreaterThan(1), "le mur impose au moins un détour");
            Assert.That(waypoints[count - 1], Is.EqualTo(goal), "le dernier point est le but exact");
            NavigationTests.AssertWalkable(NavigationTests.Grid(WalledMap()), start, waypoints[..count]);
        }

        [Test]
        public void PreviewPath_DoesNotChangeStateHashOrFuture()
        {
            InfantrySimulation previewed = World(), plain = World();
            int uid = plain.Soldiers.UidOf(0);
            ulong before = previewed.Hash();

            previewed.PreviewPath(NavigationTests.Cell(190, 200), NavigationTests.Cell(215, 200), Budget, new FVec2[64]);

            Assert.That(previewed.Hash(), Is.EqualTo(before), "aperçu = lecture");
            Assert.That(previewed.Navigation.HasGoal(0), Is.False, "aucun ordre donné");
            var a = new SimRunner(previewed, new CommandQueue(), SoldierMovement.TicksPerSecond);
            var b = new SimRunner(plain, new CommandQueue(), SoldierMovement.TicksPerSecond);
            a.Queue.Enqueue(InfantryCommands.Move(1, 0, 0, uid, NavigationTests.Cell(215, 200), Gait.Walk));
            b.Queue.Enqueue(InfantryCommands.Move(1, 0, 0, uid, NavigationTests.Cell(215, 200), Gait.Walk));
            for (int t = 0; t < 100; t++)
            {
                a.Step();
                b.Step();
                previewed.PreviewPath(NavigationTests.Cell(100, 100), NavigationTests.Cell(400, 400), Budget, new FVec2[8]);
            }
            Assert.That(previewed.Hash(), Is.EqualTo(plain.Hash()), "suite identique avec ou sans aperçu");
        }

        [Test]
        public void PreviewPath_GoalInsideWall_IsNotFound()
        {
            int count = World().PreviewPath(NavigationTests.Cell(190, 200), NavigationTests.Cell(201, 200), Budget, new FVec2[64]);

            Assert.That(count, Is.EqualTo(-1));
        }

        [Test]
        public void PreviewPath_BudgetTooShort_IsNotFoundAndWorkBounded()
        {
            InfantrySimulation sim = World();

            int count = sim.PreviewPath(NavigationTests.Cell(10, 10), NavigationTests.Cell(500, 500), 5, new FVec2[64]);

            Assert.That(count, Is.EqualTo(-1), "pas de chemin partiel affiché comme complet");
            Assert.That(sim.PreviewPath(NavigationTests.Cell(10, 10), NavigationTests.Cell(500, 500), Budget, new FVec2[64]),
                Is.GreaterThan(0), "la demande suivante repart de zéro");
        }

        [Test]
        public void PreviewPath_SmallBuffer_CopiesWhatFitsAndReturnsTotal()
        {
            InfantrySimulation sim = World();
            FVec2 start = NavigationTests.Cell(190, 200), goal = NavigationTests.Cell(215, 200);
            var all = new FVec2[64];
            int total = sim.PreviewPath(start, goal, Budget, all);
            var one = new FVec2[1];

            Assert.That(sim.PreviewPath(start, goal, Budget, one), Is.EqualTo(total));
            Assert.That(one[0], Is.EqualTo(all[0]));
        }

        [Test]
        public void PreviewPath_WithoutNavigation_IsNotFound()
        {
            TacticalMap map = NavigationTests.Grass();
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 8);

            Assert.That(sim.PreviewPath(NavigationTests.Cell(1, 1), NavigationTests.Cell(5, 5), Budget, new FVec2[8]), Is.EqualTo(-1));
        }
    }
}
