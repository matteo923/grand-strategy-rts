// T-S3-07 (partie b) : tests d'acceptation de la démo de S3, écrits depuis la spécification du ticket : 40 soldats en 4
// escouades, affichés à 60 images par seconde avec une simulation à 20 Hz (interpolation entre deux ticks), animation
// pilotée par l'état de simulation. DemoBattle (sans UnityEngine), sur la vraie simulation de S3.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Selection;
using Game.Presentation.Units;
using NUnit.Framework;
using Sim.Tactical.MapGen;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class DemoBattleTests
    {
        private const long FrameMicroseconds = 16_667; // 60 images par seconde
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

        private static string ReadData(string relative) => File.ReadAllText(Path.Combine(Root(), "data", relative));

        private static SoldierViewStyle Style()
        {
            string path = Path.Combine(Root(), "data", SoldierViewStyle.DataPath);
            return SoldierViewStyle.Load(Reader.Parse(File.ReadAllText(path), path), SoldierViewStyle.DefaultId);
        }

        // Carte de la démo générée une fois (~0,4 s) puis partagée : la bataille ne modifie pas la carte.
        private static readonly Lazy<GeneratedMap> DemoMap = new Lazy<GeneratedMap>(() => DemoBattle.Create(Reader, ReadData, Style()).Generated);

        private static DemoBattle Battle() => DemoBattle.Create(Reader, ReadData, Style(), DemoMap.Value);

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static FVec2 At(double x, double y) => new FVec2(F(x), F(y));

        private static double D(Fix f) => f.Raw / 4294967296.0;

        /// <summary>Point franchissable à <paramref name="dx"/> m à l'est de <paramref name="soldier"/> (le plus proche).</summary>
        private static FVec2 Goal(DemoBattle b, int soldier, double dx)
        {
            FVec2 p = b.Soldiers.PositionOf(soldier);
            return b.NearestWalkable(At(D(p.X) + dx, D(p.Y)));
        }

        [Test]
        public void Demo_FortySoldiersInFourSquads_OnWalkableGroundAndDeterministic()
        {
            DemoBattle a = DemoBattle.Create(Reader, ReadData, Style()); // carte générée ici : chemin complet depuis data/
            Assert.That(a.Soldiers.Count, Is.EqualTo(40));
            Assert.That(a.Formations.Count, Is.EqualTo(4));
            for (int s = 0; s < a.Soldiers.Count; s++)
            {
                FVec2 p = a.Soldiers.PositionOf(s);
                int cell = (int)D(p.Y) * a.Map.Width + (int)D(p.X);
                Assert.That(a.Grid.WeightAt(cell), Is.GreaterThan(0), $"soldat {s} sur une cellule franchissable");
            }
            Assert.That(a.Formations.FormationOf(0), Is.Not.EqualTo(a.Formations.FormationOf(39)));

            DemoBattle b = Battle();
            foreach (DemoBattle w in new[] { a, b })
            {
                w.Submit(Order.Move(w.Soldiers.UidOf(0), Goal(w, 0, 40), false));
                w.Runner.RunUntil(100);
            }
            Assert.That(a.Hash(), Is.EqualTo(b.Hash()), "même démo, mêmes ordres : même hash");
            Assert.That(a.Soldiers.PositionOf(0), Is.Not.EqualTo(Battle().Soldiers.PositionOf(0)), "l'ordre a déplacé le chef");
        }

        [Test]
        public void Demo_SixtyFramesPerSecond_SmoothMotionFromTwentyHertz()
        {
            DemoBattle b = Battle();
            int leader = 0;
            b.Submit(Order.Move(b.Soldiers.UidOf(leader), Goal(b, leader, 60), false));
            const int frames = 240; // 4 s à 60 images/s
            var xs = new float[frames];
            var ys = new float[frames];
            int ticks = 0;
            for (int f = 0; f < frames; f++)
            {
                ticks += b.Advance(FrameMicroseconds);
                b.Frames.Sample(leader, b.Alpha, out xs[f], out ys[f], out _);
            }
            Assert.That(ticks, Is.InRange(79, 80), "20 ticks par seconde pendant 4 s");

            // En marche établie (de 1 à 3 s), chaque image avance : sans interpolation, deux images sur trois seraient figées.
            float min = float.MaxValue, max = 0f;
            for (int f = 61; f < 180; f++)
            {
                float step = (float)Math.Sqrt(((xs[f] - xs[f - 1]) * (xs[f] - xs[f - 1])) + ((ys[f] - ys[f - 1]) * (ys[f] - ys[f - 1])));
                min = Math.Min(min, step);
                max = Math.Max(max, step);
            }
            Assert.That(min, Is.GreaterThan(0f), "aucune image figée");
            Assert.That(max, Is.LessThan(min * 2f), "pas régulier d'une image à l'autre");
        }

        [Test]
        public void Demo_AnimationDrivenBySimulation_WalkRunCrouchThenIdle()
        {
            DemoBattle b = Battle();
            var anim = new SoldierAnimator(b.Soldiers.Capacity, Style());
            int leader = 0;
            void Play(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    b.Runner.Step();
                    anim.StepAll(b.Soldiers, b.Movement, 0.05f);
                }
            }

            Play(1);
            Assert.That(anim.StateOf(leader), Is.EqualTo(SoldierAnimState.Idle));
            b.Submit(Order.Move(b.Soldiers.UidOf(leader), Goal(b, leader, 30), false));
            Play(10);
            Assert.That(anim.StateOf(leader), Is.EqualTo(SoldierAnimState.Walk));
            b.Submit(Order.MoveFast(b.Soldiers.UidOf(leader), Goal(b, leader, 30), false));
            Play(10);
            Assert.That(anim.StateOf(leader), Is.EqualTo(SoldierAnimState.Run));
            b.Submit(Order.Sneak(b.Soldiers.UidOf(leader), Goal(b, leader, 30), false));
            Play(10);
            Assert.That(anim.StateOf(leader), Is.EqualTo(SoldierAnimState.CrouchWalk));
            b.Submit(Order.Hold(b.Soldiers.UidOf(leader), false));
            Play(20);
            Assert.That(anim.StateOf(leader), Is.EqualTo(SoldierAnimState.CrouchIdle).Or.EqualTo(SoldierAnimState.Idle));
        }

        [Test]
        public void Demo_ImplementsTacticalSceneForTheSelectionInterface()
        {
            ITacticalScene scene = Battle();
            Assert.That(scene.Soldiers.Count, Is.EqualTo(40));
            Assert.That(scene.Navigator, Is.Not.Null);
            Assert.That(scene.Map.Width, Is.GreaterThan(0));
        }

        [Test]
        public void ViewFrame_NoAllocation()
        {
            DemoBattle b = Battle();
            var anim = new SoldierAnimator(b.Soldiers.Capacity, Style());
            b.Advance(FrameMicroseconds);
            anim.StepAll(b.Soldiers, b.Movement, 1f / 60);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 60; f++)
            {
                anim.StepAll(b.Soldiers, b.Movement, 1f / 60);
                for (int s = 0; s < b.Frames.Count; s++)
                {
                    b.Frames.Sample(s, b.Alpha, out _, out _, out _);
                    _ = anim.PoseOf(s);
                }
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0), "image sans allocation");
        }

        [Test]
        public void DemoBattle_HasNoUnityEngine()
        {
            string path = Path.Combine(Root(), "unity", "Assets", "Game.Presentation", "Units", "DemoBattle.cs");
            Assert.That(File.ReadAllText(path), Does.Not.Contain("UnityEngine"));
        }
    }
}
