// T-S3-05 : tests d'acceptation des ordres, écrits depuis la spécification du ticket : Move, MoveFast, Sneak, Hold, Face,
// Garrison, Retreat, Follow, file d'ordres avec Maj ; tout ordre est une commande sérialisable, appliquée au tick suivant.
// Critère du sprint : hash identique sur deux exécutions (et après un snapshot) ; zéro allocation par tick.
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
    [TestFixture]
    public class OrderTests
    {
        private const int TicksPerSecond = 20;

        // Maison de la carte de test : rectangle infranchissable de 6 × 4 cellules en (250, 250).
        private static readonly int[] Houses = { 250, 250, 6, 4 };

        internal static OrderRules Rules(string? text = null) => OrderRules.Load(new StrictJsonReader(),
            text ?? NavigationTests.RepoFile("data", "base", "units", "orders.json"), "orders.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(FVec2.DistanceSquared(a, b).Raw / 4294967296.0);

        private static double Meters(Fix f) => f.Raw / 4294967296.0;

        private sealed class World
        {
            private int _sequence;

            public World(bool formations = false)
            {
                TacticalMap map = NavigationTests.Grass();
                NavigationTests.Wall(map, Houses[0], Houses[1], Houses[0] + Houses[2] - 1, Houses[1] + Houses[3] - 1);
                Movement = NavigationTests.Movement();
                Rules = OrderTests.Rules();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), Movement, 64,
                    NavigationTests.Rules(), formations ? FormationTests.Rules() : null, Rules, Houses);
                Runner = new SimRunner(Sim, new CommandQueue(), TicksPerSecond);
            }

            public MovementRules Movement { get; }

            public OrderRules Rules { get; }

            public InfantrySimulation Sim { get; }

            public SimRunner Runner { get; }

            public SoldierOrders Orders => Sim.Orders;

            public long Next => Sim.CurrentTick + 1;

            public int Seq => _sequence++;

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);

            public int Add(int x, int y, int squad = 0) =>
                Sim.Soldiers.Add(1, squad, Movement.RoleIndexOf("role.rifleman"), Cell(x, y), Fix.Zero, 100);

            public FVec2 Pos(int soldier) => Sim.Soldiers.PositionOf(soldier);

            public void Send(Command command) => Runner.Queue.Enqueue(command);

            public void Move(int soldier, FVec2 goal, bool queued = false)
            {
                Command c = InfantryCommands.Move(Next, 0, Seq, Uid(soldier), goal, Gait.Walk);
                Send(queued ? InfantryCommands.Queued(c) : c);
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Runner.Step();
                }
            }

            // Ordre de chaque genre, pour les tests de hash et de snapshot.
            public void Script(long tick)
            {
                if (tick == 1)
                {
                    Send(InfantryCommands.MoveFast(tick, 0, Seq, Uid(0), Cell(200, 300)));
                    Send(InfantryCommands.Queued(InfantryCommands.Sneak(tick, 0, Seq, Uid(0), Cell(180, 320))));
                    Send(InfantryCommands.Queued(InfantryCommands.Face(tick, 0, Seq, Uid(0), Cell(180, 400))));
                    Send(InfantryCommands.Follow(tick, 0, Seq, Uid(1), Uid(0)));
                    Send(InfantryCommands.Garrison(tick, 0, Seq, Uid(2), 0));
                    Send(InfantryCommands.Garrison(tick, 0, Seq, Uid(3), 0));
                    Send(InfantryCommands.Move(tick, 0, Seq, Uid(4), Cell(300, 300), Gait.Walk));
                }
                if (tick == 150)
                {
                    Send(InfantryCommands.Retreat(tick, 0, Seq, Uid(4), Cell(256, 120)));
                    Send(InfantryCommands.Hold(tick, 0, Seq, Uid(3)));
                }
            }
        }

        private static World Five()
        {
            var w = new World();
            for (int k = 0; k < 5; k++)
            {
                w.Add(240 + (k * 4), 200);
            }
            return w;
        }

        private static void Play(World w, int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                w.Script(w.Next);
                w.Run(1);
            }
        }

        [Test]
        public void Rules_Donnees_ValeursPositivesEtCleInconnueRefusee()
        {
            OrderRules rules = Rules();
            Assert.That(rules.FollowDistance, Is.GreaterThan(Fix.Zero));
            Assert.That(rules.FollowRepath, Is.GreaterThan(Fix.Zero));
            Assert.That(rules.QueueCapacity, Is.GreaterThanOrEqualTo(2));
            Assert.That(rules.GarrisonSpacing, Is.GreaterThanOrEqualTo(1));
            string text = NavigationTests.RepoFile("data", "base", "units", "orders.json");
            Assert.Throws<JsonDataException>(() => Rules(text.Replace("\"certainty\"", "\"inconnue\": 1, \"certainty\"")));
        }

        [Test]
        public void Commandes_HuitOrdresEtMaj_SerialiseesPuisRelues_Identiques()
        {
            Command[] all =
            {
                InfantryCommands.Move(5, 0, 0, 7, Cell(10, 20), Gait.Walk),
                InfantryCommands.MoveFast(5, 0, 1, 7, Cell(10, 20)),
                InfantryCommands.Sneak(5, 0, 2, 7, Cell(10, 20)),
                InfantryCommands.Hold(5, 0, 3, 7),
                InfantryCommands.Face(5, 0, 4, 7, Cell(30, 40)),
                InfantryCommands.Garrison(5, 0, 5, 7, 2),
                InfantryCommands.Retreat(5, 0, 6, 7, Cell(1, 2)),
                InfantryCommands.Follow(5, 0, 7, 7, 8),
                InfantryCommands.Queued(InfantryCommands.Move(5, 0, 8, 7, Cell(10, 20), Gait.Walk)),
            };
            Assert.That(InfantryCommands.KindOf(all[0]), Is.EqualTo(OrderKind.Move));
            Assert.That(InfantryCommands.KindOf(all[1]), Is.EqualTo(OrderKind.MoveFast));
            Assert.That(InfantryCommands.KindOf(all[2]), Is.EqualTo(OrderKind.Sneak));
            Assert.That(InfantryCommands.KindOf(all[3]), Is.EqualTo(OrderKind.Hold));
            Assert.That(InfantryCommands.KindOf(all[4]), Is.EqualTo(OrderKind.Face));
            Assert.That(InfantryCommands.KindOf(all[5]), Is.EqualTo(OrderKind.Garrison));
            Assert.That(InfantryCommands.KindOf(all[6]), Is.EqualTo(OrderKind.Retreat));
            Assert.That(InfantryCommands.KindOf(all[7]), Is.EqualTo(OrderKind.Follow));
            Assert.That(InfantryCommands.KindOf(all[8]), Is.EqualTo(OrderKind.Move));
            Assert.That(InfantryCommands.IsQueued(all[8]), Is.True);
            Assert.That(InfantryCommands.IsQueued(all[0]), Is.False);
            var replay = new Replay(new ReplayHeader(1, 2, 3, 100));
            replay.Commands.AddRange(all);
            replay.EndTick = 6;
            using var stream = new MemoryStream();
            replay.Write(stream);
            stream.Position = 0;
            Assert.That(Replay.Read(stream).Commands, Is.EqualTo(all));
        }

        [Test]
        public void Ordre_HorodateAuTickSuivant_RienAuTickCourantPuisAppliqueAuSuivant()
        {
            World w = Five();
            w.Run(3);
            FVec2 start = w.Pos(0);
            w.Move(0, Cell(240, 300)); // horodaté CurrentTick + 1
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.None));
            w.Run(1); // tick courant : l'ordre n'est pas encore joué
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.None));
            Assert.That(w.Pos(0), Is.EqualTo(start));
            w.Run(1);
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.Move));
            w.Run(40);
            Assert.That(w.Pos(0).Y, Is.GreaterThan(start.Y));
        }

        [TestCase(OrderKind.Move, Posture.Standing, Gait.Walk)]
        [TestCase(OrderKind.MoveFast, Posture.Standing, Gait.Run)]
        [TestCase(OrderKind.Sneak, Posture.Crouched, Gait.Walk)]
        public void Deplacement_TroisAllures_PostureEtVitesseDesRegles(OrderKind kind, Posture posture, Gait gait)
        {
            World w = Five();
            FVec2 goal = Cell(240, 400);
            w.Send(kind == OrderKind.Move ? InfantryCommands.Move(w.Next, 0, w.Seq, w.Uid(0), goal, Gait.Walk)
                : kind == OrderKind.MoveFast ? InfantryCommands.MoveFast(w.Next, 0, w.Seq, w.Uid(0), goal)
                : InfantryCommands.Sneak(w.Next, 0, w.Seq, w.Uid(0), goal));
            w.Run(TicksPerSecond * 2);
            Assert.That(w.Sim.Soldiers.PostureOf(0), Is.EqualTo(posture));
            FVec2 before = w.Pos(0);
            w.Run(TicksPerSecond * 4);
            double expected = Meters(w.Movement.BaseSpeed(posture, gait) * w.Movement.GroundMultiplier(GroundType.Grass)) * 4;
            Assert.That(Distance(before, w.Pos(0)), Is.EqualTo(expected).Within(expected * 0.02), kind.ToString());
        }

        [Test]
        public void Sneak_PuisMove_SeRelevePourMarcher()
        {
            World w = Five();
            w.Send(InfantryCommands.Sneak(w.Next, 0, w.Seq, w.Uid(0), Cell(240, 400)));
            w.Run(10);
            w.Move(0, Cell(240, 400));
            w.Run(3);
            Assert.That(w.Sim.Soldiers.PostureOf(0), Is.EqualTo(Posture.Standing));
        }

        [Test]
        public void Hold_EnMarche_SArreteSurPlaceEtVideLaFile()
        {
            World w = Five();
            w.Move(0, Cell(240, 400));
            w.Move(0, Cell(100, 400), queued: true);
            w.Run(TicksPerSecond * 3);
            w.Send(InfantryCommands.Hold(w.Next, 0, w.Seq, w.Uid(0)));
            w.Run(2);
            FVec2 stopped = w.Pos(0);
            w.Run(TicksPerSecond * 5);
            Assert.That(Distance(stopped, w.Pos(0)), Is.LessThan(0.05));
            Assert.That(w.Orders.QueuedCount(0), Is.Zero);
            Assert.That(w.Sim.Movement.HasDestination(0), Is.False);
        }

        [Test]
        public void Face_PointAlEst_SoldatImmobileTourneVersLePoint()
        {
            World w = Five();
            FVec2 start = w.Pos(0);
            w.Send(InfantryCommands.Face(w.Next, 0, w.Seq, w.Uid(0), Cell(400, 200)));
            w.Run(3);
            Assert.That(Meters(w.Sim.Soldiers.FacingOf(0)), Is.EqualTo(0.0).Within(0.01), "est = angle 0");
            w.Send(InfantryCommands.Face(w.Next, 0, w.Seq, w.Uid(0), Cell(240, 400)));
            w.Run(3);
            Assert.That(Meters(w.Sim.Soldiers.FacingOf(0)), Is.EqualTo(Math.PI / 2).Within(0.01), "nord = π/2");
            Assert.That(w.Pos(0), Is.EqualTo(start));
        }

        [Test]
        public void File_Maj_TroisOrdres_ExecutesDansLOrdrePuisFileVide()
        {
            World w = Five();
            w.Move(0, Cell(240, 220));
            w.Move(0, Cell(270, 220), queued: true);
            w.Move(0, Cell(270, 190), queued: true);
            w.Run(2);
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.Move));
            Assert.That(w.Orders.QueuedCount(0), Is.EqualTo(2));
            bool passedFirst = false, passedSecond = false;
            for (int t = 0; t < TicksPerSecond * 90; t++)
            {
                w.Run(1);
                passedFirst |= Distance(w.Pos(0), Cell(240, 220)) < 0.5;
                passedSecond |= passedFirst && Distance(w.Pos(0), Cell(270, 220)) < 0.5;
            }
            Assert.That(passedFirst && passedSecond, Is.True, "premier puis deuxième point atteints dans l'ordre");
            Assert.That(Distance(w.Pos(0), Cell(270, 190)), Is.LessThan(0.5));
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.None));
            Assert.That(w.Orders.QueuedCount(0), Is.Zero);
        }

        [Test]
        public void File_MajSurSoldatInactif_ExecuteTout_De_Suite()
        {
            World w = Five();
            w.Move(0, Cell(240, 230), queued: true);
            w.Run(2);
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.Move));
            Assert.That(w.Orders.QueuedCount(0), Is.Zero);
        }

        [Test]
        public void File_OrdreSansMaj_RemplaceLOrdreEtVideLaFile()
        {
            World w = Five();
            w.Move(0, Cell(240, 300));
            w.Move(0, Cell(270, 300), queued: true);
            w.Run(10);
            w.Move(0, Cell(200, 200));
            w.Run(2);
            Assert.That(w.Orders.QueuedCount(0), Is.Zero);
            w.Run(TicksPerSecond * 40);
            Assert.That(Distance(w.Pos(0), Cell(200, 200)), Is.LessThan(0.5));
        }

        [Test]
        public void File_Pleine_OrdreEnTropIgnore()
        {
            World w = Five();
            w.Move(0, Cell(240, 400));
            for (int k = 0; k < w.Rules.QueueCapacity + 3; k++)
            {
                w.Move(0, Cell(240 + k, 300), queued: true);
            }
            w.Run(2);
            Assert.That(w.Orders.QueuedCount(0), Is.EqualTo(w.Rules.QueueCapacity));
        }

        [Test]
        public void Garrison_QuatreSoldats_EmplacementsDistinctsContreLaMaisonAccroupisVersLExterieur()
        {
            World w = Five();
            for (int i = 0; i < 4; i++)
            {
                w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(i), 0));
            }
            w.Run(TicksPerSecond * 60);
            var center = new FVec2((Fix)253, (Fix)252);
            for (int i = 0; i < 4; i++)
            {
                Assert.That(w.Orders.IsGarrisoned(i), Is.True, $"soldat {i}");
                Assert.That(w.Sim.Soldiers.PostureOf(i), Is.EqualTo(Posture.Crouched));
                int x = (int)w.Pos(i).X, y = (int)w.Pos(i).Y;
                bool ring = x >= 249 && x <= 256 && y >= 249 && y <= 254 && (x == 249 || x == 256 || y == 249 || y == 254);
                Assert.That(ring, Is.True, $"soldat {i} en ({x}, {y}) : contre la maison");
                for (int j = 0; j < i; j++)
                {
                    Assert.That(Distance(w.Pos(i), w.Pos(j)), Is.GreaterThanOrEqualTo(0.9), $"{i} et {j}");
                }
                FVec2 outward = w.Pos(i) - center;
                Fix facing = w.Sim.Soldiers.FacingOf(i);
                Fix dot = (outward.X * FixMath.Cos(facing)) + (outward.Y * FixMath.Sin(facing));
                Assert.That(dot, Is.GreaterThan(Fix.Zero), $"soldat {i} tourné vers l'extérieur");
            }
        }

        [Test]
        public void Garrison_MaisonPleineOuInconnue_OrdreIgnore()
        {
            var w = new World();
            int capacity = w.Orders.GarrisonCapacity(0);
            Assert.That(capacity, Is.GreaterThan(0));
            for (int k = 0; k <= capacity; k++)
            {
                w.Add(200 + k, 200);
            }
            for (int k = 0; k <= capacity; k++)
            {
                w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(k), 0));
            }
            w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(0), 9));
            w.Run(2);
            Assert.That(w.Orders.CurrentOf(capacity), Is.EqualTo(OrderKind.None), "maison pleine");
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.Garrison), "maison 9 inconnue : ordre ignoré");
        }

        [Test]
        public void Garrison_PuisMove_QuitteLaGarnisonEtLibereLEmplacement()
        {
            World w = Five();
            w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(0), 0));
            w.Run(TicksPerSecond * 30);
            Assert.That(w.Orders.IsGarrisoned(0), Is.True);
            w.Move(0, Cell(240, 150));
            w.Run(2);
            Assert.That(w.Orders.IsGarrisoned(0), Is.False);
            Assert.That(w.Sim.Soldiers.PostureOf(0), Is.EqualTo(Posture.Standing));
            Assert.That(w.Orders.GarrisonedCount(0), Is.Zero);
        }

        [Test]
        public void Retreat_CourtVersLePoint_IgnoreLesOrdresJusquALArrivee()
        {
            World w = Five();
            w.Send(InfantryCommands.Retreat(w.Next, 0, w.Seq, w.Uid(0), Cell(240, 100)));
            w.Run(10);
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.Retreat));
            Assert.That(w.Sim.Movement.GaitOf(0), Is.EqualTo(Gait.Run));
            w.Move(0, Cell(240, 400));
            w.Send(InfantryCommands.Hold(w.Next, 0, w.Seq, w.Uid(0)));
            w.Run(TicksPerSecond * 60);
            Assert.That(Distance(w.Pos(0), Cell(240, 100)), Is.LessThan(0.5), "les ordres pendant la retraite sont ignorés");
            Assert.That(w.Orders.CurrentOf(0), Is.EqualTo(OrderKind.None));
            w.Move(0, Cell(240, 110));
            w.Run(TicksPerSecond * 10);
            Assert.That(Distance(w.Pos(0), Cell(240, 110)), Is.LessThan(0.5), "arrivé : obéit de nouveau");
        }

        [Test]
        public void Follow_CibleQuiMarche_SuitAProximiteEtSArreteAvecElle()
        {
            World w = Five();
            w.Send(InfantryCommands.Follow(w.Next, 0, w.Seq, w.Uid(1), w.Uid(0)));
            w.Move(0, Cell(240, 300));
            w.Run(TicksPerSecond * 30);
            Assert.That(w.Orders.CurrentOf(1), Is.EqualTo(OrderKind.Follow));
            Assert.That(w.Orders.FollowTargetOf(1), Is.EqualTo(0));
            w.Move(0, Cell(300, 320));
            w.Run(TicksPerSecond * 120);
            Assert.That(Distance(w.Pos(0), Cell(300, 320)), Is.LessThan(0.5), "cible arrivée");
            double gap = Distance(w.Pos(0), w.Pos(1));
            Assert.That(gap, Is.LessThanOrEqualTo(Meters(w.Rules.FollowDistance + w.Rules.FollowRepath) + 0.5));
            FVec2 at = w.Pos(1);
            w.Run(TicksPerSecond * 5);
            Assert.That(Distance(at, w.Pos(1)), Is.LessThan(0.3), "la cible arrêtée, il ne bouge plus");
        }

        [Test]
        public void Follow_CibleMorte_FinDuSuivi()
        {
            World w = Five();
            w.Send(InfantryCommands.Follow(w.Next, 0, w.Seq, w.Uid(1), w.Uid(0)));
            w.Run(3);
            w.Sim.Soldiers.ApplyDamage(0, 1000);
            w.Run(3);
            Assert.That(w.Orders.CurrentOf(1), Is.EqualTo(OrderKind.None));
            Assert.That(w.Orders.FollowTargetOf(1), Is.EqualTo(-1));
        }

        [Test]
        public void OrdresInvalides_IgnoresSansException()
        {
            World w = Five();
            w.Send(InfantryCommands.Follow(w.Next, 0, w.Seq, w.Uid(1), w.Uid(1)));      // se suivre soi-même
            w.Send(InfantryCommands.Follow(w.Next, 0, w.Seq, w.Uid(2), 999));           // cible absente
            w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(3), -1));          // maison négative
            w.Send(InfantryCommands.Face(w.Next, 0, w.Seq, 999, Cell(1, 1)));           // soldat absent
            w.Send(new Command(w.Next, 0, w.Seq, InfantryCommands.MoveType, w.Uid(4), Cell(9, 9).X.Raw, Cell(9, 9).Y.Raw, 7));
            w.Send(new Command(w.Next, 0, w.Seq, 99 | InfantryCommands.QueuedFlag, w.Uid(4), 0, 0, 0));
            Assert.DoesNotThrow(() => w.Run(5));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(w.Orders.CurrentOf(i), Is.EqualTo(OrderKind.None), $"soldat {i}");
            }
        }

        [Test]
        public void Garrison_MembreDEscouadeFormee_FormationDissoutePuisGarnison()
        {
            var w = new World(formations: true);
            for (int k = 0; k < 3; k++)
            {
                w.Add(240 + (k * 3), 200);
            }
            w.Send(SquadFormations.Order(w.Next, 0, w.Seq, 0, FormationShape.Line));
            w.Run(3);
            for (int k = 0; k < 3; k++)
            {
                w.Send(InfantryCommands.Garrison(w.Next, 0, w.Seq, w.Uid(k), 0));
            }
            w.Run(TicksPerSecond * 60);
            Assert.That(w.Sim.Formations.ShapeOf(0), Is.EqualTo(FormationShape.None));
            for (int k = 0; k < 3; k++)
            {
                Assert.That(w.Orders.IsGarrisoned(k), Is.True, $"soldat {k}");
            }
        }

        [Test]
        public void Hash_DeuxExecutions_IdentiquesEtApresSnapshot()
        {
            World a = Five(), b = Five();
            Play(a, 300);
            Play(b, 300);
            Assert.That(a.Sim.Hash(), Is.EqualTo(b.Sim.Hash()));

            World c = Five(), d = Five();
            Play(c, 120);
            using var stream = new MemoryStream();
            c.Sim.Save(stream);
            stream.Position = 0;
            d.Sim.Load(stream);
            Assert.That(d.Sim.Hash(), Is.EqualTo(c.Sim.Hash()));
            Play(c, 300);
            for (int t = 0; t < 300; t++)
            {
                d.Script(d.Next);
                d.Run(1);
            }
            Assert.That(d.Sim.Hash(), Is.EqualTo(c.Sim.Hash()));
        }

        [Test]
        public void Tick_OrdresEnCours_AucuneAllocation()
        {
            World w = Five();
            Play(w, 200);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(100);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }
    }
}
