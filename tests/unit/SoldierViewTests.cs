// T-S3-07 : tests d'acceptation de la vue des soldats, écrits depuis la spécification du ticket : machine d'états
// d'animation pilotée par l'état de simulation (état, posture, allure), interpolation entre deux ticks pour afficher
// 60 images par seconde avec une simulation à 20 Hz. La logique est dans la présentation, sans Unity.
using System;
using System.IO;
using Core.Data;
using Game.Presentation.Infantry;
using NUnit.Framework;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SoldierViewTests
    {
        private const double Tick = 1.0 / 20;
        private const double Frame = 1.0 / 60;

        private static string RepoFile(params string[] parts)
        {
            DirectoryInfo? dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "data", "base")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            string[] all = new string[parts.Length + 1];
            all[0] = dir!.FullName;
            Array.Copy(parts, 0, all, 1, parts.Length);
            return File.ReadAllText(Path.Combine(all));
        }

        private static SoldierAnimationSettings Settings(string? find = null, string? replace = null)
        {
            string text = RepoFile("data", "base", "render", "soldier_animation.json");
            if (find != null)
            {
                Assert.That(text, Does.Contain(find));
                text = text.Replace(find, replace);
            }
            return SoldierAnimationSettings.Load(new StrictJsonReader(), text, "soldier_animation.json");
        }

        // ---- Horloge : 60 images par seconde, 20 ticks par seconde ----

        [Test]
        public void TickClock_SixtyFramesPerSecond_RunsTwentyTicksAndThreeFramesPerTick()
        {
            var clock = new TickClock(20, maxTicksPerFrame: 5);
            int ticks = 0;
            var perFrame = new int[60];
            for (int f = 0; f < 60; f++)
            {
                perFrame[f] = clock.Advance(Frame);
                ticks += perFrame[f];
            }
            Assert.That(ticks, Is.EqualTo(20), "une seconde à 60 images = 20 ticks");
            Assert.That(perFrame, Has.All.InRange(0, 1), "jamais deux ticks dans une image à 60 Hz");
        }

        [Test]
        public void TickClock_AlphaStaysInUnitIntervalAndTakesThreeValuesPerTick()
        {
            var clock = new TickClock(20, maxTicksPerFrame: 5);
            var seen = new System.Collections.Generic.SortedSet<int>();
            for (int f = 0; f < 600; f++)
            {
                clock.Advance(Frame);
                Assert.That(clock.Alpha, Is.InRange(0.0, 1.0));
                seen.Add((int)Math.Round(clock.Alpha * 3) % 3);
            }
            Assert.That(seen, Is.EquivalentTo(new[] { 0, 1, 2 }), "alpha ≈ 0, 1/3, 2/3 : trois images distinctes par tick");
        }

        [Test]
        public void TickClock_LongFrame_IsCappedWithoutCatchUpSpiral()
        {
            var clock = new TickClock(20, maxTicksPerFrame: 5);
            Assert.That(clock.Advance(2.0), Is.EqualTo(5), "pas plus de 5 ticks par image");
            Assert.That(clock.Alpha, Is.InRange(0.0, 1.0));
            Assert.That(clock.Advance(Frame), Is.LessThanOrEqualTo(1), "le retard est abandonné, pas rattrapé");
        }

        [Test]
        public void TickClock_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TickClock(0, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TickClock(20, 0));
            var clock = new TickClock(20, 5);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1));
        }

        // ---- Interpolation entre deux ticks ----

        [Test]
        public void Interpolator_ConstantSpeed_SixtyFpsPositionsStrictlyIncreaseWithoutJumpOrOvershoot()
        {
            // Un soldat à 1,4 m/s (marche) : 0,07 m par tick. À 60 images/s, chaque image doit avancer (pas de saccade
            // à 20 Hz) d'environ 1,4 / 60 m, sans jamais dépasser la position du dernier tick.
            var clock = new TickClock(20, 5);
            var view = new TickInterpolator(1, snapDistanceM: 3f);
            float simX = 0f;
            view.Reset(0, simX, 0f, 0f, 0f);
            float last = -1f;
            for (int f = 0; f < 120; f++)
            {
                int ticks = clock.Advance(Frame);
                for (int t = 0; t < ticks; t++)
                {
                    simX += 0.07f;
                    view.Commit(0, simX, 0f, 0f, 0f);
                }
                view.Sample(0, (float)clock.Alpha, out float x, out _, out _, out _);
                if (f > 3)
                {
                    Assert.That(x, Is.GreaterThan(last), $"image {f} : la position doit avancer à chaque image");
                    Assert.That(x - last, Is.EqualTo(1.4f / 60f).Within(0.006f), $"image {f} : pas régulier");
                }
                Assert.That(x, Is.LessThanOrEqualTo(simX + 1e-5f), "jamais d'extrapolation au-delà du tick courant");
                last = x;
            }
        }

        [Test]
        public void Interpolator_Endpoints_AreThePreviousAndCurrentTicks()
        {
            var view = new TickInterpolator(2, snapDistanceM: 3f);
            view.Reset(1, 1f, 2f, 3f, 0f);
            view.Commit(1, 2f, 4f, 1f, 0f);
            view.Sample(1, 0f, out float x0, out float y0, out float z0, out _);
            view.Sample(1, 1f, out float x1, out float y1, out float z1, out _);
            view.Sample(1, 0.5f, out float xm, out float ym, out float zm, out _);
            Assert.That(new[] { x0, y0, z0 }, Is.EqualTo(new[] { 1f, 2f, 3f }));
            Assert.That(new[] { x1, y1, z1 }, Is.EqualTo(new[] { 2f, 4f, 1f }));
            Assert.That(new[] { xm, ym, zm }, Is.EqualTo(new[] { 1.5f, 3f, 2f }));
        }

        [Test]
        public void Interpolator_FacingTurnsByShortestArcAcrossZero()
        {
            var view = new TickInterpolator(1, snapDistanceM: 3f);
            float a = (float)(2 * Math.PI) - 0.1f; // 359° environ
            view.Reset(0, 0f, 0f, 0f, a);
            view.Commit(0, 0f, 0f, 0f, 0.1f);
            view.Sample(0, 0.5f, out _, out _, out _, out float facing);
            double wrapped = ((facing % (2 * Math.PI)) + (2 * Math.PI)) % (2 * Math.PI);
            Assert.That(Math.Min(wrapped, (2 * Math.PI) - wrapped), Is.LessThan(1e-4), "à mi-chemin : 0, pas π");
        }

        [Test]
        public void Interpolator_JumpBeyondSnapDistance_IsShownAtOnce()
        {
            var view = new TickInterpolator(1, snapDistanceM: 3f);
            view.Reset(0, 0f, 0f, 0f, 0f);
            view.Commit(0, 10f, 0f, 0f, 0f); // téléportation (chargement d'un snapshot, entrée en garnison…)
            view.Sample(0, 0.25f, out float x, out _, out _, out _);
            Assert.That(x, Is.EqualTo(10f), "aucun glissement à travers la carte");
        }

        [Test]
        public void Interpolator_SpeedIsHorizontalDistancePerSecond()
        {
            var view = new TickInterpolator(1, snapDistanceM: 3f);
            view.Reset(0, 0f, 5f, 0f, 0f);
            view.Commit(0, 0.09f, 9f, 0.12f, 0f); // 0,15 m à plat par tick, la hauteur ne compte pas
            Assert.That(view.SpeedOf(0, (float)Tick), Is.EqualTo(3f).Within(1e-4f));
        }

        // ---- Machine d'états d'animation ----

        private static SoldierAnimator Animator(int count = 1) => new SoldierAnimator(count, Settings());

        private static void Run(SoldierAnimator a, int i, SoldierState s, Posture p, Gait g, float speed, double seconds)
        {
            for (double t = 0; t < seconds - 1e-9; t += Frame)
            {
                a.Update(i, s, p, g, speed, (float)Frame);
            }
        }

        [TestCase(SoldierState.Idle, Posture.Standing, Gait.Walk, 0f, SoldierAnimState.Idle)]
        [TestCase(SoldierState.Moving, Posture.Standing, Gait.Walk, 1.4f, SoldierAnimState.Walk)]
        [TestCase(SoldierState.Moving, Posture.Standing, Gait.Run, 3.0f, SoldierAnimState.Run)]
        [TestCase(SoldierState.Idle, Posture.Crouched, Gait.Walk, 0f, SoldierAnimState.CrouchIdle)]
        [TestCase(SoldierState.Moving, Posture.Crouched, Gait.Run, 0.9f, SoldierAnimState.CrouchMove)]
        [TestCase(SoldierState.Idle, Posture.Prone, Gait.Walk, 0f, SoldierAnimState.ProneIdle)]
        [TestCase(SoldierState.Moving, Posture.Prone, Gait.Walk, 0.5f, SoldierAnimState.Crawl)]
        [TestCase(SoldierState.Aiming, Posture.Standing, Gait.Walk, 0f, SoldierAnimState.Aim)]
        [TestCase(SoldierState.Firing, Posture.Crouched, Gait.Walk, 0f, SoldierAnimState.Fire)]
        [TestCase(SoldierState.Reloading, Posture.Prone, Gait.Walk, 0f, SoldierAnimState.Reload)]
        [TestCase(SoldierState.Wounded, Posture.Standing, Gait.Walk, 0f, SoldierAnimState.Wounded)]
        [TestCase(SoldierState.Dead, Posture.Standing, Gait.Walk, 0f, SoldierAnimState.Dying)]
        public void Update_SimulationState_SelectsAnimation(SoldierState s, Posture p, Gait g, float speed, SoldierAnimState expected)
        {
            SoldierAnimator a = Animator();
            Run(a, 0, s, p, g, speed, 0.1);
            Assert.That(a.StateOf(0), Is.EqualTo(expected));
        }

        [Test]
        public void Update_Death_FallsThenStaysDeadWhateverTheInputs()
        {
            SoldierAnimator a = Animator();
            SoldierAnimationSettings s = Settings();
            Run(a, 0, SoldierState.Moving, Posture.Standing, Gait.Run, 3f, 0.5);
            Run(a, 0, SoldierState.Dead, Posture.Standing, Gait.Walk, 0f, s.DeathSeconds * 0.5);
            Assert.That(a.StateOf(0), Is.EqualTo(SoldierAnimState.Dying));
            Assert.That(a.FallOf(0), Is.GreaterThan(0f).And.LessThan(1f), "chute en cours");
            Run(a, 0, SoldierState.Dead, Posture.Standing, Gait.Walk, 0f, s.DeathSeconds);
            Assert.That(a.StateOf(0), Is.EqualTo(SoldierAnimState.Dead));
            Assert.That(a.FallOf(0), Is.EqualTo(1f));
            Run(a, 0, SoldierState.Moving, Posture.Standing, Gait.Run, 3f, 1.0);
            Assert.That(a.StateOf(0), Is.EqualTo(SoldierAnimState.Dead), "la mort est définitive (T-S3-01)");
        }

        [Test]
        public void Update_ShortStopBelowGrace_KeepsWalkingThenGoesIdle()
        {
            // Un soldat poussé par la séparation s'arrête un tick : pas de clignotement marche/repos.
            SoldierAnimator a = Animator();
            SoldierAnimationSettings s = Settings();
            Run(a, 0, SoldierState.Moving, Posture.Standing, Gait.Walk, 1.4f, 0.5);
            Run(a, 0, SoldierState.Idle, Posture.Standing, Gait.Walk, 0f, s.StopGraceSeconds * 0.5);
            Assert.That(a.StateOf(0), Is.EqualTo(SoldierAnimState.Walk));
            Run(a, 0, SoldierState.Idle, Posture.Standing, Gait.Walk, 0f, s.StopGraceSeconds + 0.1);
            Assert.That(a.StateOf(0), Is.EqualTo(SoldierAnimState.Idle));
        }

        [Test]
        public void Update_StepPhaseFollowsDistanceWalked_NoFootSliding()
        {
            SoldierAnimator a = Animator(2);
            SoldierAnimationSettings s = Settings();
            Run(a, 0, SoldierState.Moving, Posture.Standing, Gait.Walk, 1.4f, 0.1);
            Run(a, 1, SoldierState.Moving, Posture.Standing, Gait.Walk, 0.7f, 0.1);
            float p0 = a.CyclesOf(0), p1 = a.CyclesOf(1);
            Run(a, 0, SoldierState.Moving, Posture.Standing, Gait.Walk, 1.4f, 1.0);
            Run(a, 1, SoldierState.Moving, Posture.Standing, Gait.Walk, 0.7f, 1.0);
            Assert.That(a.CyclesOf(0) - p0, Is.EqualTo(1.4f / s.WalkStrideM).Within(0.05f), "un cycle par foulée parcourue");
            Assert.That(a.CyclesOf(1) - p1, Is.EqualTo(0.7f / s.WalkStrideM).Within(0.05f), "deux fois moins vite, deux fois moins de pas");
        }

        [Test]
        public void Update_Posture_HeightBlendsToTargetOverBlendTime()
        {
            SoldierAnimator a = Animator();
            SoldierAnimationSettings s = Settings();
            Run(a, 0, SoldierState.Idle, Posture.Standing, Gait.Walk, 0f, 1.0);
            Assert.That(a.HeightOf(0), Is.EqualTo(1f).Within(1e-4f));
            Run(a, 0, SoldierState.Idle, Posture.Crouched, Gait.Walk, 0f, s.BlendSeconds * 0.5);
            Assert.That(a.HeightOf(0), Is.LessThan(1f).And.GreaterThan(s.CrouchHeight), "fondu : pas de saut de posture");
            Run(a, 0, SoldierState.Idle, Posture.Crouched, Gait.Walk, 0f, s.BlendSeconds + 0.1);
            Assert.That(a.HeightOf(0), Is.EqualTo(s.CrouchHeight).Within(1e-4f));
            Run(a, 0, SoldierState.Idle, Posture.Prone, Gait.Walk, 0f, s.BlendSeconds + 0.1);
            Assert.That(a.HeightOf(0), Is.EqualTo(s.ProneHeight).Within(1e-4f));
        }

        [Test]
        public void Pose_RunLeansAndBobsMoreThanWalk_IdleIsStill()
        {
            SoldierAnimator a = Animator(3);
            float maxBobWalk = 0f, maxBobRun = 0f, maxBobIdle = 0f;
            for (int f = 0; f < 120; f++)
            {
                a.Update(0, SoldierState.Moving, Posture.Standing, Gait.Walk, 1.4f, (float)Frame);
                a.Update(1, SoldierState.Moving, Posture.Standing, Gait.Run, 3f, (float)Frame);
                a.Update(2, SoldierState.Idle, Posture.Standing, Gait.Walk, 0f, (float)Frame);
                maxBobWalk = Math.Max(maxBobWalk, a.BobOf(0));
                maxBobRun = Math.Max(maxBobRun, a.BobOf(1));
                maxBobIdle = Math.Max(maxBobIdle, a.BobOf(2));
            }
            Assert.That(maxBobRun, Is.GreaterThan(maxBobWalk).And.GreaterThan(0f));
            Assert.That(maxBobWalk, Is.GreaterThan(0f));
            Assert.That(maxBobIdle, Is.EqualTo(0f));
            Assert.That(a.LeanOf(1), Is.GreaterThan(a.LeanOf(0)));
            Assert.That(a.LeanOf(2), Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Update_DoesNotAllocate()
        {
            SoldierAnimator a = Animator(300);
            var view = new TickInterpolator(300, 3f);
            a.Update(0, SoldierState.Moving, Posture.Standing, Gait.Walk, 1f, 0.016f);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++)
            {
                view.Commit(i, i, 0f, 0f, 0f);
                view.Sample(i, 0.5f, out _, out _, out _, out _);
                a.Update(i, SoldierState.Moving, Posture.Standing, Gait.Run, 3f, 0.016f);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        // ---- Données ----

        [Test]
        public void Settings_RepositoryFile_LoadsWithOrderedHeights()
        {
            SoldierAnimationSettings s = Settings();
            Assert.That(s.ProneHeight, Is.LessThan(s.CrouchHeight));
            Assert.That(s.CrouchHeight, Is.LessThan(1f));
            Assert.That(s.WalkStrideM, Is.GreaterThan(0f));
            Assert.That(s.SnapDistanceM, Is.GreaterThan(0f));
        }

        [Test]
        public void Settings_MissingKey_IsRejected()
        {
            Assert.Throws<JsonDataException>(() => Settings("\"death_seconds\"", "\"death_secs\""));
        }
    }
}
