// T-S6-04 : tests d'acceptation de la pause tactique et du ralenti, écrits depuis la roadmap (S6) avant le code. Vitesses 0,
// 0,25, 0,5, 1, 2 et 4 (solo seulement). Les ordres donnés en pause sont horodatés sur le tick courant et exécutés à la reprise.
// Tests du sprint concernés : un replay d'une session (avec pause et contrôle direct) est identique bit à bit.
using System;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Infantry;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class TacticalPauseTests
    {
        private const int TicksPerSecond = 20;
        private const double FrameSeconds = 1.0 / 60;

        private static string Text => NavigationTests.RepoFile("data", "base", "units", "tactical_speeds.json");

        private static TacticalSpeedRules Rules(string? text = null) =>
            TacticalSpeedRules.Load(new StrictJsonReader(), text ?? Text, "tactical_speeds.json");

        [Test]
        public void Rules_FromData_SixSpeedsOfTheTicket()
        {
            TacticalSpeedRules r = Rules();
            Assert.That(r.SpeedsPercent, Is.EqualTo(new[] { 0, 25, 50, 100, 200, 400 }));
            Assert.That(r.DefaultPercent, Is.EqualTo(SimSpeed.NormalPercent));
            Assert.That(r.CreateSpeed(solo: true).Percent, Is.EqualTo(100));
        }

        [Test]
        public void Rules_InvalidData_Refused()
        {
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"default_percent\": 100,", "\"default_percent\": 100, \"x\": 1,")));
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("[0, 25, 50, 100, 200, 400]", "[25, 50, 100]")), "sans pause");
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("[0, 25, 50, 100, 200, 400]", "[0, 50, 200]")), "sans normale");
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("[0, 25, 50, 100, 200, 400]", "[0, 100, 50]")), "non trié");
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"default_percent\": 100", "\"default_percent\": 300")), "défaut absent");
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace("\"default_percent\": 100", "\"default_percent\": 0")), "défaut en pause");
        }

        [Test]
        public void Solo_EverySpeedAllowed_FasterSlowerWithinBounds()
        {
            SimSpeed speed = Rules().CreateSpeed(solo: true);
            foreach (int p in new[] { 0, 25, 50, 100, 200, 400 })
            {
                Assert.That(speed.TrySet(p), Is.True, $"{p} %");
                Assert.That(speed.Percent, Is.EqualTo(p));
            }
            Assert.That(speed.IsPaused, Is.False);
            Assert.That(speed.Faster(), Is.False, "4 est la plus rapide");
            Assert.That(speed.TrySet(300), Is.False, "vitesse hors liste");
            Assert.That(speed.Percent, Is.EqualTo(400));
            Assert.That(speed.Slower(), Is.True);
            Assert.That(speed.Percent, Is.EqualTo(200));
            speed.TrySet(25);
            Assert.That(speed.Slower(), Is.False, "moins vite s'arrête à 0,25 : la pause a sa touche");
            Assert.That(speed.Percent, Is.EqualTo(25));
        }

        [Test]
        public void Solo_TogglePause_RestoresPreviousSpeed()
        {
            SimSpeed speed = Rules().CreateSpeed(solo: true);
            speed.TrySet(200);
            Assert.That(speed.TogglePause(), Is.True);
            Assert.That(speed.IsPaused, Is.True);
            Assert.That(speed.Percent, Is.Zero);
            Assert.That(speed.Faster(), Is.True, "plus vite en pause : reprend à la vitesse au-dessus de 0");
            Assert.That(speed.Percent, Is.EqualTo(25));
            speed.TrySet(200);
            speed.TogglePause();
            Assert.That(speed.TogglePause(), Is.True);
            Assert.That(speed.Percent, Is.EqualTo(200), "reprise à la vitesse d'avant la pause");
        }

        [Test]
        public void Multiplayer_OnlyNormalSpeed_PauseAndSlowMotionRefused()
        {
            SimSpeed speed = Rules().CreateSpeed(solo: false);
            Assert.That(speed.Percent, Is.EqualTo(100));
            Assert.That(speed.IsSolo, Is.False);
            Assert.That(speed.TrySet(0), Is.False);
            Assert.That(speed.TrySet(25), Is.False);
            Assert.That(speed.TrySet(400), Is.False);
            Assert.That(speed.TogglePause(), Is.False);
            Assert.That(speed.Faster(), Is.False);
            Assert.That(speed.Slower(), Is.False);
            Assert.That(speed.TrySet(100), Is.True);
            Assert.That(speed.Percent, Is.EqualTo(100));
        }

        [Test]
        public void SimSpeed_InvalidConstruction_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SimSpeed(null!, 100, true));
            Assert.Throws<ArgumentException>(() => new SimSpeed(new[] { 25, 100 }, 100, true));
            Assert.Throws<ArgumentException>(() => new SimSpeed(new[] { 0, 50 }, 50, true));
            Assert.Throws<ArgumentException>(() => new SimSpeed(new[] { 0, 100, 100 }, 100, true));
            Assert.Throws<ArgumentException>(() => new SimSpeed(new[] { 0, 100 }, 50, true));
        }

        [TestCase(0, 0)]
        [TestCase(25, 5)]
        [TestCase(50, 10)]
        [TestCase(100, 20)]
        [TestCase(200, 40)]
        [TestCase(400, 80)]
        public void Clock_OneRealSecondAtSpeed_PlaysScaledTicks(int percent, int expected)
        {
            // La vue met le temps des images à l'échelle de la vitesse (Time.timeScale dans Unity) : même calcul ici.
            var clock = new TickClock(TicksPerSecond, maxTicksPerFrame: 5);
            int ticks = 0;
            for (int f = 0; f < 60; f++)
            {
                ticks += clock.Advance(FrameSeconds * Scale(percent));
            }
            Assert.That(ticks, Is.EqualTo(expected));
        }

        [Test]
        public void Pause_OrderStampedOnCurrentTick_RunsOnResume_SameHashAsWithoutPause()
        {
            // Session en pause : 40 ticks à vitesse normale, une seconde de pause pendant laquelle un ordre est donné, reprise.
            Fight paused = new Fight();
            var replay = new Replay(new ReplayHeader(1, 7, 9, 100));
            var runner = new SimRunner(paused.Sim, new CommandQueue(), TicksPerSecond);
            runner.StartRecording(replay);
            SimSpeed speed = Rules().CreateSpeed(solo: true);
            var clock = new TickClock(TicksPerSecond, maxTicksPerFrame: 5);
            Play(runner, clock, speed, frames: 120);
            Assert.That(paused.Sim.CurrentTick, Is.EqualTo(40));
            Assert.That(speed.TogglePause(), Is.True);
            FVec2 before = paused.Sim.Soldiers.PositionOf(0);
            long stamp = paused.Sim.CurrentTick;
            runner.Queue.Enqueue(InfantryCommands.Move(stamp, 0, 0, paused.Uid(0), NavigationTests.Cell(100, 140), Gait.Walk));
            Play(runner, clock, speed, frames: 60);
            Assert.That(paused.Sim.CurrentTick, Is.EqualTo(stamp), "en pause : aucun tick joué");
            Assert.That(paused.Sim.Soldiers.PositionOf(0), Is.EqualTo(before), "l'ordre attend la reprise");
            Assert.That(runner.Queue.Count, Is.EqualTo(1));
            speed.TogglePause();
            int resumed = 0;
            while (resumed == 0)
            {
                resumed = clock.Advance(FrameSeconds * Scale(speed.Percent));
                for (int t = 0; t < resumed; t++)
                {
                    runner.Step();
                    if (paused.Sim.CurrentTick == stamp + 1)
                    {
                        Assert.That(runner.Queue.Count, Is.Zero, "joué au premier tick de la reprise");
                        Assert.That(paused.Sim.Orders!.CurrentOf(0), Is.EqualTo(OrderKind.Move));
                    }
                }
            }
            speed.TrySet(400);
            while (paused.Sim.CurrentTick < 300)
            {
                Play(runner, clock, speed, frames: 1);
            }
            runner.RunUntil(400);
            runner.StopRecording();

            // Même session sans pause : même ordre au même tick. La pause et le ralenti ne changent rien à la simulation.
            Fight straight = new Fight();
            var queue = new CommandQueue();
            queue.Enqueue(InfantryCommands.Move(stamp, 0, 0, straight.Uid(0), NavigationTests.Cell(100, 140), Gait.Walk));
            new SimRunner(straight.Sim, queue, TicksPerSecond).RunUntil(400);
            Assert.That(paused.Sim.Hash(), Is.EqualTo(straight.Sim.Hash()));

            ReplayVerdict verdict = SimRunner.Verify(replay, new Fight().Sim, 1, 7);
            Assert.That(verdict.Status, Is.EqualTo(ReplayStatus.Ok), "replay de la session avec pause identique bit à bit");
        }

        /// <summary>Facteur de temps de la vue (Time.timeScale dans Unity) pour une vitesse en pourcentage.</summary>
        private static double Scale(int percent) => percent / (double)SimSpeed.NormalPercent;

        private static void Play(SimRunner runner, TickClock clock, SimSpeed speed, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                int ticks = clock.Advance(FrameSeconds * Scale(speed.Percent));
                for (int t = 0; t < ticks; t++)
                {
                    runner.Step();
                }
            }
        }

        /// <summary>Escarmouche : quatre soldats par camp à 60 m, tir à volonté (ordres, visibilité, combat, moral).</summary>
        private sealed class Fight
        {
            private const string Kar = "weapon.ger.kar98k";

            public Fight()
            {
                TacticalMap map = NavigationTests.Grass();
                var weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: weapons,
                    seed: 9, morale: MoraleTests.Rules());
                for (int k = 0; k < 8; k++)
                {
                    int i = Sim.Soldiers.Add(1, k % 2, 0, NavigationTests.Cell(100 + ((k / 2) * 3), 100 + ((k % 2) * 60)), Fix.Zero, 100);
                    Sim.Visibility!.SetSide(i, k % 2);
                    Sim.Fire!.SetWeapon(i, weapons.IndexOf(Kar));
                }
            }

            public InfantrySimulation Sim { get; }

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);
        }
    }
}
