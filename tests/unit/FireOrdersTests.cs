// T-S6-06 : tests d'acceptation des ordres avancés, écrits depuis la roadmap (S6) avant le code : arcs de tir, tir de suppression
// au sol, embuscade (ne tire qu'à distance X ou après détection), garnison, ordres de couverture. Tests du sprint concernés : un
// replay d'une session avec ces ordres est identique bit à bit (snapshot rechargé en cours de route compris).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Infantry;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class FireOrdersTests
    {
        private const string Kar = "weapon.ger.kar98k";

        // Maison de la carte de test : rectangle infranchissable de 6 × 4 cellules en (250, 250).
        private static readonly int[] Houses = { 250, 250, 6, 4 };

        private static string Text => NavigationTests.RepoFile("data", "base", "units", "fire_orders.json");

        internal static FireOrderRules Rules(string? text = null) =>
            FireOrderRules.Load(new StrictJsonReader(), text ?? Text, "fire_orders.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        [Test]
        public void Rules_FromData_ValuesAndRefusals()
        {
            FireOrderRules r = Rules();
            Assert.That(r.MinArcDegrees, Is.EqualTo(5));
            Assert.That(r.MaxArcDegrees, Is.EqualTo(90));
            Assert.That(r.MinAmbushRange, Is.EqualTo((Fix)10));
            Assert.That(r.MaxAmbushRange, Is.EqualTo((Fix)400));
            Assert.That(r.GarrisonCover, Is.EqualTo(CoverLevel.Heavy));
            Assert.That(r.TakeCoverSearch, Is.EqualTo((Fix)25));
            Assert.That(r.DefaultArcDegrees, Is.EqualTo(30));
            Assert.That(r.DefaultAmbushRange, Is.EqualTo((Fix)50));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"default_arc_half_angle_deg\": 30", "\"default_arc_half_angle_deg\": 120")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"garrison_cover\": 2,", "\"garrison_cover\": 2, \"x\": 1,")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"garrison_cover\": 2", "\"garrison_cover\": 3")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("{\"min\": 5, \"max\": 90}", "{\"min\": 50, \"max\": 20}")));
        }

        [Test]
        public void Commands_RoundTripAndClamp()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            Command arc = FireOrders.Arc(0, 0, 0, w.Uid(a), Cell(140, 100), 200);
            Assert.That(arc.Type, Is.EqualTo(FireOrders.ArcType));
            w.Tick(arc);
            Assert.That(w.Orders.ArcDegreesOf(a), Is.EqualTo(90), "demi-angle ramené dans les bornes des données");
            Assert.That(w.Orders.ArcPointOf(a), Is.EqualTo(Cell(140, 100)));
            w.Tick(FireOrders.Ambush(w.Sim.CurrentTick, 0, 1, w.Uid(a), (Fix)2));
            Assert.That(w.Orders.AmbushRangeOf(a), Is.EqualTo((Fix)10), "distance d'embuscade ramenée dans les bornes");
            w.Tick(FireOrders.ClearArc(w.Sim.CurrentTick, 0, 2, w.Uid(a)), FireOrders.ClearAmbush(w.Sim.CurrentTick, 0, 3, w.Uid(a)));
            Assert.That(w.Orders.ArcDegreesOf(a), Is.Zero);
            Assert.That(w.Orders.AmbushRangeOf(a), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void Arc_TargetsOnlyInsideArc()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Add(Cell(100, 140), 1, FireMode.HoldFire); // au nord
            w.Tick(FireOrders.Arc(0, 0, 0, w.Uid(a), Cell(140, 100), 30)); // arc vers l'est
            w.Run(300);
            Assert.That(w.Sim.Fire!.ShotsOf(a), Is.Zero, "ennemi hors de l'arc : pas de tir");
            w.Tick(FireOrders.Arc(w.Sim.CurrentTick, 0, 1, w.Uid(a), Cell(100, 180), 30)); // arc vers le nord
            w.Run(300);
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.GreaterThan(0), "ennemi dans l'arc : tir");
        }

        [Test]
        public void GroundFire_SuppressesPointWithoutTarget_UntilStopped()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, FireMode.HoldFire);
            int b = w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(FireOrders.GroundFire(0, 0, 0, w.Uid(a), Cell(140, 100)));
            Assert.That(w.Orders.GroundPointOf(a, out FVec2 point), Is.True);
            Assert.That(point, Is.EqualTo(Cell(140, 100)));
            w.Run(200);
            Assert.That(w.Sim.Fire!.ShotsOf(a), Is.GreaterThan(0), "tire sur le point (mode « ne pas tirer » passé outre)");
            Assert.That(w.Sim.Fire.HitsOf(a), Is.Zero, "tir au sol : aucun coup au but");
            Assert.That(w.Sim.Fire.TargetOf(a), Is.EqualTo(-1), "aucune cible");
            Assert.That(w.Sim.Fire.Morale!.SuppressionOf(b), Is.GreaterThan(Fix.Zero), "l'ennemi près du point est supprimé");
            w.Tick(FireOrders.StopGroundFire(w.Sim.CurrentTick, 0, 1, w.Uid(a)));
            int shots = w.Sim.Fire.ShotsOf(a);
            w.Run(200);
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.EqualTo(shots), "arrêté : plus de tir");
            w.Tick(FireOrders.GroundFire(w.Sim.CurrentTick, 0, 2, w.Uid(a), Cell(100, 2100)));
            w.Run(200);
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.EqualTo(shots), "point hors de portée de l'arme : pas de tir");
        }

        [Test]
        public void Ambush_HoldsFireUntilRange()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Sim.Visibility!.SetConcealment(a, Fix.FromRatio(1, 10000)); // caché : l'ennemi ne le repère pas
            int b = w.Add(Cell(160, 100), 1, FireMode.HoldFire);
            w.Tick(FireOrders.Ambush(0, 0, 0, w.Uid(a), (Fix)30));
            w.Run(300);
            Assert.That(w.Sim.Visibility.IsVisibleTo(0, b), Is.True, "l'ennemi est vu");
            Assert.That(w.Sim.Fire!.ShotsOf(a), Is.Zero, "embuscade : pas de tir au-delà de la distance");
            Assert.That(w.Orders.IsAmbushSprung(a), Is.False);
            w.Tick(InfantryCommands.Move(w.Sim.CurrentTick, 1, 0, w.Uid(b), Cell(120, 100), Gait.Walk));
            w.Run(1000);
            Assert.That(D((w.Sim.Soldiers.PositionOf(b) - w.Sim.Soldiers.PositionOf(a)).Length), Is.LessThan(30), "l'ennemi s'approche");
            Assert.That(w.Orders.IsAmbushSprung(a), Is.True, "l'ennemi entre dans la distance");
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.GreaterThan(0), "embuscade déclenchée : tir");
        }

        [Test]
        public void Ambush_SprungWhenDetected_WholeSquad()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int mate = w.Add(Cell(60, 500), 0); // même escouade, à plus de 400 m de l'ennemi : jamais repéré
            w.Sim.Visibility!.SetConcealment(mate, Fix.FromRatio(1, 10000));
            w.Add(Cell(160, 100), 1, FireMode.HoldFire);
            w.Tick(FireOrders.Ambush(0, 0, 0, w.Uid(a), (Fix)10), FireOrders.Ambush(0, 0, 1, w.Uid(mate), (Fix)10));
            w.Run(400);
            Assert.That(w.Sim.Visibility.IsVisibleTo(1, a), Is.True, "l'ennemi repère le soldat");
            Assert.That(w.Orders.IsAmbushSprung(a), Is.True, "repéré : embuscade déclenchée");
            Assert.That(w.Orders.IsAmbushSprung(mate), Is.True, "toute l'escouade ouvre le feu");
            Assert.That(w.Sim.Fire!.ShotsOf(a), Is.GreaterThan(0));
        }

        [Test]
        public void Garrison_GivesCoverAgainstEveryShooter()
        {
            var w = new World();
            int a = w.Add(Cell(245, 252), 0);
            Assert.That(w.Orders.CoverOf(a, CoverLevel.None), Is.EqualTo(CoverLevel.None));
            w.Tick(InfantryCommands.Garrison(0, 0, 0, w.Uid(a), 0));
            w.Run(400);
            Assert.That(w.Sim.Orders!.IsGarrisoned(a), Is.True);
            Assert.That(w.Orders.CoverOf(a, CoverLevel.None), Is.EqualTo(CoverLevel.Heavy), "en garnison : couverture des données");
            Assert.That(w.Orders.CoverOf(a, CoverLevel.Light), Is.EqualTo(CoverLevel.Heavy));
        }

        [Test]
        public void Garrison_LowersEnemyHitChance()
        {
            Fix open = HitChanceOnGarrisonSpot(garrison: false), held = HitChanceOnGarrisonSpot(garrison: true);
            CombatRules combat = FireControlTests.Rules();
            Assert.That(D(held), Is.EqualTo(D(open) * D(combat.CoverFactor(CoverLevel.Heavy))).Within(0.02));
        }

        [Test]
        public void TakeCover_MovesCrouchedToNearestFreeCoverPoint()
        {
            var w = new World();
            w.Cover.AddTerrain(Cell(110, 100), Fix.Zero, CoverLevel.Light);
            w.Cover.AddTerrain(Cell(113, 100), Fix.Zero, CoverLevel.Heavy);
            w.Cover.AddTerrain(Cell(200, 200), Fix.Zero, CoverLevel.Heavy); // hors du rayon de recherche
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(100, 104), 0);
            int c = w.Add(Cell(100, 108), 0);
            w.Tick(FireOrders.TakeCover(0, 0, 0, w.Uid(a), Cell(111, 100)), FireOrders.TakeCover(0, 0, 1, w.Uid(b), Cell(111, 100)),
                FireOrders.TakeCover(0, 0, 2, w.Uid(c), Cell(111, 100)));
            Assert.That(w.Orders.CoverPointOf(a), Is.EqualTo(0), "le plus proche du point visé");
            Assert.That(w.Orders.CoverPointOf(b), Is.EqualTo(1), "point déjà pris : le suivant");
            Assert.That(w.Orders.CoverPointOf(c), Is.EqualTo(-1), "aucun point libre dans le rayon : ordre refusé");
            Assert.That(w.Sim.Soldiers.PostureOf(a), Is.EqualTo(Posture.Crouched), "accroupi");
            w.Run(400);
            Assert.That(D((w.Sim.Soldiers.PositionOf(a) - w.Cover.PositionOf(0)).Length), Is.LessThan(0.5));
            Assert.That(D((w.Sim.Soldiers.PositionOf(b) - w.Cover.PositionOf(1)).Length), Is.LessThan(0.5));
            Assert.That(w.Sim.Soldiers.PositionOf(c), Is.EqualTo(Cell(100, 108)), "reste sur place");
        }

        [Test]
        public void Replay_WithAdvancedOrders_IsBitIdentical_SnapshotIncluded()
        {
            ulong first = Session(reloadAt: -1), second = Session(reloadAt: -1), reloaded = Session(reloadAt: 150);
            Assert.That(second, Is.EqualTo(first), "même graine, mêmes commandes : même hash");
            Assert.That(reloaded, Is.EqualTo(first), "snapshot rechargé en cours de route : même hash");
            Assert.That(Session(reloadAt: -1, orders: false), Is.Not.EqualTo(first), "les ordres changent la partie");
        }

        [Test]
        public void OrderBar_AdvancedOrders_EnabledWithHotkeys()
        {
            var expected = new[]
            {
                (OrderAction.FireArc, "V", true), (OrderAction.GroundFire, "T", true), (OrderAction.Ambush, "Y", false),
                (OrderAction.TakeCover, "B", true),
            };
            foreach ((OrderAction action, string hotkey, bool cursor) in expected)
            {
                int k = 0;
                while (k < OrderBar.Count && OrderBar.At(k).Action != action)
                {
                    k++;
                }
                Assert.That(k, Is.LessThan(OrderBar.Count), action.ToString());
                OrderButton b = OrderBar.At(k);
                Assert.That(b.Enabled, Is.True, action.ToString());
                Assert.That(b.Group, Is.EqualTo(OrderGroup.FireArc));
                Assert.That(b.Hotkey, Is.EqualTo(hotkey));
                Assert.That(b.NeedsCursor, Is.EqualTo(cursor), action.ToString());
            }
        }

        [Test]
        public void Hash_WithoutAnyOrder_SameAsWithoutRules()
        {
            var with = new World();
            var without = new World(fireOrders: false);
            foreach (World w in new[] { with, without })
            {
                w.Add(Cell(100, 100), 0);
                w.Add(Cell(140, 100), 1);
                w.Run(100);
            }
            Assert.That(with.Sim.Hash(), Is.EqualTo(without.Sim.Hash()), "aucun ordre avancé : hash inchangé (golden et replays)");
        }

        private static Fix HitChanceOnGarrisonSpot(bool garrison)
        {
            var w = new World(directControl: true);
            int a = w.Add(Cell(245, 252), 0, FireMode.HoldFire);
            if (garrison)
            {
                w.Tick(InfantryCommands.Garrison(0, 0, 0, w.Uid(a), 0));
                w.Run(400);
                Assert.That(w.Sim.Orders!.IsGarrisoned(a), Is.True);
            }
            else
            {
                w.Tick(InfantryCommands.Move(0, 0, 0, w.Uid(a), w.Sim.Orders!.GarrisonSpot(0, 0), Gait.Walk));
                w.Run(400);
                w.Sim.Soldiers.SetPosture(a, Posture.Crouched);
            }
            FVec2 spot = w.Sim.Soldiers.PositionOf(a);
            int s = w.Add(spot - new FVec2((Fix)40, Fix.Zero), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(w.Sim.CurrentTick, 0, 0, w.Uid(s)));
            for (int t = 0; t < 200; t++)
            {
                w.Tick(new DirectInput(w.Uid(s), 0, 0, 0, 0, DirectButtons.Aim, Posture.Standing).ToCommand(w.Sim.CurrentTick, 0, 9));
            }
            DirectAim aim = w.Sim.Fire!.ReadDirectAim(s, (Fix)100);
            Assert.That(aim.Target, Is.EqualTo(a));
            return aim.HitChance;
        }

        private static ulong Session(long reloadAt, bool orders = true)
        {
            var w = new World();
            w.Cover.AddTerrain(Cell(110, 100), Fix.Zero, CoverLevel.Heavy);
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(100, 104), 0);
            int e = w.Add(Cell(150, 100), 1);
            var commands = new[]
            {
                FireOrders.Arc(0, 0, 0, w.Uid(a), Cell(150, 120), 20),
                FireOrders.GroundFire(0, 0, 1, w.Uid(b), Cell(150, 100)),
                FireOrders.Ambush(0, 1, 2, w.Uid(e), (Fix)30),
                FireOrders.TakeCover(40, 0, 3, w.Uid(a), Cell(111, 100)),
                FireOrders.StopGroundFire(200, 0, 4, w.Uid(b)),
            };
            for (long t = 0; t < 300; t++)
            {
                if (t == reloadAt)
                {
                    using var stream = new MemoryStream();
                    w.Sim.Save(stream);
                    stream.Position = 0;
                    w.Sim.Load(stream);
                }
                int count = 0;
                var due = new Command[commands.Length];
                foreach (Command c in commands)
                {
                    if (orders && c.Tick == t)
                    {
                        due[count++] = c;
                    }
                }
                w.Sim.Tick(due.AsSpan(0, count));
            }
            return w.Sim.Hash();
        }

        private sealed class World
        {
            public World(bool fireOrders = true, bool directControl = false)
            {
                Map = NavigationTests.Grass();
                NavigationTests.Wall(Map, Houses[0], Houses[1], Houses[0] + Houses[2] - 1, Houses[1] + Houses[3] - 1);
                Weapons = FireControlTests.Weapons();
                CombatRules combat = FireControlTests.Rules();
                Cover = new CoverPoints(combat, Map.Width, Map.Height, 16);
                Sim = new InfantrySimulation(Map, new DerivedLayers(Map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), houses: Houses, visibility: VisibilityTests.Rules(), combat: combat, weapons: Weapons,
                    seed: 9, cover: Cover, morale: MoraleTests.Rules(), directControl: directControl ? DirectControlTests.Rules() : null,
                    fireOrders: fireOrders ? Rules() : null);
            }

            public TacticalMap Map { get; }

            public InfantrySimulation Sim { get; }

            public CoverPoints Cover { get; }

            public FireOrders Orders => Sim.Fire!.Orders!;

            public DataRegistry<WeaponDefinition> Weapons { get; }

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);

            public int Add(FVec2 at, int side, FireMode mode = FireMode.FireAtWill)
            {
                int i = Sim.Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Sim.Visibility!.SetSide(i, side);
                Sim.Fire!.SetWeapon(i, Weapons.IndexOf(Kar));
                Sim.Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }

            public void Tick(params Command[] commands) => Sim.Tick(commands);

            public void Run(long ticks)
            {
                for (long t = 0; t < ticks; t++)
                {
                    Sim.Tick(ReadOnlySpan<Command>.Empty);
                }
            }
        }
    }
}
