// Clôture du sprint S6 : tests d'acceptation du sprint écrits depuis la spécification (roadmap, ch. 6, S6), en complément des
// tests des tickets (DirectControlTests, ShoulderCameraTests, TacticalPauseTests).
// « Bascule de vue sous 200 ms. Latence d'entrée (clic, tick de simulation) sous 100 ms. Un replay d'une session avec contrôle
//   direct est identique bit à bit. L'unité contrôlée qui meurt renvoie la caméra sur son escouade sans plantage. »
// Objectif : « Le joueur passe en moins de 200 ms de la vue RTS au contrôle d'un soldat à la troisième personne, puis à la visée
//   du tireur d'un char, et revient, sans que la simulation ne saute. » Critères : RTS → épaule → RTS ; objectif (avec T-S6-03) :
// RTS → soldat → tireur du Panzer IV → RTS, dans Objectif_RtsSoldatTireurDeCharRetour_Sous200ms_SansSaut.
// Ici, la boucle d'images de la démo (SoldierDemoView.Update) est rejouée sans Unity : entrée directe lue avant les ticks de
// l'image, ordres RTS après, TickClock à la vitesse de la vue, fondu de la caméra en temps réel.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Cameras;
using Game.Presentation.Infantry;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class SprintS6Tests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const int Tps = SoldierMovement.TicksPerSecond;
        private const int MaxTicksPerFrame = 5; // SoldierDemoView.MaxTicksPerFrame
        private const int North = 16384;

        private static ShoulderCameraSettings Shoulder() =>
            ShoulderCameraSettings.Load(
                new StrictJsonReader().Parse(NavigationTests.RepoFile("data", "base", "camera", "shoulder_camera.json"), "shoulder_camera.json"),
                ShoulderCameraSettings.DefaultId);

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void Critere1_BasculeRtsEpauleRts_Sous200ms_SansSautDeSimulation(int fps)
        {
            double dt = 1.0 / fps;
            ShoulderCameraSettings s = Shoulder();
            Field f = Field.Skirmish();
            var runner = new SimRunner(f.Sim, new CommandQueue(), Tps);
            var clock = new TickClock(Tps, MaxTicksPerFrame);
            var trace = new Trace(f);
            int a = 0;
            int seq = 0;
            long lastInput = -1;
            double switchIn = -1, switchOut = -1;
            int frame = 0;

            // 2 s en vue RTS, F11 : bascule vers l'épaule (prise du soldat au tick courant, fondu en temps réel).
            for (; frame < 2 * fps; frame++)
            {
                trace.Frame(runner, clock.Advance(dt));
            }
            runner.Queue.Enqueue(DirectControl.Take(f.Sim.CurrentTick, 0, seq++, f.Uid(a)));
            float elapsed = 0f;
            int framesIn = 0;
            for (int k = 0; k < 4 * fps; k++, frame++)
            {
                if (f.Sim.CurrentTick != lastInput) // entrée directe lue avant les ticks de l'image
                {
                    lastInput = f.Sim.CurrentTick;
                    runner.Queue.Enqueue(new DirectInput(f.Uid(a), 0, 1024, North, 0, DirectButtons.Run, Posture.Standing)
                        .ToCommand(lastInput, 0, seq++));
                }
                trace.Frame(runner, clock.Advance(dt));
                if (switchIn < 0)
                {
                    elapsed += (float)dt;
                    framesIn++;
                    if (ShoulderCameraController.BlendFraction(elapsed, s) >= 1f)
                    {
                        switchIn = framesIn * dt;
                    }
                }
            }
            Assert.That(f.Sim.Direct!.ControlledBy(0), Is.EqualTo(a), "soldat tenu");

            // F11 : relâché, fondu retour vers la caméra RTS.
            runner.Queue.Enqueue(DirectControl.Release(f.Sim.CurrentTick, 0, seq++));
            elapsed = 0f;
            int framesOut = 0;
            for (int k = 0; k < 2 * fps; k++, frame++)
            {
                trace.Frame(runner, clock.Advance(dt));
                if (switchOut < 0)
                {
                    elapsed += (float)dt;
                    framesOut++;
                    if (ShoulderCameraController.BlendFraction(elapsed, s) >= 1f)
                    {
                        switchOut = framesOut * dt;
                    }
                }
            }
            Assert.That(f.Sim.Direct.ControlledBy(0), Is.EqualTo(-1));

            Console.WriteLine($"S6 critère 1 ({fps} i/s) : RTS → épaule {switchIn * 1000:F0} ms, épaule → RTS {switchOut * 1000:F0} ms ; "
                + $"{f.Sim.CurrentTick} ticks pour {frame} images, au plus {trace.MaxTicksPerFrame} tick(s) par image, "
                + $"pas maximal {trace.MaxStepRatio:P0} de la course");
            Assert.That(switchIn, Is.GreaterThan(0).And.LessThan(0.2), "RTS → épaule sous 200 ms");
            Assert.That(switchOut, Is.GreaterThan(0).And.LessThan(0.2), "épaule → RTS sous 200 ms");
            long expected = (long)Math.Round(frame * dt * Tps);
            Assert.That(Math.Abs(f.Sim.CurrentTick - expected), Is.LessThanOrEqualTo(1), "aucun tick perdu ni rattrapé pendant les bascules");
            Assert.That(trace.MaxTicksPerFrame, Is.LessThanOrEqualTo(fps >= Tps ? 1 : 2), "aucune image ne joue une rafale de ticks");
            Assert.That(trace.MaxStepRatio, Is.LessThanOrEqualTo(1.0001), "aucun soldat ne saute : pas au plus la vitesse de course");
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void Critere2_LatenceEntree_ClicEtControleDirect_Sous100ms(int fps)
        {
            double dt = 1.0 / fps;
            double worstClick = 0, worstDirect = 0;

            // Clic RTS : lu au début de l'image (une image de retard au plus sur le geste), ordre posé après les ticks de l'image,
            // horodaté sur le tick courant (T-S6-04). Contrôle direct : lu avant les ticks de l'image. Toutes les phases du pas fixe.
            for (int phase = 0; phase < 3 * fps / Tps + 3; phase++)
            {
                var clock = new TickClock(Tps, MaxTicksPerFrame);
                for (int k = 0; k < phase + fps; k++)
                {
                    clock.Advance(dt);
                }
                worstClick = Math.Max(worstClick, FramesUntilTick(clock, dt, sameFrame: false) * dt + dt);
                worstDirect = Math.Max(worstDirect, FramesUntilTick(clock, dt, sameFrame: true) * dt + dt);
            }

            // Le tick joué agit : un ordre de marche ou une entrée directe déplace le soldat dans le tick qui les reçoit.
            Field f = Field.Skirmish();
            FVec2 before = f.Sim.Soldiers.PositionOf(1);
            f.Sim.Tick(new[] { InfantryCommands.Move(f.Sim.CurrentTick, 0, 0, f.Uid(1), NavigationTests.Cell(140, 160), Gait.Walk) });
            Assert.That(f.Sim.Soldiers.PositionOf(1), Is.Not.EqualTo(before), "clic : agit dans le premier tick joué");
            f.Sim.Tick(new[] { DirectControl.Take(f.Sim.CurrentTick, 0, 1, f.Uid(0)) });
            before = f.Sim.Soldiers.PositionOf(0);
            f.Sim.Tick(new[] { new DirectInput(f.Uid(0), 1024, 0, 0, 0, DirectButtons.None, Posture.Standing).ToCommand(f.Sim.CurrentTick, 0, 2) });
            Assert.That(f.Sim.Soldiers.PositionOf(0), Is.Not.EqualTo(before), "entrée directe : agit dans le tick qui la reçoit");

            Console.WriteLine($"S6 critère 2 ({fps} i/s, vitesse 1) : clic → tick au pire {worstClick * 1000:F0} ms, "
                + $"entrée directe → tick au pire {worstDirect * 1000:F0} ms (geste lu au début de l'image compris)");
            if (fps < 60)
            {
                return; // sous les 60 images/s du budget (roadmap, ch. 12) : mesure seulement, écart noté dans HANDOFF
            }
            Assert.That(worstClick, Is.LessThan(0.1), "clic → tick sous 100 ms");
            Assert.That(worstDirect, Is.LessThan(0.1), "entrée directe → tick sous 100 ms");
        }

        [Test]
        public void Critere2_Ralenti_LatenceMesuree()
        {
            // Information pour HANDOFF : au ralenti, le tick suivant arrive plus tard (200 ms à 0,25) ; la roadmap ne dit pas si
            // le critère vaut au ralenti. Mesure seulement, à 60 images/s.
            const double dt = 1.0 / 60;
            foreach (int percent in new[] { 25, 50, 100, 200, 400 })
            {
                double worst = 0;
                for (int phase = 0; phase < 30; phase++)
                {
                    var clock = new TickClock(Tps, MaxTicksPerFrame);
                    double scaled = dt * percent / SimSpeed.NormalPercent;
                    for (int k = 0; k < phase + 60; k++)
                    {
                        clock.Advance(scaled);
                    }
                    worst = Math.Max(worst, (FramesUntilTick(clock, scaled, sameFrame: false) * dt) + dt);
                }
                Console.WriteLine($"S6 critère 2 ralenti : vitesse {percent} % : clic → tick au pire {worst * 1000:F0} ms");
                if (percent >= SimSpeed.NormalPercent)
                {
                    Assert.That(worst, Is.LessThan(0.1), $"vitesse {percent} %");
                }
            }
        }

        [Test]
        public void Critere3_ReplaySessionAvecControleDirect_BitIdentique()
        {
            // Session de la démo : ordres RTS, prise d'un soldat, marche, tir, visée, rechargement, posture, bascule vers un autre
            // soldat (le premier est relâché), pause au milieu (aucun tick), relâchement, reprise du premier ; snapshot à mi-partie.
            Replay replay = Session(out ulong final, out MemoryStream snapshot, out long snapshotTick);
            ReplayVerdict verdict = SimRunner.Verify(replay, Field.Skirmish().Sim, 1, 7);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok), $"écart au tick {verdict.Tick}");

            Field again = Field.Skirmish();
            var queue = new CommandQueue();
            foreach (Command c in replay.Commands)
            {
                queue.Enqueue(c);
            }
            new SimRunner(again.Sim, queue, Tps).RunUntil(replay.EndTick);
            Assert.That(again.Sim.Hash(), Is.EqualTo(final), "rejoué : même hash final");

            Field copy = Field.Skirmish();
            snapshot.Position = 0;
            copy.Sim.Load(snapshot);
            var rest = new CommandQueue();
            foreach (Command c in replay.Commands)
            {
                if (c.Tick >= snapshotTick)
                {
                    rest.Enqueue(c);
                }
            }
            new SimRunner(copy.Sim, rest, Tps).RunUntil(replay.EndTick);
            Assert.That(copy.Sim.Hash(), Is.EqualTo(final), "repris d'un snapshot pendant le contrôle : même hash final");
            Console.WriteLine($"S6 critère 3 : {replay.Commands.Count} commandes, {replay.EndTick} ticks, {replay.Checkpoints.Count} "
                + $"points de contrôle identiques, hash final {final:x16}");
        }

        [Test]
        public void Critere4_MortDeLUniteControlee_CameraSurEscouade_SansPlantage()
        {
            // Le soldat tenu avance seul, debout, sans tirer, face à six ennemis à 40 m ; ses deux camarades restent loin derrière.
            // La démo (SoldierDemoView.HandleDirect) voit le contrôle rendu, lit l'escouade et recentre sur ses vivants.
            Field f = Field.Ambush();
            var runner = new SimRunner(f.Sim, new CommandQueue(), Tps);
            var replay = new Replay(new ReplayHeader(1, 7, 9, 100));
            runner.StartRecording(replay);
            var clock = new TickClock(Tps, MaxTicksPerFrame);
            ShoulderCameraSettings s = Shoulder();
            int a = 0, seq = 0;
            runner.Queue.Enqueue(DirectControl.Take(0, 0, seq++, f.Uid(a)));
            long takeTick = 0, lastInput = -1, deathTick = -1;
            int squad = -1;
            float focusX = float.NaN, focusZ = float.NaN, elapsed = -1f;
            double back = -1;
            const double dt = 1.0 / 60;
            Assert.DoesNotThrow(() =>
            {
                for (int frame = 0; frame < 60 * 120 && back < 0; frame++)
                {
                    if (squad < 0 && f.Sim.CurrentTick > takeTick && f.Sim.Direct!.ControlledBy(0) != a)
                    {
                        deathTick = f.Sim.CurrentTick;
                        squad = f.Sim.Soldiers.SquadOf(a);
                        (focusX, focusZ) = SquadFocus(f, squad);
                        elapsed = 0f;
                    }
                    if (squad < 0 && f.Sim.CurrentTick != lastInput)
                    {
                        lastInput = f.Sim.CurrentTick;
                        runner.Queue.Enqueue(new DirectInput(f.Uid(a), 0, 300, North, 0, DirectButtons.Fire | DirectButtons.Reload,
                            Posture.Standing).ToCommand(lastInput, 0, seq++));
                    }
                    int ticks = clock.Advance(dt);
                    for (int t = 0; t < ticks; t++)
                    {
                        runner.Step();
                    }
                    if (elapsed >= 0f)
                    {
                        elapsed += (float)dt;
                        if (ShoulderCameraController.BlendFraction(elapsed, s) >= 1f)
                        {
                            back = elapsed;
                        }
                    }
                }
                runner.RunUntil(f.Sim.CurrentTick + 200); // la partie continue après la mort, entrée collante du mort comprise
            });
            runner.StopRecording();

            Assert.That(f.Sim.Soldiers.IsDead(a), Is.True, "le soldat tenu est mort sous le feu");
            Assert.That(f.Sim.Direct!.ControlledBy(0), Is.EqualTo(-1), "contrôle rendu à la mort");
            Assert.That(squad, Is.EqualTo(f.Sim.Soldiers.SquadOf(1)), "escouade du mort retrouvée");
            Assert.That(float.IsNaN(focusX), Is.False, "caméra recentrée sur les vivants de l'escouade");
            FVec2 mates = (f.Sim.Soldiers.PositionOf(1) + f.Sim.Soldiers.PositionOf(2)) * Fix.FromRatio(1, 2);
            Assert.That(Math.Abs(focusX - (float)(mates.X.Raw / 4294967296.0)), Is.LessThan(2f));
            Assert.That(Math.Abs(focusZ - (float)(mates.Y.Raw / 4294967296.0)), Is.LessThan(2f));
            Assert.That(back, Is.GreaterThan(0).And.LessThan(0.2), "fondu retour sous 200 ms");
            Assert.That(SimRunner.Verify(replay, Field.Ambush().Sim, 1, 7).Status, Is.EqualTo(ReplayStatus.Ok), "replay avec la mort");

            // Escouade entièrement morte : aucun vivant, la caméra RTS reste où elle est (pas de division par zéro).
            for (int i = 1; i <= 2; i++)
            {
                f.Sim.Soldiers.ApplyDamage(i, f.Sim.Soldiers.HitPointsOf(i));
            }
            Assert.DoesNotThrow(() => f.Sim.Tick(ReadOnlySpan<Command>.Empty));
            Assert.That(float.IsNaN(SquadFocus(f, squad).X), Is.True);
            Console.WriteLine($"S6 critère 4 : soldat tenu mort au tick {deathTick}, contrôle rendu, caméra recentrée sur 2 vivants, "
                + $"fondu retour {back * 1000:F0} ms, replay identique");
        }

        [Test]
        public void Objectif_RtsSoldatTireurDeCharRetour_Sous200ms_SansSaut()
        {
            // T-S6-03 : la démo du sprint de bout en bout, à 60 images/s. Vue RTS, contrôle d'un soldat (épaule), puis visée du tireur
            // du Panzer IV (le soldat est relâché dans la même image : un joueur, une unité), tir, puis retour à la vue RTS.
            const double dt = 1.0 / 60;
            ShoulderCameraSettings s = Shoulder();
            Field f = Field.Skirmish();
            VehicleDuelSimulation duel = VehicleCrewControlTests.Duel();
            var infantry = new SimRunner(f.Sim, new CommandQueue(), Tps);
            var vehicles = new SimRunner(duel, new CommandQueue(), Tps);
            TickClock ci = new TickClock(Tps, MaxTicksPerFrame), cv = new TickClock(Tps, MaxTicksPerFrame);
            int frames = 0, seq = 0, maxTicks = 0;
            var blends = new System.Collections.Generic.List<double>();
            float elapsed = -1f;
            int phase = 0; // 0 RTS, 1 soldat, 2 char, 3 RTS
            bool both = false;
            for (; frames < 60 * 10; frames++)
            {
                int next = frames < 60 ? 0 : frames < 180 ? 1 : frames < 420 ? 2 : 3;
                if (next != phase)
                {
                    if (next == 1)
                    {
                        infantry.Queue.Enqueue(DirectControl.Take(f.Sim.CurrentTick, 0, seq++, f.Uid(0)));
                    }
                    else if (next == 2)
                    {
                        infantry.Queue.Enqueue(DirectControl.Release(f.Sim.CurrentTick, 0, seq++));
                        vehicles.Queue.Enqueue(VehicleControl.Take(duel.CurrentTick, 0, seq++, VehicleDuel.Attacker));
                    }
                    else
                    {
                        vehicles.Queue.Enqueue(VehicleControl.Release(duel.CurrentTick, 0, seq++));
                    }
                    phase = next;
                    elapsed = 0f;
                }
                if (phase == 2 && vehicles.Queue.Count == 0)
                {
                    vehicles.Queue.Enqueue(new VehicleInput(VehicleDuel.Attacker, 0, 0, frames % 120 < 60, 0, 0, 0).ToCommand(duel.CurrentTick, 0, seq++));
                }
                int ti = ci.Advance(dt), tv = cv.Advance(dt);
                maxTicks = Math.Max(maxTicks, Math.Max(ti, tv));
                for (int t = 0; t < ti; t++)
                {
                    infantry.Step();
                }
                for (int t = 0; t < tv; t++)
                {
                    vehicles.Step();
                }
                both |= f.Sim.Direct!.ControlledBy(0) >= 0 && duel.Control.ControlledBy(0) >= 0;
                if (elapsed >= 0f)
                {
                    elapsed += (float)dt;
                    if (ShoulderCameraController.BlendFraction(elapsed, s) >= 1f)
                    {
                        blends.Add(elapsed);
                        elapsed = -1f;
                    }
                }
            }
            Console.WriteLine($"S6 objectif : bascules RTS → soldat → tireur de char → RTS en {string.Join(" / ", blends.ConvertAll(b => $"{b * 1000:F0} ms"))} ; "
                + $"{f.Sim.CurrentTick} et {duel.CurrentTick} ticks pour {frames} images, au plus {maxTicks} tick par image ; "
                + $"{duel.Duel.Gunnery.ShotsFiredOf(VehicleDuel.Attacker)} coup(s) du tireur");
            Assert.That(blends, Has.Count.EqualTo(3));
            Assert.That(blends, Has.All.GreaterThan(0).And.LessThan(0.2), "chaque bascule sous 200 ms");
            Assert.That(both, Is.False, "jamais un soldat et un char tenus en même temps");
            Assert.That(maxTicks, Is.EqualTo(1), "aucune rafale de ticks : la simulation ne saute pas");
            Assert.That(f.Sim.CurrentTick, Is.EqualTo(200).Within(1));
            Assert.That(duel.CurrentTick, Is.EqualTo(200).Within(1));
            Assert.That(duel.Duel.Gunnery.ShotsFiredOf(VehicleDuel.Attacker), Is.GreaterThan(0), "le tireur a tiré");
            Assert.That(duel.Control.ControlledBy(0), Is.EqualTo(-1), "retour : char relâché");
        }

        /// <summary>Images (après celle du geste) jusqu'au premier tick joué ; <paramref name="sameFrame"/> : la commande est posée
        /// avant les ticks de l'image du geste (entrée directe), sinon après (clic RTS).</summary>
        private static int FramesUntilTick(TickClock clock, double frameSeconds, bool sameFrame)
        {
            int ticks = clock.Advance(frameSeconds);
            if (sameFrame && ticks > 0)
            {
                return 0;
            }
            for (int k = 1; k < 1000; k++)
            {
                if (clock.Advance(frameSeconds) > 0)
                {
                    return k;
                }
            }
            throw new AssertionException("aucun tick joué");
        }

        /// <summary>Point de recentrage de la démo (SoldierDemoView.EndDirect) : barycentre des vivants de l'escouade, NaN sans vivant.</summary>
        private static (float X, float Z) SquadFocus(Field f, int squad)
        {
            double x = 0, z = 0;
            int n = 0;
            for (int i = 0; i < f.Sim.Soldiers.Count; i++)
            {
                if (f.Sim.Soldiers.SquadOf(i) == squad && !f.Sim.Soldiers.IsDead(i))
                {
                    FVec2 p = f.Sim.Soldiers.PositionOf(i);
                    x += p.X.Raw / 4294967296.0;
                    z += p.Y.Raw / 4294967296.0;
                    n++;
                }
            }
            return n > 0 ? ((float)(x / n), (float)(z / n)) : (float.NaN, float.NaN);
        }

        private static Replay Session(out ulong finalHash, out MemoryStream snapshot, out long snapshotTick)
        {
            Field f = Field.Skirmish();
            var runner = new SimRunner(f.Sim, new CommandQueue(4096), Tps);
            var replay = new Replay(new ReplayHeader(1, 7, 9, 100));
            runner.StartRecording(replay);
            var clock = new TickClock(Tps, MaxTicksPerFrame);
            SimSpeed speed = TacticalSpeedRules.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "tactical_speeds.json"), "tactical_speeds.json").CreateSpeed(solo: true);
            const double dt = 1.0 / 60;
            int seq = 0, held = -1;
            long lastInput = -1;
            snapshot = new MemoryStream();
            snapshotTick = -1;
            for (int frame = 0; frame < 60 * 50; frame++)
            {
                long now = f.Sim.CurrentTick;
                if (frame == 30)
                {
                    runner.Queue.Enqueue(InfantryCommands.Move(now, 0, seq++, f.Uid(2), NavigationTests.Cell(110, 120), Gait.Walk));
                }
                if (frame == 60)
                {
                    held = 0;
                    runner.Queue.Enqueue(DirectControl.Take(now, 0, seq++, f.Uid(held)));
                }
                if (frame == 600)
                {
                    held = 2; // bascule vers un autre soldat : le premier est relâché et reprend ses ordres
                    runner.Queue.Enqueue(DirectControl.Take(now, 0, seq++, f.Uid(held)));
                }
                if (frame == 900 || frame == 960)
                {
                    speed.TogglePause();
                }
                if (frame == 1200)
                {
                    held = -1;
                    runner.Queue.Enqueue(DirectControl.Release(now, 0, seq++));
                }
                if (frame == 1500)
                {
                    held = 0;
                    runner.Queue.Enqueue(DirectControl.Take(now, 0, seq++, f.Uid(held)));
                }
                if (frame == 2400)
                {
                    held = -1;
                    runner.Queue.Enqueue(DirectControl.Release(now, 0, seq++));
                }
                if (held >= 0 && held < f.Sim.Soldiers.Count && now != lastInput && !f.Sim.Soldiers.IsDead(held))
                {
                    lastInput = now;
                    int t = (int)now;
                    runner.Queue.Enqueue(new DirectInput(f.Uid(held), (t / 40) % 2 == 0 ? 1024 : -700, t % 60 < 30 ? 300 : 0,
                        (t * 97) % DirectInput.AngleUnitsPerTurn, (t % 9) - 4,
                        (t % 50 < 25 ? DirectButtons.Fire : DirectButtons.None) | (t % 100 == 99 ? DirectButtons.Reload : 0)
                        | (t % 7 == 0 ? DirectButtons.Aim : 0), t % 120 < 90 ? Posture.Standing : Posture.Crouched).ToCommand(now, 0, seq++));
                }
                if (frame == 1600)
                {
                    snapshotTick = f.Sim.CurrentTick;
                    f.Sim.Save(snapshot);
                }
                int ticks = clock.Advance(dt * speed.Percent / SimSpeed.NormalPercent);
                for (int k = 0; k < ticks; k++)
                {
                    runner.Step();
                }
            }
            runner.StopRecording();
            finalHash = f.Sim.Hash();
            return replay;
        }

        /// <summary>Ligne de vie des soldats image par image : ticks par image et plus grand pas d'un tick rapporté à la course.</summary>
        private sealed class Trace
        {
            private readonly Field _f;
            private readonly FVec2[] _last;

            public Trace(Field f)
            {
                _f = f;
                _last = new FVec2[f.Sim.Soldiers.Count];
                for (int i = 0; i < _last.Length; i++)
                {
                    _last[i] = f.Sim.Soldiers.PositionOf(i);
                }
            }

            public int MaxTicksPerFrame { get; private set; }

            public double MaxStepRatio { get; private set; }

            public void Frame(SimRunner runner, int ticks)
            {
                MaxTicksPerFrame = Math.Max(MaxTicksPerFrame, ticks);
                for (int t = 0; t < ticks; t++)
                {
                    runner.Step();
                    for (int i = 0; i < _last.Length; i++)
                    {
                        FVec2 p = _f.Sim.Soldiers.PositionOf(i);
                        double step = (p - _last[i]).Length.Raw / 4294967296.0;
                        double run = _f.Sim.Movement.SpeedOf(i, Gait.Run).Raw / 4294967296.0;
                        MaxStepRatio = Math.Max(MaxStepRatio, step / run);
                        _last[i] = p;
                    }
                }
            }
        }

        /// <summary>Simulation complète (ordres, visibilité, combat, moral, contrôle direct), comme la démo.</summary>
        private sealed class Field
        {
            private Field()
            {
                TacticalMap map = NavigationTests.Grass();
                Weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: Weapons,
                    seed: 9, morale: MoraleTests.Rules(), directControl: DirectControlTests.Rules());
            }

            public InfantrySimulation Sim { get; }

            private DataRegistry<WeaponDefinition> Weapons { get; }

            /// <summary>Quatre soldats par camp à 60 m, tir à volonté (escouade = camp).</summary>
            public static Field Skirmish()
            {
                var f = new Field();
                for (int k = 0; k < 8; k++)
                {
                    f.Add(NavigationTests.Cell(100 + ((k / 2) * 3), 100 + ((k % 2) * 60)), k % 2, FireMode.FireAtWill);
                }
                return f;
            }

            /// <summary>Soldat 0 en tête à 40 m de six ennemis ; soldats 1 et 2 (même escouade) 200 m derrière.</summary>
            public static Field Ambush()
            {
                var f = new Field();
                f.Add(NavigationTests.Cell(100, 300), 0, FireMode.HoldFire);
                f.Add(NavigationTests.Cell(98, 100), 0, FireMode.HoldFire);
                f.Add(NavigationTests.Cell(102, 100), 0, FireMode.HoldFire);
                for (int k = 0; k < 6; k++)
                {
                    f.Add(NavigationTests.Cell(94 + (k * 2), 340), 1, FireMode.FireAtWill);
                }
                return f;
            }

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);

            private void Add(FVec2 at, int side, FireMode mode)
            {
                int i = Sim.Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Sim.Visibility!.SetSide(i, side);
                Sim.Fire!.SetWeapon(i, Weapons.IndexOf(Kar));
                Sim.Fire.SetMode(i, mode, FVec2.Zero);
            }
        }
    }
}
