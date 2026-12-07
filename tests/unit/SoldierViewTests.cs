// T-S3-07 : tests d'acceptation de la vue des soldats, écrits depuis la spécification du ticket : capsules, machine d'états
// d'animation pilotée par l'état de simulation, interpolation entre deux ticks pour afficher 60 images par seconde avec une
// simulation à 20 Hz. Logique pure de Game.Presentation.Units (sans UnityEngine), branchée sur la vraie simulation de S3.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Units;
using NUnit.Framework;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SoldierViewTests
    {
        private const float HalfPi = (float)(Math.PI / 2);

        private static readonly IJsonReader Reader = new StrictJsonReader();

        private static string Root()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static SoldierViewStyle Style()
        {
            string path = Path.Combine(Root(), "data", SoldierViewStyle.DataPath);
            return SoldierViewStyle.Load(Reader.Parse(File.ReadAllText(path), path), SoldierViewStyle.DefaultId);
        }

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static FVec2 At(double x, double y) => new FVec2(F(x), F(y));

        [Test]
        public void Style_RepoData_ReadsCapsulesAndDemoOfFortySoldiers()
        {
            SoldierViewStyle s = Style();
            Assert.That(s.RadiusM, Is.GreaterThan(0f));
            Assert.That(s.StandingM, Is.GreaterThan(s.CrouchedM), "debout plus haut qu'accroupi");
            Assert.That(s.CrossfadeSeconds, Is.GreaterThan(0f));
            Assert.That(s.RunBobM, Is.GreaterThan(s.WalkBobM));
            Assert.That(s.MaxTicksPerFrame, Is.GreaterThanOrEqualTo(1));
            Assert.That(s.DemoSquads * s.DemoSquadRoles.Length, Is.EqualTo(40), "démo du sprint : 40 soldats");
            Assert.That(s.DemoSquads, Is.EqualTo(4), "démo du sprint : 4 escouades");
        }

        [Test]
        public void Style_MissingEntry_ErrorWithPosition()
        {
            string path = Path.Combine(Root(), "data", SoldierViewStyle.DataPath);
            JsonValue doc = Reader.Parse(File.ReadAllText(path), path);
            Assert.That(() => SoldierViewStyle.Load(doc, "render.soldier_view.absent"),
                Throws.InstanceOf<JsonDataException>().With.Message.Contains("soldier_view.json"));
        }

        [Test]
        public void SimRunner_TickProgress_FractionOfNextTickElapsed()
        {
            var sim = new ToySimulation(1, 4);
            var runner = new SimRunner(sim, new CommandQueue(), 20);
            Assert.That(runner.TickProgressMillionths, Is.EqualTo(0));
            Assert.That(runner.Advance(25_000, 4), Is.EqualTo(0));
            Assert.That(runner.TickProgressMillionths, Is.EqualTo(500_000), "25 ms à 20 Hz : la moitié d'un tick");
            Assert.That(runner.Advance(37_500, 4), Is.EqualTo(1));
            Assert.That(runner.TickProgressMillionths, Is.EqualTo(250_000));
            Assert.That(runner.Advance(1_000_000, 4), Is.EqualTo(4), "plafond");
            Assert.That(runner.TickProgressMillionths, Is.InRange(0, 999_999), "retard abandonné, fraction gardée");
        }

        [Test]
        public void Frames_Sample_LinearBetweenPreviousAndCurrentTick()
        {
            var soldiers = new Soldiers(4);
            int s = soldiers.Add(0, 0, 0, At(10, 20), Fix.Zero, 100);
            var frames = new TickFrames(4, 5f);
            frames.Capture(soldiers);
            soldiers.SetPosition(s, At(11, 22));
            frames.Capture(soldiers);
            Assert.That(frames.Count, Is.EqualTo(1));

            frames.Sample(s, 0f, out float x0, out float y0, out _);
            frames.Sample(s, 0.25f, out float x1, out float y1, out _);
            frames.Sample(s, 1f, out float x2, out float y2, out _);
            Assert.That(x0, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(y0, Is.EqualTo(20f).Within(1e-4f));
            Assert.That(x1, Is.EqualTo(10.25f).Within(1e-4f));
            Assert.That(y1, Is.EqualTo(20.5f).Within(1e-4f));
            Assert.That(x2, Is.EqualTo(11f).Within(1e-4f));
            Assert.That(y2, Is.EqualTo(22f).Within(1e-4f));
        }

        [Test]
        public void Frames_Facing_TurnsByTheShortestArc()
        {
            var soldiers = new Soldiers(2);
            int s = soldiers.Add(0, 0, 0, At(0, 0), F(Math.PI * 2 * 350 / 360), 100);
            var frames = new TickFrames(2, 5f);
            frames.Capture(soldiers);
            soldiers.SetFacing(s, F(Math.PI * 2 * 10 / 360));
            frames.Capture(soldiers);

            frames.Sample(s, 0.5f, out _, out _, out float facing);
            double wrapped = Math.IEEERemainder(facing, Math.PI * 2);
            Assert.That(wrapped, Is.EqualTo(0).Within(1e-3), "de 350° à 10° par 0°, pas par 180°");
        }

        [Test]
        public void Frames_NewSoldierOrTeleport_ShownAtItsPositionWithoutSliding()
        {
            var soldiers = new Soldiers(4);
            int a = soldiers.Add(0, 0, 0, At(0, 0), Fix.Zero, 100);
            var frames = new TickFrames(4, 5f);
            frames.Capture(soldiers);
            int b = soldiers.Add(0, 0, 0, At(30, 40), Fix.Zero, 100);
            soldiers.SetPosition(a, At(100, 0)); // saut de 100 m en un tick : au-delà de 5 m
            frames.Capture(soldiers);

            frames.Sample(b, 0f, out float bx, out float by, out _);
            Assert.That(bx, Is.EqualTo(30f).Within(1e-4f), "nouveau soldat : pas de glissade depuis l'origine");
            Assert.That(by, Is.EqualTo(40f).Within(1e-4f));
            frames.Sample(a, 0.1f, out float ax, out _, out _);
            Assert.That(ax, Is.EqualTo(100f).Within(1e-4f), "téléportation : la vue saute");
        }

        [Test]
        public void Animator_Classify_FollowsSimulationStatePostureAndGait()
        {
            Assert.That(SoldierAnimator.Classify(SoldierState.Idle, Posture.Standing, Gait.Walk), Is.EqualTo(SoldierAnimState.Idle));
            Assert.That(SoldierAnimator.Classify(SoldierState.Idle, Posture.Crouched, Gait.Run), Is.EqualTo(SoldierAnimState.CrouchIdle));
            Assert.That(SoldierAnimator.Classify(SoldierState.Idle, Posture.Prone, Gait.Walk), Is.EqualTo(SoldierAnimState.ProneIdle));
            Assert.That(SoldierAnimator.Classify(SoldierState.Moving, Posture.Standing, Gait.Walk), Is.EqualTo(SoldierAnimState.Walk));
            Assert.That(SoldierAnimator.Classify(SoldierState.Moving, Posture.Standing, Gait.Run), Is.EqualTo(SoldierAnimState.Run));
            Assert.That(SoldierAnimator.Classify(SoldierState.Moving, Posture.Crouched, Gait.Walk), Is.EqualTo(SoldierAnimState.CrouchWalk));
            Assert.That(SoldierAnimator.Classify(SoldierState.Moving, Posture.Prone, Gait.Run), Is.EqualTo(SoldierAnimState.Crawl));
            Assert.That(SoldierAnimator.Classify(SoldierState.Aiming, Posture.Standing, Gait.Walk), Is.EqualTo(SoldierAnimState.Aim));
            Assert.That(SoldierAnimator.Classify(SoldierState.Firing, Posture.Prone, Gait.Walk), Is.EqualTo(SoldierAnimState.Fire));
            Assert.That(SoldierAnimator.Classify(SoldierState.Reloading, Posture.Crouched, Gait.Walk), Is.EqualTo(SoldierAnimState.Reload));
            Assert.That(SoldierAnimator.Classify(SoldierState.Wounded, Posture.Standing, Gait.Run), Is.EqualTo(SoldierAnimState.Wounded));
            Assert.That(SoldierAnimator.Classify(SoldierState.Dead, Posture.Standing, Gait.Run), Is.EqualTo(SoldierAnimState.Dead));
        }

        [Test]
        public void Animator_Transition_CrossfadesPoseOverTheConfiguredDuration()
        {
            SoldierViewStyle style = Style();
            var anim = new SoldierAnimator(2, style);
            anim.Step(0, SoldierState.Idle, Posture.Standing, Gait.Walk, 1f);
            Assert.That(anim.PoseOf(0).HeightM, Is.EqualTo(style.StandingM).Within(1e-4f));
            Assert.That(anim.PoseOf(0).TiltRad, Is.EqualTo(0f).Within(1e-4f));

            anim.Step(0, SoldierState.Idle, Posture.Crouched, Gait.Walk, style.CrossfadeSeconds / 2);
            Assert.That(anim.StateOf(0), Is.EqualTo(SoldierAnimState.CrouchIdle));
            float mid = anim.PoseOf(0).HeightM;
            Assert.That(mid, Is.LessThan(style.StandingM - 1e-3f).And.GreaterThan(style.CrouchedM + 1e-3f), "fondu en cours");

            anim.Step(0, SoldierState.Idle, Posture.Crouched, Gait.Walk, style.CrossfadeSeconds);
            Assert.That(anim.PoseOf(0).HeightM, Is.EqualTo(style.CrouchedM).Within(1e-4f), "fondu terminé");

            anim.Step(0, SoldierState.Idle, Posture.Prone, Gait.Walk, style.CrossfadeSeconds * 2);
            Assert.That(anim.PoseOf(0).TiltRad, Is.EqualTo(HalfPi).Within(1e-4f), "couché : capsule à l'horizontale");
        }

        [Test]
        public void Animator_Walking_BobsThenStopsAtRest()
        {
            SoldierViewStyle style = Style();
            var anim = new SoldierAnimator(1, style);
            float max = 0f;
            for (int f = 0; f < 120; f++)
            {
                anim.Step(0, SoldierState.Moving, Posture.Standing, Gait.Run, 1f / 60);
                max = Math.Max(max, anim.PoseOf(0).BobM);
            }
            Assert.That(max, Is.EqualTo(style.RunBobM).Within(style.RunBobM * 0.1f), "balancement de course");
            for (int f = 0; f < 60; f++)
            {
                anim.Step(0, SoldierState.Idle, Posture.Standing, Gait.Run, 1f / 60);
            }
            Assert.That(anim.PoseOf(0).BobM, Is.EqualTo(0f).Within(1e-5f), "au repos : immobile");
        }

        [Test]
        public void Animator_Dead_IsFinalAndLying()
        {
            var anim = new SoldierAnimator(1, Style());
            anim.Step(0, SoldierState.Dead, Posture.Standing, Gait.Walk, 5f);
            Assert.That(anim.StateOf(0), Is.EqualTo(SoldierAnimState.Dead));
            Assert.That(anim.PoseOf(0).TiltRad, Is.EqualTo(HalfPi).Within(1e-4f));
            anim.Step(0, SoldierState.Idle, Posture.Standing, Gait.Walk, 5f);
            Assert.That(anim.StateOf(0), Is.EqualTo(SoldierAnimState.Dead), "aucune sortie de l'état mort");
        }

        [Test]
        public void PureViewCode_HasNoUnityEngine()
        {
            string dir = Path.Combine(Root(), "unity", "Assets", "Game.Presentation", "Units");
            foreach (string name in new[] { "SoldierViewStyle.cs", "SoldierAnimState.cs", "SoldierPose.cs", "SoldierAnimator.cs",
                "TickFrames.cs" })
            {
                Assert.That(File.ReadAllText(Path.Combine(dir, name)), Does.Not.Contain("UnityEngine"), name);
            }
        }
    }
}
