// T-S6-01 : tests d'acceptation du contrôle direct, écrits depuis la roadmap (S6) avant le code. Commande DirectInput à 20 Hz :
// vecteur de déplacement, angles de visée quantifiés en point fixe, tir, rechargement, posture. L'IA subordonnée se met en
// retrait pour l'unité contrôlée (garde ses réflexes : se coucher sous le feu si elle n'est pas en train de viser) et reprend ses
// ordres au relâchement. Tests du sprint concernés : latence d'entrée (la commande du tick t agit dans le tick t), replay d'une
// session avec contrôle direct identique bit à bit, unité contrôlée qui meurt sans plantage. Piège : deux unités contrôlées en
// même temps (interdit : une par joueur, une unité tenue par un autre joueur est refusée).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class DirectControlTests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const int East = 0, North = 16384, West = 32768;

        private static string Text => NavigationTests.RepoFile("data", "base", "units", "direct_control.json");

        internal static DirectControlRules Rules(string? text = null) =>
            DirectControlRules.Load(new StrictJsonReader(), text ?? Text, "direct_control.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        [Test]
        public void Rules_FromData_ConeAndRefusals()
        {
            DirectControlRules r = Rules();
            Assert.That(r.AimConeDegrees, Is.EqualTo((Fix)5));
            Assert.That(D(r.AimConeCos), Is.EqualTo(Math.Cos(5 * Math.PI / 180)).Within(1e-4));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"aim_cone_deg\": 5,", "\"aim_cone_deg\": 5, \"x\": 1,")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"aim_cone_deg\": 5", "\"aim_cone_deg\": 90")));
        }

        [Test]
        public void Input_CommandRoundTripAndQuantizedAngles()
        {
            var input = new DirectInput(42, -512, 1024, North, -1000, DirectButtons.Fire | DirectButtons.Aim, Posture.Crouched);
            Command c = input.ToCommand(7, 1, 3);
            Assert.That(c.Type, Is.EqualTo(DirectInput.CommandType));
            Assert.That(DirectInput.TryParse(c, out DirectInput back), Is.True);
            Assert.That(back, Is.EqualTo(input));
            Assert.That(D(DirectInput.AngleToRadians(North)), Is.EqualTo(Math.PI / 2).Within(1e-6));
            Assert.That(DirectInput.WrapYaw(-1), Is.EqualTo(DirectInput.AngleUnitsPerTurn - 1), "lacet ramené dans un tour");
            Assert.That(DirectInput.ClampPitch(20000), Is.EqualTo(DirectInput.AngleUnitsPerTurn / 4), "site borné à ±90°");
            Command ok = new DirectInput(42, 0, 0, 0, 0, DirectButtons.None, Posture.Standing).ToCommand(0, 0, 0);
            Assert.That(DirectInput.TryParse(ok, out _), Is.True);
            Assert.That(DirectInput.TryParse(new Command(0, 0, 0, ok.Type, ok.A | (7L << 40), ok.B, ok.C, ok.D), out _), Is.False, "posture inconnue");
            Assert.That(DirectInput.TryParse(new Command(0, 0, 0, ok.Type, ok.A, 2000, ok.C, ok.D), out _), Is.False, "axe hors bornes");
            Assert.That(DirectInput.TryParse(new Command(0, 0, 0, DirectInput.CommandType, 42, 0, 0, 20000), out _), Is.False, "site hors bornes");
            Assert.That(DirectInput.TryParse(new Command(0, 0, 0, DirectInput.CommandType, 0, 0, 0, 0), out _), Is.False, "uid nul");
            Assert.That(DirectInput.TryParse(new Command(0, 0, 0, InfantryCommands.MoveType, 42, 0, 0, 0), out _), Is.False, "autre type");
        }

        [Test]
        public void Move_ControlledSoldierFollowsInputInSameTick_ThenResumesOrderOnRelease()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Tick(InfantryCommands.Move(0, 0, 0, w.Uid(a), Cell(160, 100), Gait.Walk), DirectControl.Take(0, 0, 1, w.Uid(a)));
            FVec2 start = w.Sim.Soldiers.PositionOf(a);
            Fix walk = w.Sim.Movement.SpeedOf(a, Gait.Walk);
            w.Tick(w.Input(a, 0, 1024, North));
            Assert.That(D(w.Sim.Soldiers.PositionOf(a).Y - start.Y), Is.EqualTo(D(walk)).Within(1e-6), "latence : agit dans le tick de la commande");
            for (int t = 0; t < 39; t++)
            {
                w.Tick(w.Input(a, 0, 1024, North));
            }
            FVec2 p = w.Sim.Soldiers.PositionOf(a);
            Assert.That(D(p.Y - start.Y), Is.EqualTo(40 * D(walk)).Within(1e-3), "suit le vecteur, pas l'ordre");
            Assert.That(D(p.X - start.X), Is.EqualTo(0).Within(1e-6));
            Assert.That(w.Sim.Orders!.CurrentOf(a), Is.EqualTo(OrderKind.Move), "ordre gardé pendant le contrôle");
            Assert.That(D(w.Sim.Soldiers.FacingOf(a)), Is.EqualTo(Math.PI / 2).Within(1e-4), "orienté selon le lacet");
            w.Tick(w.Input(a, 1024, 0, East, DirectButtons.Run));
            Assert.That(D(w.Sim.Soldiers.PositionOf(a).X - p.X), Is.EqualTo(D(w.Sim.Movement.SpeedOf(a, Gait.Run))).Within(1e-6), "course");
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.None, Posture.Crouched));
            Assert.That(w.Sim.Soldiers.PostureOf(a), Is.EqualTo(Posture.Crouched));
            w.Tick(DirectControl.Release(w.Sim.CurrentTick, 0, 0));
            Assert.That(w.Sim.Direct!.ControlledBy(0), Is.EqualTo(-1));
            w.Run(2000);
            Assert.That(D((w.Sim.Soldiers.PositionOf(a) - Cell(160, 100)).Length), Is.LessThan(0.01), "reprend son ordre");
        }

        [Test]
        public void Fire_OnlyWhenHeldAndInsideAimCone_AutomaticAgainAfterRelease()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            int c = w.Add(Cell(140, 106), 1, FireMode.HoldFire); // à 8,5° de l'axe : hors du cône de 5°
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            for (int t = 0; t < 300; t++)
            {
                w.Tick(w.Input(a, 0, 0, East));
            }
            Assert.That(w.Sim.Fire!.ShotsOf(a), Is.Zero, "contrôlé : ne tire pas sans la gâchette (mode FireAtWill)");
            for (int t = 0; t < 200; t++)
            {
                w.Tick(w.Input(a, 0, 0, East, DirectButtons.Fire | DirectButtons.Aim));
            }
            int shots = w.Sim.Fire.ShotsOf(a);
            Assert.That(shots, Is.GreaterThan(0), "tire sur l'ennemi dans l'axe");
            Assert.That(w.Sim.Fire.LastShotTargetOf(a), Is.EqualTo(b));
            for (int t = 0; t < 200; t++)
            {
                w.Tick(w.Input(a, 0, 0, West, DirectButtons.Fire));
            }
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.EqualTo(shots), "aucun ennemi dans le cône");
            w.Tick(DirectControl.Release(w.Sim.CurrentTick, 0, 0));
            w.Run(300);
            Assert.That(w.Sim.Fire.ShotsOf(a), Is.GreaterThan(shots), "relâché : l'IA reprend le tir à volonté");
            Assert.That(w.Sim.Fire.LastShotTargetOf(a), Is.EqualTo(c).Or.EqualTo(b));
        }

        [Test]
        public void Reload_OnRequest()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            WeaponDefinition kar = w.Weapons[w.Weapons.IndexOf(Kar)];
            for (int t = 0; t < 400 && w.Sim.Fire!.ShotsOf(a) == 0; t++)
            {
                w.Tick(w.Input(a, 0, 0, East, DirectButtons.Fire));
            }
            w.Tick(w.Input(a, 0, 0, East));
            Assert.That(w.Sim.Fire!.AmmoOf(a), Is.LessThan(kar.Magazine));
            w.Tick(w.Input(a, 0, 0, East, DirectButtons.Reload));
            Assert.That(w.Sim.Soldiers.StateOf(a), Is.EqualTo(SoldierState.Reloading));
            for (int t = 0; t < (int)Fix.Ceiling(kar.ReloadSeconds * (Fix)20) + 1; t++)
            {
                w.Tick(w.Input(a, 0, 0, East));
            }
            Assert.That(w.Sim.Fire.AmmoOf(a), Is.EqualTo(kar.Magazine));
        }

        [Test]
        public void Reflex_UnderFireGoesProneUnlessAiming()
        {
            foreach (int amount in new[] { 10, 60 }) // sous le feu, puis cloué
            {
                var w = new World();
                int a = w.Add(Cell(100, 100), 0);
                w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
                w.Sim.Fire!.Morale!.Suppress(a, (Fix)amount, w.Sim.CurrentTick);
                for (int t = 0; t < 10; t++)
                {
                    w.Sim.Fire.Morale.Suppress(a, Fix.Zero, w.Sim.CurrentTick); // balle proche à chaque tick, sans cumul
                    w.Tick(w.Input(a, 0, 0, East, DirectButtons.Aim));
                }
                Assert.That(w.Sim.Soldiers.PostureOf(a), Is.EqualTo(Posture.Standing), $"suppression {amount} : en visée, reste debout");
                w.Sim.Fire.Morale.Suppress(a, Fix.Zero, w.Sim.CurrentTick);
                w.Tick(w.Input(a, 0, 0, East));
                Assert.That(w.Sim.Soldiers.PostureOf(a), Is.EqualTo(Posture.Prone), $"suppression {amount} : sans viser, se couche");
            }
        }

        [Test]
        public void OneUnitPerPlayer_SecondTakeReleasesFirst_OtherPlayersUnitRefused()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(104, 100), 0);
            int c = w.Add(Cell(108, 100), 0);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)));
            w.Tick(DirectControl.Take(1, 0, 0, w.Uid(b)));
            DirectControl d = w.Sim.Direct!;
            Assert.That(d.ControlledBy(0), Is.EqualTo(b));
            Assert.That(d.IsControlled(a), Is.False, "jamais deux unités pour un joueur");
            w.Tick(DirectControl.Take(2, 1, 0, w.Uid(b)), DirectControl.Take(2, 1, 1, w.Uid(c)));
            Assert.That(d.ControllerOf(b), Is.EqualTo(0), "unité d'un autre joueur refusée");
            Assert.That(d.ControlledBy(1), Is.EqualTo(c));
            FVec2 pa = w.Sim.Soldiers.PositionOf(a);
            w.Tick(w.Input(a, 1024, 0, East));
            Assert.That(w.Sim.Soldiers.PositionOf(a), Is.EqualTo(pa), "entrée pour une unité non tenue : ignorée");
        }

        [Test]
        public void Death_ReleasesControl_SquadKeepsItsOrders()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int mate = w.Add(Cell(100, 104), 0);
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(a)), InfantryCommands.Move(0, 0, 1, w.Uid(mate), Cell(130, 104), Gait.Walk));
            w.Tick(w.Input(a, 1024, 0, East));
            w.Sim.Soldiers.ApplyDamage(a, w.Sim.Soldiers.HitPointsOf(a));
            Assert.DoesNotThrow(() =>
            {
                w.Tick(w.Input(a, 1024, 0, East));
                for (int t = 0; t < 600; t++)
                {
                    w.Tick(w.Input(a, 1024, 0, East, DirectButtons.Fire | DirectButtons.Reload));
                }
            });
            Assert.That(w.Sim.Direct!.ControlledBy(0), Is.EqualTo(-1), "mort : contrôle rendu");
            Assert.That(w.Sim.Soldiers.SquadOf(a), Is.EqualTo(w.Sim.Soldiers.SquadOf(mate)), "escouade connue pour la caméra");
            Assert.That(D((w.Sim.Soldiers.PositionOf(mate) - Cell(130, 104)).Length), Is.LessThan(0.01));
        }

        [Test]
        public void Replay_SessionWithDirectControl_BitIdentical()
        {
            Replay replay = Session(out ulong withControl);
            var verdict = SimRunner.Verify(replay, Fight().Sim, 1, 7);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok), $"écart au tick {verdict.Tick}");
            World plain = Fight();
            plain.Run(replay.EndTick);
            Assert.That(plain.Sim.Hash(), Is.Not.EqualTo(withControl), "le contrôle a changé la partie");
        }

        [Test]
        public void Snapshot_DuringControl_SameFuture()
        {
            World w = Fight();
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(0)));
            for (int t = 0; t < 150; t++)
            {
                w.Tick(Scripted(w, t));
            }
            var stream = new MemoryStream();
            w.Sim.Save(stream);
            World copy = Fight();
            stream.Position = 0;
            copy.Sim.Load(stream);
            Assert.That(copy.Sim.Hash(), Is.EqualTo(w.Sim.Hash()));
            Assert.That(copy.Sim.Direct!.ControlledBy(0), Is.EqualTo(0));
            for (int t = 150; t < 300; t++)
            {
                w.Tick(Scripted(w, t));
                copy.Tick(Scripted(copy, t));
                Assert.That(copy.Sim.Hash(), Is.EqualTo(w.Sim.Hash()), $"tick {w.Sim.CurrentTick}");
            }
        }

        [Test]
        public void NoControl_HashSameAsWithoutDirectRules()
        {
            World with = Fight(), without = Fight(direct: false);
            for (int t = 0; t < 300; t++)
            {
                with.Run(1);
                without.Run(1);
            }
            Assert.That(with.Sim.Hash(), Is.EqualTo(without.Sim.Hash()), "rien de contrôlé : hash des parties existantes inchangé");
        }

        [Test]
        public void Tick_WithControl_AllocatesNothing()
        {
            World w = Fight();
            var commands = new Command[400][];
            for (int t = 0; t < commands.Length; t++)
            {
                commands[t] = new[] { Scripted(w, t, t + 1) };
            }
            w.Tick(DirectControl.Take(0, 0, 0, w.Uid(0)));
            for (int t = 0; t < 200; t++)
            {
                w.Sim.Tick(commands[t]);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 200; t < 400; t++)
            {
                w.Sim.Tick(commands[t]);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        /// <summary>Entrée scriptée du soldat 0 (joueur 0) : marche, tourne, tire et recharge selon <paramref name="t"/>.</summary>
        private static Command Scripted(World w, int t, long? tick = null) =>
            new DirectInput(w.Uid(0), (t / 40) % 2 == 0 ? 1024 : -700, t % 60 < 30 ? 300 : 0, (t * 97) % DirectInput.AngleUnitsPerTurn,
                (t % 9) - 4, (t % 50 < 25 ? DirectButtons.Fire : DirectButtons.None) | (t % 100 == 99 ? DirectButtons.Reload : 0)
                | (t % 7 == 0 ? DirectButtons.Aim : 0), t % 120 < 90 ? Posture.Standing : Posture.Crouched)
                .ToCommand(tick ?? w.Sim.CurrentTick, 0, 1);

        private static Replay Session(out ulong finalHash)
        {
            World w = Fight();
            var queue = new CommandQueue(1024);
            queue.Enqueue(DirectControl.Take(0, 0, 0, w.Uid(0)));
            for (int t = 0; t < 500; t++)
            {
                queue.Enqueue(Scripted(w, t, t));
            }
            queue.Enqueue(DirectControl.Release(500, 0, 0));
            var replay = new Replay(new ReplayHeader(1, 7, 9, 100));
            var runner = new SimRunner(w.Sim, queue, 20);
            runner.StartRecording(replay);
            runner.RunUntil(700);
            runner.StopRecording();
            finalHash = w.Sim.Hash();
            return replay;
        }

        /// <summary>Escarmouche : quatre soldats par camp à 60 m, tir à volonté des deux côtés.</summary>
        private static World Fight(bool direct = true)
        {
            var w = new World(direct);
            for (int k = 0; k < 8; k++)
            {
                w.Add(Cell(100 + ((k / 2) * 3), 100 + ((k % 2) * 60)), k % 2);
            }
            return w;
        }

        /// <summary>Simulation complète (ordres sans navigation, visibilité, combat, moral) avec contrôle direct.</summary>
        private sealed class World
        {
            public World(bool direct = true)
            {
                TacticalMap map = NavigationTests.Grass();
                Weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: Weapons,
                    seed: 9, morale: MoraleTests.Rules(), directControl: direct ? Rules() : null);
            }

            public InfantrySimulation Sim { get; }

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

            public Command Input(int soldier, int x, int y, int yaw, DirectButtons buttons = DirectButtons.None,
                Posture posture = Posture.Standing) =>
                new DirectInput(Uid(soldier), x, y, yaw, 0, buttons, posture).ToCommand(Sim.CurrentTick, 0, 9);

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
