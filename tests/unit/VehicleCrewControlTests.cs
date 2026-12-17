// T-S6-03 : tests d'acceptation de la vue de tireur et de pilote, côté simulation, écrits depuis la roadmap (S6) : lunette avec
// grossissements ×3 et ×6, estimation de distance fournie par la simulation, repères de chute, sélecteur d'obus, vue pilote, vue
// commandant. Le contrôle direct du soldat (T-S6-01) s'étend au véhicule : l'IA subordonnée se retire, le canon est pointé à la
// main, l'obus tiré tombe (parabole) et les repères de la lunette compensent la chute. Tests du sprint concernés : replay d'une
// session avec contrôle direct identique bit à bit, unité contrôlée hors de combat relâchée sans plantage, une unité par joueur.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class VehicleCrewControlTests
    {
        private const string PanzerVsT70 = "vduel.panzer_iv_vs_t_70";
        private const int A = VehicleDuel.Attacker, D = VehicleDuel.Defender;
        private const int Turn = DirectInput.AngleUnitsPerTurn;

        private static string Text => NavigationTests.RepoFile("data", "base", "vehicles", "gun_sight.json");

        private static DataRegistry<VehicleDefinition>? _vehicles;
        private static VehicleDuelBench? _bench;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), NavigationTests.RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        internal static GunSightRules Sight(string? text = null) => GunSightRules.Load(new StrictJsonReader(), text ?? Text, "gun_sight.json", Vehicles());

        private static VehicleDuelBench Bench() => _bench ??= VehicleDuelBenchTests.Bench();

        internal static VehicleDuelSimulation Duel(ulong seed = 3)
        {
            DataRegistry<VehicleDuelScenario> all = VehicleDuelBenchTests.Scenarios();
            VehicleDuelBench bench = Bench();
            return new VehicleDuelSimulation(bench, bench.Start(all[all.IndexOf(PanzerVsT70)], 500, seed), Sight());
        }

        private static double F(Fix f) => f.Raw / 4294967296.0;

        private static int Units(double radians) => ((int)Math.Round(radians * Turn / (2 * Math.PI)) % Turn + Turn) % Turn;

        private static Command Input(VehicleDuelSimulation s, int v, int player, double bearingRad, double elevationRad, bool fire = false,
            int shell = 0, int throttle = 0, int steer = 0) =>
            new VehicleInput(v, Units(bearingRad), (int)Math.Round(elevationRad * Turn / (2 * Math.PI)), fire, shell, throttle, steer)
                .ToCommand(s.CurrentTick, player, 1);

        private static void Run(VehicleDuelSimulation s, int ticks, Func<Command>? input = null)
        {
            for (int t = 0; t < ticks; t++)
            {
                if (input == null)
                {
                    s.Tick(ReadOnlySpan<Command>.Empty);
                }
                else
                {
                    s.Tick(new[] { input() });
                }
            }
        }

        /// <summary>Gisement et élévation de la bouche du tireur vers la coque de la cible, à 1 m du sol.</summary>
        private static (double Bearing, double Elevation, double Range) Lay(VehicleDuelSimulation s, int from, int to)
        {
            FVec3 m = s.Duel.Gunnery.MuzzleOf(from);
            FVec2 p = s.Duel.Movement.PositionOf(to);
            double dx = F(p.X - m.X), dy = F(p.Y - m.Y), range = Math.Sqrt((dx * dx) + (dy * dy));
            return (Math.Atan2(dy, dx), Math.Atan2(1.0 - F(m.Z), range), range);
        }

        [Test]
        public void Rules_FromData_MagnificationsDropMarksAndVelocities()
        {
            GunSightRules r = Sight();
            Assert.That(new[] { F(r.Magnification(0)), F(r.Magnification(1)) }, Is.EqualTo(new[] { 3.0, 6.0 }), "×3 et ×6 (roadmap)");
            Assert.That(r.DropMarkCount, Is.GreaterThan(1));
            int panzer = Vehicles().IndexOf("vehicle.ger.panzer_iv_f2");
            Assert.That(F(r.MuzzleVelocity(panzer, 0)), Is.EqualTo(740).Within(1e-6));
            Assert.That(F(r.Drop((Fix)740, (Fix)1000)), Is.EqualTo(9.81 * 1000 * 1000 / (2.0 * 740 * 740)).Within(1e-3), "g·d²/(2v²)");
            Assert.That(F(r.DropAngle((Fix)740, (Fix)1000)), Is.GreaterThan(F(r.DropAngle((Fix)740, (Fix)500))), "repère plus bas au loin");
            Assert.That(F(r.DropAngle((Fix)485, (Fix)1000)), Is.GreaterThan(F(r.DropAngle((Fix)740, (Fix)1000))), "obus lent : plus de chute");
        }

        [Test]
        public void Rules_InvalidData_Refused()
        {
            Assert.Catch(() => Sight(Text.Replace("[740, 485]", "[740]")), "une vitesse par ligne de dotation");
            Assert.Catch(() => Sight(Text.Replace("\"magnifications\": [3, 6]", "\"magnifications\": [6, 3]")), "croissants");
            Assert.Catch(() => Sight(Text.Replace("    {\"vehicle\": \"vehicle.sov.t_70\", \"muzzle_velocity_m_s\": [760, 335]},\n", "")), "canon sans vitesses");
        }

        [Test]
        public void Input_CommandRoundTrip_OutOfBoundsRefused()
        {
            var input = new VehicleInput(1, 40000, -1200, true, 1, -512, 900);
            Assert.That(VehicleInput.TryParse(input.ToCommand(5, 2, 3), out VehicleInput back), Is.True);
            Assert.That(back, Is.EqualTo(input));
            Assert.That(VehicleInput.TryParse(new Command(0, 0, 0, VehicleInput.CommandType, 0, Turn, 0, 0), out _), Is.False, "gisement");
            Assert.That(VehicleInput.TryParse(new VehicleInput(0, 0, 0, false, 0, 2000, 0).ToCommand(0, 0, 0), out _), Is.False, "gaz");
            Assert.That(VehicleInput.TryParse(new Command(0, 0, 0, VehicleInput.CommandType, 4L << 16, 0, 0, 0), out _), Is.False, "obus");
        }

        [Test]
        public void NoControl_SameDuelAsTheBench()
        {
            VehicleDuelSimulation s = Duel();
            VehicleDuel plain = Bench().Start(VehicleDuelBenchTests.Scenarios()[VehicleDuelBenchTests.Scenarios().IndexOf(PanzerVsT70)], 500, 3);
            for (int t = 0; t < 1200; t++)
            {
                s.Tick(ReadOnlySpan<Command>.Empty);
                plain.Step();
            }
            Assert.That(s.Duel.Result, Is.EqualTo(plain.Result));
            Assert.That(s.Duel.Movement.PositionOf(A), Is.EqualTo(plain.Movement.PositionOf(A)));
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(D), Is.EqualTo(plain.Gunnery.ShotsFiredOf(D)));
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(A), Is.GreaterThan(0), "l'IA tire sans contrôle");
        }

        [Test]
        public void Gunner_TurretFollowsBearingAtTraverseRate_NoShotWithoutTrigger_AIStandsDown()
        {
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A) });
            Assert.That(s.Control.ControlledBy(0), Is.EqualTo(A));
            Fix rate = s.Duel.Gunnery.Rules.TraverseRate(s.Duel.Damage.TypeOf(A));
            Fix before = s.Duel.Gunnery.TurretYawOf(A);
            s.Tick(new[] { Input(s, A, 0, Math.PI / 2, 0) });
            Assert.That(F(s.Duel.Gunnery.TurretYawOf(A) - before), Is.EqualTo(F(rate) / 20).Within(1e-6), "latence : tourne dès le tick de l'entrée");
            Run(s, 300);
            Assert.That(F(s.Duel.Gunnery.TurretYawOf(A)), Is.EqualTo(Math.PI / 2).Within(2e-3), "entrée collante : gisement atteint");
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(A), Is.Zero, "ni gâchette ni IA : aucun coup");
            s.Tick(new[] { VehicleControl.Release(s.CurrentTick, 0, 2) });
            Assert.That(s.Control.ControlledBy(0), Is.EqualTo(-1));
            Run(s, 600);
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(A) > 0 || s.Duel.IsOver, Is.True, "relâché : l'IA reprend et tire");
        }

        [Test]
        public void Gunner_FlatShotFallsShort_DropMarkLayHits()
        {
            // Le défenseur est tenu par un autre joueur, immobile et muet : la cible ne bouge pas.
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A), VehicleControl.Take(0, 1, 0, D) });
            (double bearing, double elevation, double range) = Lay(s, A, D);
            int type = s.Duel.Damage.TypeOf(A);
            double drop = F(s.Control.Rules.DropAngle(s.Control.Rules.MuzzleVelocity(type, 0), (Fix)range));
            Fix rangeEstimate = s.Duel.Gunnery.EstimateRange(A, out int seen);
            Assert.That(seen, Is.EqualTo(D));
            Assert.That(F(rangeEstimate), Is.EqualTo(500).Within(1e-9), "estimation arrondie au pas");
            int flatShort = 0, hits = 0;
            for (int shot = 0; shot < 3; shot++)
            {
                Shoot(s, bearing, elevation);
                GunShot last = s.Duel.Gunnery.LastShotOf(A);
                flatShort += last.Vehicle < 0 && F(last.To.X) < F(s.Duel.Movement.PositionOf(D).X) ? 1 : 0;
            }
            for (int shot = 0; shot < 3; shot++)
            {
                Shoot(s, bearing, elevation + drop);
                hits += s.Duel.Gunnery.LastShotOf(A).Vehicle == D ? 1 : 0;
            }
            Assert.That(flatShort, Is.EqualTo(3), "sans correction, l'obus tombe avant la cible (chute ≈ 2,2 m à 500 m)");
            Assert.That(hits, Is.GreaterThanOrEqualTo(2), "repère de chute sur la cible : au but");
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(D), Is.Zero);
        }

        [Test]
        public void Gunner_RangeOnlyNearTheGunAxis()
        {
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A) });
            Run(s, 200, () => Input(s, A, 0, Math.PI / 2, 0));
            Assert.That(F(s.Duel.Gunnery.EstimateRange(A, out int none)), Is.EqualTo(-1), "canon au nord : rien dans le cône");
            Assert.That(none, Is.EqualTo(-1));
        }

        [Test]
        public void ShellSelector_ChangeTakesShellChangeTime_NextShotUsesIt()
        {
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A), VehicleControl.Take(0, 1, 0, D) });
            (double bearing, double elevation, _) = Lay(s, A, D);
            s.Tick(new[] { Input(s, A, 0, bearing, elevation, shell: 1) });
            Assert.That(s.Duel.Gunnery.SelectedShellOf(A), Is.EqualTo(1));
            Assert.That(s.Duel.Gunnery.LoadedShellOf(A), Is.EqualTo(0), "changement en cours");
            Run(s, s.Duel.Gunnery.Rules.ShellChangeTicks);
            Assert.That(s.Duel.Gunnery.LoadedShellOf(A), Is.EqualTo(1));
            Shoot(s, bearing, elevation, shell: 1);
            Assert.That(s.Duel.Gunnery.LastShotOf(A).Shell, Is.EqualTo(1), "coup tiré avec l'obus explosif");
        }

        [Test]
        public void Driver_ThrottleSteerAndReverse()
        {
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A), VehicleControl.Take(0, 1, 0, D) }); // T-70 tenu, muet : le duel dure
            FVec2 start = s.Duel.Movement.PositionOf(A);
            Run(s, 200, () => Input(s, A, 0, 0, 0, throttle: 1024));
            FVec2 ahead = s.Duel.Movement.PositionOf(A);
            Assert.That(F(ahead.X - start.X), Is.GreaterThan(5), "gaz : avance vers l'est");
            Assert.That(Math.Abs(F(ahead.Y - start.Y)), Is.LessThan(0.5));
            Run(s, 40, () => Input(s, A, 0, 0, 0, throttle: 1024, steer: 1024));
            Assert.That(F(s.Duel.Movement.YawOf(A)), Is.GreaterThan(0.1).And.LessThan(Math.PI), "direction à gauche : tourne vers le nord");
            Run(s, 200, () => Input(s, A, 0, 0, 0));
            Assert.That(F(s.Duel.Movement.SpeedOf(A)), Is.EqualTo(0).Within(1e-6), "gaz nul : s'arrête");
            Fix yaw = s.Duel.Movement.YawOf(A);
            FVec2 stopped = s.Duel.Movement.PositionOf(A);
            Run(s, 200, () => Input(s, A, 0, 0, 0, throttle: -1024));
            FVec2 back = s.Duel.Movement.PositionOf(A) - stopped;
            double along = (F(back.X) * Math.Cos(F(yaw))) + (F(back.Y) * Math.Sin(F(yaw)));
            Assert.That(along, Is.LessThan(-2), "gaz négatif : recule");
            Assert.That(s.Duel.Movement.IsReversing(A), Is.True);
        }

        [Test]
        public void OneVehiclePerPlayer_OtherPlayersVehicleRefused_ForeignInputIgnored()
        {
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A) });
            s.Tick(new[] { VehicleControl.Take(s.CurrentTick, 0, 1, D) });
            Assert.That(s.Control.ControlledBy(0), Is.EqualTo(D), "prendre un autre véhicule relâche le premier");
            Assert.That(s.Control.IsControlled(A), Is.False);
            s.Tick(new[] { VehicleControl.Take(s.CurrentTick, 1, 0, D) });
            Assert.That(s.Control.ControlledBy(1), Is.EqualTo(-1), "tenu par un autre joueur : refusé");
            FVec2 p = s.Duel.Movement.PositionOf(D);
            Run(s, 100, () => Input(s, D, 1, 0, 0, throttle: 1024));
            Assert.That(s.Duel.Movement.PositionOf(D), Is.EqualTo(p), "entrée d'un joueur qui ne tient pas le véhicule : ignorée");
        }

        [Test]
        public void KnockedOut_ReleasedWithoutCrash()
        {
            // Le T-70 tenu reste immobile et muet ; le Panzer IV de l'IA le met hors de combat.
            VehicleDuelSimulation s = Duel();
            s.Tick(new[] { VehicleControl.Take(0, 1, 0, D) });
            Assert.DoesNotThrow(() =>
            {
                for (int t = 0; t < 4000 && s.Duel.Damage.ConditionOf(D) == VehicleCondition.Crewed; t++)
                {
                    s.Tick(new[] { Input(s, D, 1, Math.PI, 0, fire: true) });
                }
                Run(s, 50, () => Input(s, D, 1, Math.PI, 0, fire: true));
            });
            Assert.That(s.Duel.Damage.ConditionOf(D), Is.Not.EqualTo(VehicleCondition.Crewed), "hors de combat");
            Assert.That(s.Control.ControlledBy(1), Is.EqualTo(-1), "relâché");
        }

        [Test]
        public void Replay_SessionWithCrewControl_BitIdentical_SnapshotSameFuture()
        {
            Replay replay = Session(out ulong final);
            ReplayVerdict verdict = SimRunner.Verify(replay, Duel(), 1, 7);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok), $"écart au tick {verdict.Tick}");
            VehicleDuelSimulation plain = Duel();
            Run(plain, (int)replay.EndTick);
            Assert.That(plain.Hash(), Is.Not.EqualTo(final), "le contrôle a changé la partie");

            VehicleDuelSimulation w = Duel();
            var queue = new CommandQueue(4096);
            foreach (Command c in replay.Commands)
            {
                queue.Enqueue(c);
            }
            var runner = new SimRunner(w, queue, 20);
            runner.RunUntil(300);
            var stream = new MemoryStream();
            w.Save(stream);
            VehicleDuelSimulation copy = Duel();
            stream.Position = 0;
            copy.Load(stream);
            Assert.That(copy.Hash(), Is.EqualTo(w.Hash()));
            var rest = new CommandQueue(4096);
            foreach (Command c in replay.Commands)
            {
                if (c.Tick >= 300)
                {
                    rest.Enqueue(c);
                }
            }
            runner.RunUntil(replay.EndTick);
            new SimRunner(copy, rest, 20).RunUntil(replay.EndTick);
            Assert.That(copy.Hash(), Is.EqualTo(final), "repris d'un snapshot pendant le contrôle : même fin");
        }

        [Test]
        public void Tick_WithControl_AllocatesNothing()
        {
            VehicleDuelSimulation s = Duel();
            var commands = new Command[600][];
            for (int t = 0; t < commands.Length; t++)
            {
                commands[t] = new[] { Scripted(t) };
            }
            s.Tick(new[] { VehicleControl.Take(0, 0, 0, A) });
            for (int t = 1; t < 300; t++)
            {
                s.Tick(commands[t]);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 300; t < 600; t++)
            {
                s.Tick(commands[t]);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private static void Shoot(VehicleDuelSimulation s, double bearing, double elevation, int shell = 0)
        {
            int shots = s.Duel.Gunnery.ShotsFiredOf(A);
            for (int t = 0; t < 1000 && s.Duel.Gunnery.ShotsFiredOf(A) == shots; t++)
            {
                s.Tick(new[] { Input(s, A, 0, bearing, elevation, fire: true, shell: shell) });
            }
            Assert.That(s.Duel.Gunnery.ShotsFiredOf(A), Is.EqualTo(shots + 1), "un coup tiré");
            s.Tick(new[] { Input(s, A, 0, bearing, elevation, shell: shell) }); // gâchette relâchée
        }

        /// <summary>Entrée scriptée du joueur 0 sur le Panzer IV : roule, braque, tourne la tourelle, tire, change d'obus.</summary>
        private static Command Scripted(int t) =>
            new VehicleInput(A, (t * 211) % Turn, (t % 40) - 20, t % 90 < 30, (t / 300) % 2, t % 200 < 120 ? 1024 : -600, (t % 160) - 80)
                .ToCommand(t, 0, 1);

        private static Replay Session(out ulong finalHash)
        {
            VehicleDuelSimulation s = Duel();
            var queue = new CommandQueue(4096);
            queue.Enqueue(VehicleControl.Take(0, 0, 0, A));
            for (int t = 0; t < 900; t++)
            {
                if (t == 450)
                {
                    queue.Enqueue(VehicleControl.Release(t, 0, 2));
                }
                else if (t == 600)
                {
                    queue.Enqueue(VehicleControl.Take(t, 0, 2, A));
                }
                if (t < 450 || t >= 600)
                {
                    queue.Enqueue(Scripted(t));
                }
            }
            var replay = new Replay(new ReplayHeader(1, 7, 3, 100));
            var runner = new SimRunner(s, queue, 20);
            runner.StartRecording(replay);
            runner.RunUntil(1000);
            runner.StopRecording();
            finalHash = s.Hash();
            return replay;
        }
    }
}
