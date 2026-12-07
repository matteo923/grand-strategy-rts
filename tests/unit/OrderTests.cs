// T-S3-05 : tests d'acceptation des ordres, écrits depuis la spécification du ticket : Move, MoveFast, Sneak, Hold, Face,
// Garrison, Retreat, Follow, file d'ordres avec Maj ; tout ordre est une commande sérialisable, appliquée au tick suivant.
// Critère du sprint repris : hash identique sur deux exécutions (et après snapshot des ordres) ; zéro allocation par tick.
using System;
using System.Collections.Generic;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class OrderTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();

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

        private static OrderRules Rules() =>
            OrderRules.Load(Reader, RepoFile("data", "base", "units", "orders.json"), "orders.json");

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static FVec2 At(double x, double y) => new FVec2(F(x), F(y));

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(Math.Pow(D(a.X) - D(b.X), 2) + Math.Pow(D(a.Y) - D(b.Y), 2));

        private sealed class World
        {
            private readonly CommandQueue _queue = new CommandQueue();
            private int _sequence;

            /// <param name="house">Maison de test (8 m × 6 m, 3 fenêtres) posée en (200, 200), orientation 0, si vrai.</param>
            public World(bool house = false, int capacity = 32)
            {
                var map = new TacticalMap(512, 512);
                map.Grounds.Fill(GroundType.Grass);
                if (house)
                {
                    Buildings = new BuildingLayer(BuildingDefinition.Load(Reader, PropDataTests.Buildings, "buildings.json"), 2);
                    House = Buildings.Add(0, At(200, 200), Fix.Zero); // x 200..207, y 200..205
                }
                Movement = MovementRules.Load(Reader, RepoFile("data", "base", "units", "movement.json"), "movement.json",
                    RepoFile("data", "base", "units", "roles.json"), "roles.json");
                Soldiers = new Soldiers(capacity);
                var layers = new DerivedLayers(map, null, Buildings);
                Move = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), Movement);
                Grid = new NavGrid(map, layers, Array.Empty<byte>(), Movement);
                Nav = new Navigator(Soldiers, Move, Grid,
                    NavigationRules.Load(Reader, RepoFile("data", "base", "units", "navigation.json"), "navigation.json"));
                Form = new Formations(Soldiers, Move, Grid, Movement,
                    FormationRules.Load(Reader, RepoFile("data", "base", "units", "formations.json"), "formations.json"), 8);
                Orders = new Orders(Soldiers, Move, Nav, Form, Grid, Buildings, Rules());
            }

            public BuildingLayer? Buildings { get; }

            public int House { get; } = -1;

            public MovementRules Movement { get; }

            public Soldiers Soldiers { get; }

            public SoldierMovement Move { get; }

            public NavGrid Grid { get; }

            public Navigator Nav { get; }

            public Formations Form { get; }

            public Orders Orders { get; }

            public long Tick { get; private set; }

            public int Add(double x, double y, string role = "role.rifleman") =>
                Soldiers.Add(1, 0, Movement.RoleIndexOf(role), At(x, y), Fix.Zero, 100);

            public int Uid(int soldier) => Soldiers.UidOf(soldier);

            public int[] Squad(double x, double y, int members)
            {
                var ids = new int[members + 1];
                ids[0] = Add(x, y, "role.squad_leader");
                for (int k = 1; k <= members; k++)
                {
                    ids[k] = Add(x - k, y);
                }
                Form.Create(ids, FormationKind.Line);
                return ids;
            }

            /// <summary>Donne l'ordre comme le ferait l'interface : commande horodatée au prochain tick joué.</summary>
            public void Issue(Order order) => _queue.Enqueue(order.ToCommand(Tick, 0, _sequence++));

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Orders.Apply(_queue.TakeTick(Tick));
                    Nav.Step();
                    Form.Step();
                    Orders.Step();
                    Move.Step();
                    Tick++;
                }
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Soldiers.WriteHash(h);
                Move.WriteHash(h);
                Nav.WriteHash(h);
                Form.WriteHash(h);
                Orders.WriteHash(h);
                return h.Digest();
            }
        }

        [Test]
        public void Rules_ValeursLues()
        {
            OrderRules rules = Rules();
            Assert.That(rules.QueueCapacity, Is.GreaterThanOrEqualTo(1));
            Assert.That(rules.FollowDistance, Is.GreaterThan(Fix.Zero));
            Assert.That(rules.FollowRepath, Is.GreaterThan(Fix.Zero));
            Assert.That(rules.GarrisonEntranceRadius, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Rules_CleAbsente_Refusee()
        {
            string text = RepoFile("data", "base", "units", "orders.json").Replace("\"queue_capacity\": 8,", "");
            Assert.Throws<JsonDataException>(() => OrderRules.Load(Reader, text, "orders.json"));
        }

        private static IEnumerable<Order> AllKinds()
        {
            yield return Order.Move(7, At(10.25, 20.5), false);
            yield return Order.MoveFast(7, At(10.25, 20.5), true);
            yield return Order.Sneak(7, At(1, 2), false);
            yield return Order.Hold(7, true);
            yield return Order.Face(7, Fix.HalfPi, false);
            yield return Order.Garrison(7, 3, true);
            yield return Order.Retreat(7, At(5, 6));
            yield return Order.Follow(7, 9, false);
        }

        [Test]
        public void Commande_HuitVerbes_AllerRetourParLeReplay()
        {
            var replay = new Replay(new ReplayHeader(1, 0, 0, 100));
            int seq = 0;
            var orders = new List<Order>(AllKinds());
            foreach (Order o in orders)
            {
                replay.Commands.Add(o.ToCommand(5, 1, seq++));
            }
            var bytes = new MemoryStream();
            replay.Write(bytes);
            bytes.Position = 0;
            Replay back = Replay.Read(bytes);
            Assert.That(back.Commands.Count, Is.EqualTo(8));
            var kinds = new HashSet<OrderKind>();
            for (int i = 0; i < orders.Count; i++)
            {
                Assert.That(Order.TryFrom(back.Commands[i], out Order decoded), Is.True, orders[i].Kind.ToString());
                Assert.That(decoded, Is.EqualTo(orders[i]), orders[i].Kind.ToString());
                kinds.Add(decoded.Kind);
            }
            Assert.That(kinds.Count, Is.EqualTo(8), "huit verbes distincts");
            Assert.That(orders[6].Queued, Is.False, "Retreat n'est jamais mis en file");
        }

        [Test]
        public void Commande_EtrangereOuMalFormee_NonDecodee()
        {
            Command move = Order.Move(7, At(1, 1), false).ToCommand(0, 0, 0);
            Assert.That(Order.TryFrom(new Command(0, 0, 0, 1, move.A, move.B, move.C, 0), out _), Is.False, "autre type");
            Assert.That(Order.TryFrom(new Command(0, 0, 0, move.Type, move.A, move.B, move.C, 1), out _), Is.False, "D non nul");
            Assert.That(Order.TryFrom(new Command(0, 0, 0, move.Type, move.A | (4L << 32), move.B, move.C, 0), out _), Is.False,
                "drapeau inconnu");
        }

        [Test]
        public void Ordre_AppliqueAuTickSuivant()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            w.Issue(Order.Move(w.Uid(s), At(120.5, 100.5), false));
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.None), "rien avant le tick");
            Assert.That(w.Nav.StatusOf(s), Is.EqualTo(PathStatus.None));
            w.Run(1);
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.Move), "appliqué au tick suivant");
            Assert.That(w.Nav.StatusOf(s), Is.Not.EqualTo(PathStatus.None));
        }

        [TestCase(OrderKind.Move, Posture.Standing, Gait.Walk)]
        [TestCase(OrderKind.MoveFast, Posture.Standing, Gait.Run)]
        [TestCase(OrderKind.Sneak, Posture.Crouched, Gait.Walk)]
        public void Deplacement_PostureAllureEtArrivee(OrderKind kind, Posture posture, Gait gait)
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            FVec2 goal = At(130.5, 110.5);
            int uid = w.Uid(s);
            w.Issue(kind == OrderKind.Move ? Order.Move(uid, goal, false)
                : kind == OrderKind.MoveFast ? Order.MoveFast(uid, goal, false) : Order.Sneak(uid, goal, false));
            w.Run(10);
            Assert.That(w.Soldiers.PostureOf(s), Is.EqualTo(posture));
            Assert.That(w.Move.GaitOf(s), Is.EqualTo(gait));
            w.Run(1500);
            Assert.That(Distance(w.Soldiers.PositionOf(s), goal), Is.LessThan(0.05), "arrivé");
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.None), "ordre terminé à l'arrivée");
        }

        [Test]
        public void Hold_ArreteSurPlace()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            w.Issue(Order.Move(w.Uid(s), At(160.5, 100.5), false));
            w.Run(100);
            w.Issue(Order.Hold(w.Uid(s), false));
            w.Run(5);
            FVec2 held = w.Soldiers.PositionOf(s);
            w.Run(100);
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(held), "ne bouge plus");
            Assert.That(D(held.X), Is.LessThan(150), "arrêté en route");
        }

        [Test]
        public void Face_TourneSansBouger()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            w.Issue(Order.Face(w.Uid(s), Fix.Pi, false));
            w.Run(3);
            Assert.That(w.Soldiers.FacingOf(s), Is.EqualTo(Fix.Pi));
            Assert.That(w.Soldiers.PositionOf(s), Is.EqualTo(At(100.5, 100.5)));
        }

        [Test]
        public void FileMaj_PointsVisitesDansLOrdre()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            int uid = w.Uid(s);
            FVec2[] points = { At(110.5, 100.5), At(110.5, 115.5), At(95.5, 115.5) };
            w.Issue(Order.Move(uid, points[0], false));
            w.Issue(Order.Move(uid, points[1], true));
            w.Issue(Order.MoveFast(uid, points[2], true));
            w.Run(1);
            Assert.That(w.Orders.QueuedCountOf(s), Is.EqualTo(2));
            var reached = new int[] { -1, -1, -1 };
            for (int t = 0; t < 1500; t++)
            {
                w.Run(1);
                for (int k = 0; k < 3; k++)
                {
                    if (reached[k] < 0 && Distance(w.Soldiers.PositionOf(s), points[k]) < 0.1)
                    {
                        reached[k] = t;
                    }
                }
            }
            Assert.That(reached, Has.None.EqualTo(-1), "les trois points atteints");
            Assert.That(reached[0], Is.LessThan(reached[1]));
            Assert.That(reached[1], Is.LessThan(reached[2]));
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void SansMaj_RemplaceOrdreEtFile()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            int uid = w.Uid(s);
            w.Issue(Order.Move(uid, At(150.5, 100.5), false));
            w.Issue(Order.Move(uid, At(150.5, 150.5), true));
            w.Run(20);
            w.Issue(Order.Move(uid, At(100.5, 90.5), false));
            w.Run(1);
            Assert.That(w.Orders.QueuedCountOf(s), Is.EqualTo(0), "file vidée");
            w.Run(600);
            Assert.That(Distance(w.Soldiers.PositionOf(s), At(100.5, 90.5)), Is.LessThan(0.05));
        }

        [Test]
        public void FilePleine_OrdreRefuse()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            int uid = w.Uid(s);
            int capacity = Rules().QueueCapacity;
            w.Issue(Order.Move(uid, At(200.5, 100.5), false));
            for (int k = 0; k <= capacity; k++)
            {
                w.Issue(Order.Move(uid, At(110.5 + k, 120.5), true));
            }
            w.Run(1);
            Assert.That(w.Orders.QueuedCountOf(s), Is.EqualTo(capacity));
            Assert.That(w.Orders.RejectedCount, Is.EqualTo(1));
        }

        [Test]
        public void CibleInconnueOuMorte_Refusee()
        {
            var w = new World();
            int s = w.Add(100.5, 100.5);
            w.Soldiers.ApplyDamage(s, 1000);
            w.Issue(Order.Move(w.Uid(s), At(120.5, 100.5), false));
            w.Issue(Order.Move(999, At(120.5, 100.5), false));
            w.Issue(Order.Move(w.Uid(s), At(-5, 100.5), false));
            w.Run(1);
            Assert.That(w.Orders.RejectedCount, Is.EqualTo(3));
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void Escouade_OrdreAUnMembre_DeplaceToutLeGroupe()
        {
            var w = new World();
            int[] squad = w.Squad(100.5, 100.5, 3);
            FVec2 goal = At(140.5, 120.5);
            w.Issue(Order.Sneak(w.Uid(squad[2]), goal, false));
            w.Run(1);
            foreach (int s in squad)
            {
                Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.Sneak), "l'ordre vaut pour l'escouade");
                Assert.That(w.Soldiers.PostureOf(s), Is.EqualTo(Posture.Crouched), "toute l'escouade accroupie");
            }
            w.Run(2500);
            Assert.That(Distance(w.Soldiers.PositionOf(squad[0]), goal), Is.LessThan(0.05), "le chef arrive");
            foreach (int s in squad)
            {
                Assert.That(Distance(w.Soldiers.PositionOf(s), goal), Is.LessThan(12), "membre dans la cohésion");
            }
        }

        [Test]
        public void Escouade_ChefTueEnRoute_LeSuivantReprendLOrdre()
        {
            var w = new World();
            int[] squad = w.Squad(100.5, 100.5, 3);
            FVec2 goal = At(150.5, 100.5);
            w.Issue(Order.Move(w.Uid(squad[0]), goal, false));
            w.Run(200);
            w.Soldiers.ApplyDamage(squad[0], 1000);
            w.Run(2500);
            Assert.That(w.Form.LeaderOf(w.Form.FormationOf(squad[1])), Is.EqualTo(squad[1]));
            Assert.That(Distance(w.Soldiers.PositionOf(squad[1]), goal), Is.LessThan(0.05), "le nouveau chef arrive");
            Assert.That(w.Orders.CurrentOrderOf(squad[1]), Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void Garrison_EscouadeAuxFenetres_PuisSortie()
        {
            var w = new World(house: true);
            int[] squad = w.Squad(170.5, 190.5, 2);
            w.Issue(Order.Garrison(w.Uid(squad[1]), w.House, false));
            w.Run(1500);
            var windows = new HashSet<FVec2> { At(202, 200), At(206, 200), At(204, 206) };
            var used = new HashSet<FVec2>();
            foreach (int s in squad)
            {
                Assert.That(w.Orders.GarrisonOf(s), Is.EqualTo(w.House), "en garnison");
                Assert.That(windows, Does.Contain(w.Soldiers.PositionOf(s)), "posté à une fenêtre");
                used.Add(w.Soldiers.PositionOf(s));
            }
            Assert.That(used.Count, Is.EqualTo(3), "une fenêtre chacun");
            Assert.That(w.Orders.CurrentOrderOf(squad[0]), Is.EqualTo(OrderKind.None));
            FVec2 posted = w.Soldiers.PositionOf(squad[1]);
            w.Run(50);
            Assert.That(w.Soldiers.PositionOf(squad[1]), Is.EqualTo(posted), "reste à sa fenêtre");
            foreach (int s in squad)
            {
                Assert.That(w.Move.HasDestination(s), Is.False, "immobile en garnison, malgré la formation");
            }
            FVec2 goal = At(170.5, 170.5);
            w.Issue(Order.Move(w.Uid(squad[0]), goal, false));
            w.Run(2000);
            foreach (int s in squad)
            {
                Assert.That(w.Orders.GarrisonOf(s), Is.EqualTo(-1), "sorti");
            }
            Assert.That(Distance(w.Soldiers.PositionOf(squad[0]), goal), Is.LessThan(0.05));
        }

        [Test]
        public void Garrison_PlusDeSoldatsQueDeFenetres_LesAutresRestentDehors()
        {
            var w = new World(house: true);
            int[] squad = w.Squad(170.5, 190.5, 4);
            w.Issue(Order.Garrison(w.Uid(squad[0]), w.House, false));
            w.Run(1500);
            int inside = 0;
            foreach (int s in squad)
            {
                inside += w.Orders.GarrisonOf(s) == w.House ? 1 : 0;
            }
            Assert.That(inside, Is.EqualTo(w.Buildings!.UsableWindowCountOf(w.House)));
        }

        [Test]
        public void Retreat_IgnoreMajVideLaFileEtCourt()
        {
            var w = new World(house: true);
            int s = w.Add(170.5, 190.5);
            int uid = w.Uid(s);
            w.Issue(Order.Garrison(uid, w.House, false));
            w.Run(1000);
            Assert.That(w.Orders.GarrisonOf(s), Is.EqualTo(w.House));
            FVec2 rally = At(150.5, 150.5);
            w.Issue(Order.Retreat(uid, rally));
            w.Run(1);
            Assert.That(w.Orders.GarrisonOf(s), Is.EqualTo(-1), "sort du bâtiment");
            w.Issue(Order.Move(uid, At(300.5, 300.5), false));
            w.Issue(Order.Move(uid, At(310.5, 300.5), true));
            w.Run(20);
            Assert.That(w.Orders.QueuedCountOf(s), Is.EqualTo(1));
            Command shifted = new Command(w.Tick, 0, 999, Order.Retreat(uid, rally).ToCommand(0, 0, 0).Type,
                Order.Retreat(uid, rally).ToCommand(0, 0, 0).A | (1L << 32), rally.X.Raw, rally.Y.Raw, 0);
            Assert.That(Order.TryFrom(shifted, out _), Is.False, "Retreat avec Maj : mal formé");
            w.Issue(Order.Retreat(uid, rally));
            w.Run(1);
            Assert.That(w.Orders.CurrentOrderOf(s), Is.EqualTo(OrderKind.Retreat));
            Assert.That(w.Orders.QueuedCountOf(s), Is.EqualTo(0), "file vidée");
            w.Run(20);
            Assert.That(w.Move.GaitOf(s), Is.EqualTo(Gait.Run));
            w.Run(1500);
            Assert.That(Distance(w.Soldiers.PositionOf(s), rally), Is.LessThan(0.05));
        }

        [Test]
        public void Follow_RestePresDeLaCibleQuiSeDeplace()
        {
            var w = new World();
            int leader = w.Add(100.5, 100.5);
            int follower = w.Add(95.5, 95.5);
            w.Issue(Order.Follow(w.Uid(follower), w.Uid(leader), false));
            w.Issue(Order.Move(w.Uid(leader), At(140.5, 130.5), false));
            w.Run(2000);
            double limit = D(Rules().FollowDistance) + 1;
            Assert.That(Distance(w.Soldiers.PositionOf(follower), w.Soldiers.PositionOf(leader)), Is.LessThan(limit));
            Assert.That(w.Orders.CurrentOrderOf(follower), Is.EqualTo(OrderKind.Follow), "suit jusqu'à nouvel ordre");
        }

        private static World Scenario()
        {
            var w = new World(house: true);
            int[] a = w.Squad(150.5, 150.5, 3);
            int[] b = w.Squad(150.5, 250.5, 3);
            int lone = w.Add(300.5, 300.5);
            w.Issue(Order.Garrison(w.Uid(a[0]), w.House, false));
            w.Issue(Order.MoveFast(w.Uid(b[0]), At(250.5, 250.5), false));
            w.Issue(Order.Move(w.Uid(b[0]), At(250.5, 150.5), true));
            w.Issue(Order.Follow(w.Uid(lone), w.Uid(b[1]), false));
            return w;
        }

        [Test]
        public void Hash_IdentiqueSurDeuxExecutions()
        {
            World w1 = Scenario(), w2 = Scenario();
            for (int k = 0; k < 20; k++)
            {
                w1.Run(50);
                w2.Run(50);
                Assert.That(w1.Hash(), Is.EqualTo(w2.Hash()), $"tick {w1.Tick}");
            }
        }

        [Test]
        public void Snapshot_OrdresRelus_MemeHash()
        {
            World w = Scenario();
            w.Run(300);
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            w.Orders.Save(writer);
            writer.Complete();
            stream.Position = 0;
            World fresh = Scenario();
            var reader = new SnapshotReader(stream);
            fresh.Orders.Load(reader);
            reader.ReadEnd();
            var h1 = new StateHasher();
            var h2 = new StateHasher();
            w.Orders.WriteHash(h1);
            fresh.Orders.WriteHash(h2);
            Assert.That(h2.Digest(), Is.EqualTo(h1.Digest()));
        }

        [Test]
        public void ApplyEtStep_ZeroAllocation()
        {
            World w = Scenario();
            w.Run(100);
            w.Issue(Order.Move(w.Uid(0), At(120.5, 120.5), false));
            w.Issue(Order.Hold(w.Uid(4), true));
            w.Run(1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Issue(Order.Face(w.Uid(8), Fix.Pi, false));
            w.Issue(Order.Move(w.Uid(4), At(220.5, 120.5), true));
            w.Run(100);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.EqualTo(0));
        }
    }
}
