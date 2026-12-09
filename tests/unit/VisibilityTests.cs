// T-S4-02 : tests d'acceptation de la visibilité et du brouillard, écrits depuis la roadmap (S4) avant le code :
// « Chaque soldat remplit une jauge de repérage 0 à 1 par ennemi potentiel, vitesse selon distance, couverture, mouvement,
// tir et météo ; l'ennemi est visible quand la jauge atteint 1 et le reste 3 s après. Lignes de vue par parcours de grille
// avec hauteur d'œil 1,6 m debout, 0,5 m couché. Brouillard par camp sur une grille de 2 m. » Piège du sprint : « le
// brouillard doit rester déterministe : aucune dépendance à l'ordre des soldats ».
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class VisibilityTests
    {
        private const int Tps = 20;

        private static string Text => NavigationTests.RepoFile("data", "base", "units", "visibility.json");

        internal static VisibilityRules Rules(string? text = null) =>
            VisibilityRules.Load(new StrictJsonReader(), text ?? Text, "visibility.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static Fix M(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private sealed class World
        {
            private long _tick;

            public World(TacticalMap? map = null, int capacity = 16)
            {
                Map = map ?? NavigationTests.Grass();
                Soldiers = new Soldiers(capacity);
                Vision = new Visibility(Soldiers, Map, new DerivedLayers(Map, null, null), Rules(), 2);
            }

            public TacticalMap Map { get; }

            public Soldiers Soldiers { get; }

            public Visibility Vision { get; }

            public int Add(FVec2 at, int side)
            {
                int i = Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Vision.SetSide(i, side);
                return i;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Vision.Step(_tick++);
                }
            }

            /// <summary>Ticks jusqu'à ce que <paramref name="side"/> voie <paramref name="target"/> (ou −1).</summary>
            public int TicksUntil(int side, int target, bool visible, int max = 600)
            {
                for (int t = 0; t < max; t++)
                {
                    if (Vision.IsVisibleTo(side, target) == visible)
                    {
                        return t;
                    }
                    Run(1);
                }
                return -1;
            }
        }

        [Test]
        public void Rules_FromData_MatchRoadmap()
        {
            VisibilityRules r = Rules();
            Assert.That(r.EyeHeight(Posture.Standing), Is.EqualTo(M(1.6)));
            Assert.That(r.EyeHeight(Posture.Prone), Is.EqualTo(M(0.5)));
            Assert.That(r.HoldTicks, Is.EqualTo(3 * Tps));
            Assert.That(r.FogCellSize, Is.EqualTo(2));
            Assert.That(r.SpotRate(Fix.Zero), Is.GreaterThan(r.SpotRate((Fix)50)));
            Assert.That(r.SpotRate((Fix)50), Is.GreaterThan(r.SpotRate((Fix)200)));
            Assert.That(r.SpotRate(r.MaxRange + Fix.One), Is.EqualTo(Fix.Zero));
            Assert.That(r.WeatherIndexOf("weather.clear"), Is.EqualTo(0));
        }

        [TestCase("\"certainty\"", "\"inconnue\": 1, \"certainty\"")]
        [TestCase("{\"range_m\": 0, \"per_s\": 4}", "{\"range_m\": 5, \"per_s\": 4}")]
        [TestCase("{\"range_m\": 400, \"per_s\": 0}", "{\"range_m\": 400, \"per_s\": 0.1}")]
        [TestCase("\"fog_cell_m\": 2", "\"fog_cell_m\": 0")]
        public void Rules_InvalidData_Rejected(string from, string to) =>
            Assert.Throws<JsonDataException>(() => Rules(Text.Replace(from, to)));

        [Test]
        public void Rate_Factors_CoverMovementFiringWeather()
        {
            VisibilityRules r = Rules();
            Fix d = (Fix)50;
            Fix open = r.Rate(d, CoverLevel.None, false, false, false, 0);
            Assert.That(open, Is.EqualTo(r.SpotRate(d)));
            Assert.That(r.Rate(d, CoverLevel.Light, false, false, false, 0), Is.LessThan(open));
            Assert.That(r.Rate(d, CoverLevel.Heavy, false, false, false, 0), Is.LessThan(r.Rate(d, CoverLevel.Light, false, false, false, 0)));
            Assert.That(r.Rate(d, CoverLevel.None, true, false, false, 0), Is.GreaterThan(open));
            Assert.That(r.Rate(d, CoverLevel.None, false, true, false, 0), Is.GreaterThan(open));
            Assert.That(r.Rate(d, CoverLevel.None, false, false, true, 0), Is.LessThan(open));
            Assert.That(r.Rate(d, CoverLevel.None, false, false, false, r.WeatherIndexOf("weather.fog")), Is.LessThan(open));
        }

        [Test]
        public void Gauge_FillsFromZero_VisibleExactlyAtOne()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(150, 100), 1);
            Fix previous = Fix.Zero;
            int ticks = 0;
            while (!w.Vision.IsVisibleTo(0, b))
            {
                Assert.That(w.Vision.Gauge(a, b), Is.LessThan(Fix.One));
                w.Run(1);
                Assert.That(w.Vision.Gauge(a, b), Is.GreaterThanOrEqualTo(previous));
                previous = w.Vision.Gauge(a, b);
                Assert.That(++ticks, Is.LessThan(400));
            }
            Assert.That(w.Vision.Gauge(a, b), Is.EqualTo(Fix.One));
            Assert.That(w.Vision.Spots(a, b) && w.Vision.Spots(b, a), Is.True);
            // Vitesse de la courbe à 50 m : jauge pleine en 1 / rate secondes, à un pas de mise à jour près.
            double expected = Tps / (w.Vision.Rules.SpotRate((Fix)50).Raw / 4294967296.0);
            Assert.That(ticks, Is.InRange(expected - w.Vision.Rules.UpdateTicks, expected + w.Vision.Rules.UpdateTicks));
        }

        [Test]
        public void Distance_CloserSpottedSooner_BeyondMaxRangeNever()
        {
            int Spot(int dx)
            {
                var w = new World();
                w.Add(Cell(50, 100), 0);
                int b = w.Add(Cell(50 + dx, 100), 1);
                return w.TicksUntil(0, b, true);
            }
            Assert.That(Spot(25), Is.LessThan(Spot(100)));
            Assert.That(Spot(100), Is.LessThan(Spot(200)));
            Assert.That(Spot(450), Is.EqualTo(-1));
        }

        [Test]
        public void Movement_MovingTargetSpottedSooner()
        {
            var still = new World();
            still.Add(Cell(100, 100), 0);
            int s = still.Add(Cell(200, 100), 1);
            var moving = new World();
            moving.Add(Cell(100, 100), 0);
            int m = moving.Add(Cell(200, 100), 1);
            moving.Soldiers.SetVelocity(m, new FVec2(Fix.Zero, Fix.FromRatio(1, 20)));
            Assert.That(moving.TicksUntil(0, m, true), Is.LessThan(still.TicksUntil(0, s, true)));
        }

        [Test]
        public void Hold_StaysVisibleThreeSecondsAfterLineOfSightLost()
        {
            var w = new World();
            w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(130, 100), 1);
            Assert.That(w.TicksUntil(0, b, true), Is.GreaterThanOrEqualTo(0));
            w.Run(10);
            w.Soldiers.SetPosition(b, Cell(100, 500)); // hors de portée : plus de ligne de vue
            int lost = w.TicksUntil(0, b, false);
            int u = w.Vision.Rules.UpdateTicks;
            Assert.That(lost, Is.InRange(3 * Tps - u, 3 * Tps + u));
            Assert.That(w.Vision.Gauge(0, b), Is.EqualTo(Fix.Zero));
        }

        [TestCase(Posture.Standing, Posture.Standing, true)]
        [TestCase(Posture.Prone, Posture.Prone, false)]
        [TestCase(Posture.Standing, Posture.Prone, false)]
        [TestCase(Posture.Crouched, Posture.Crouched, false)]
        public void LineOfSight_RidgeOf120Cm_DependsOnEyeHeight(Posture a, Posture b, bool expected)
        {
            TacticalMap map = NavigationTests.Grass();
            for (int y = 0; y < map.Height; y++)
            {
                map.SetHeight(125, y, 120);
            }
            var w = new World(map);
            int i = w.Add(Cell(100, 100), 0);
            int j = w.Add(Cell(150, 100), 1);
            w.Soldiers.SetPosture(i, a);
            w.Soldiers.SetPosture(j, b);
            Assert.That(w.Vision.HasLineOfSight(i, j), Is.EqualTo(expected));
            Assert.That(w.Vision.HasLineOfSight(j, i), Is.EqualTo(expected));
            w.Run(200);
            Assert.That(w.Vision.IsVisibleTo(0, j), Is.EqualTo(expected));
        }

        [Test]
        public void LineOfSight_VisionBlockerCell_Blocks()
        {
            TacticalMap map = NavigationTests.Grass();
            map.SetBlockers(125, 100, BlockerFlags.Vision);
            var w = new World(map);
            int i = w.Add(Cell(100, 100), 0);
            int j = w.Add(Cell(150, 100), 1);
            int k = w.Add(Cell(150, 110), 1);
            Assert.That(w.Vision.HasLineOfSight(i, j), Is.False);
            Assert.That(w.Vision.HasLineOfSight(i, k), Is.True);
        }

        [Test]
        public void Fog_PerSideOnTwoMetreGrid()
        {
            TacticalMap map = NavigationTests.Grass();
            for (int y = 90; y <= 110; y++)
            {
                map.SetHeight(120, y, 1000); // mur de terre de 10 m
            }
            var w = new World(map);
            w.Add(Cell(100, 100), 0);
            w.Add(Cell(400, 400), 1);
            w.Run(w.Vision.Rules.FogUpdateTicks); // chaque camp recalculé une fois
            FogOfWar fog = w.Vision.Fog;
            Assert.That(fog.Width, Is.EqualTo(map.Width / 2));
            Assert.That(fog.IsVisible(0, Cell(100, 120)), Is.True);
            Assert.That(fog.IsVisible(1, Cell(100, 120)), Is.False);
            Assert.That(fog.IsVisible(0, Cell(140, 100)), Is.False, "derrière le mur");
            Assert.That(fog.IsVisible(0, Cell(100, 100 + 130)), Is.False, "au-delà de la portée");
            Assert.That(fog.IsVisible(1, Cell(400, 420)), Is.True);
        }

        [Test]
        public void Determinism_IndependentOfSoldierOrder()
        {
            (FVec2 at, int side)[] layout =
            {
                (Cell(100, 100), 0), (Cell(104, 130), 0), (Cell(160, 100), 1), (Cell(230, 120), 1), (Cell(100, 260), 1),
            };
            var forward = new World();
            var backward = new World();
            foreach ((FVec2 at, int side) in layout)
            {
                forward.Add(at, side);
            }
            for (int k = layout.Length - 1; k >= 0; k--)
            {
                backward.Add(layout[k].at, layout[k].side);
            }
            int n = layout.Length;
            for (int step = 0; step < 6; step++)
            {
                forward.Run(7);
                backward.Run(7);
                for (int a = 0; a < n; a++)
                {
                    for (int b = 0; b < n; b++)
                    {
                        Assert.That(backward.Vision.Gauge(n - 1 - a, n - 1 - b), Is.EqualTo(forward.Vision.Gauge(a, b)));
                    }
                    Assert.That(backward.Vision.IsVisibleTo(0, n - 1 - a), Is.EqualTo(forward.Vision.IsVisibleTo(0, a)));
                }
                for (int y = 0; y < 512; y += 2)
                {
                    for (int x = 0; x < 512; x += 2)
                    {
                        Assert.That(backward.Vision.Fog.IsVisible(1, Cell(x, y)), Is.EqualTo(forward.Vision.Fog.IsVisible(1, Cell(x, y))));
                    }
                }
            }
        }

        [Test]
        public void Snapshot_RoundTrip_ContinuesIdentically()
        {
            var w = new World();
            w.Add(Cell(100, 100), 0);
            w.Add(Cell(160, 100), 1);
            w.Run(23);
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            w.Vision.Save(writer);
            writer.Complete();
            var copy = new Visibility(w.Soldiers, w.Map, new DerivedLayers(w.Map, null, null), Rules(), 2);
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            copy.Load(reader);
            reader.ReadEnd();
            Assert.That(Hash(copy), Is.EqualTo(Hash(w.Vision)));
            for (long t = 23; t < 80; t++)
            {
                w.Vision.Step(t);
                copy.Step(t);
                Assert.That(Hash(copy), Is.EqualTo(Hash(w.Vision)));
            }
            Assert.That(copy.IsVisibleTo(0, 1), Is.True);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var w = new World();
            for (int k = 0; k < 8; k++)
            {
                w.Add(Cell(100 + (k * 3), 100), k % 2);
            }
            w.Run(40);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(100);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void InfantrySimulation_WithVisibility_HashAndSnapshot()
        {
            TacticalMap map = NavigationTests.Grass();
            var layers = new DerivedLayers(map, null, null);
            var sim = new InfantrySimulation(map, layers, Array.Empty<byte>(), NavigationTests.Movement(), 4, visibility: Rules());
            Assert.That(sim.Visibility, Is.Not.Null);
            sim.Soldiers.Add(1, 0, 0, Cell(100, 100), Fix.Zero, 100);
            int b = sim.Soldiers.Add(1, 1, 0, Cell(140, 100), Fix.Zero, 100);
            sim.Visibility!.SetSide(b, 1);
            for (int t = 0; t < 30; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(sim.Visibility.IsVisibleTo(0, b), Is.True);
            var stream = new MemoryStream();
            sim.Save(stream);
            var copy = new InfantrySimulation(map, layers, Array.Empty<byte>(), NavigationTests.Movement(), 4, visibility: Rules());
            stream.Position = 0;
            copy.Load(stream);
            Assert.That(copy.Hash(), Is.EqualTo(sim.Hash()));
            sim.Tick(ReadOnlySpan<Command>.Empty);
            copy.Tick(ReadOnlySpan<Command>.Empty);
            Assert.That(copy.Hash(), Is.EqualTo(sim.Hash()));
        }

        private static ulong Hash(Visibility v)
        {
            var h = new StateHasher();
            v.WriteHash(h);
            return h.Digest();
        }
    }
}
