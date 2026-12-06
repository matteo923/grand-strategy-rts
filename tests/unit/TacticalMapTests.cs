using System;
using NUnit.Framework;
using Sim.Tactical.Map;

namespace Tests.Unit
{
    /// <summary>
    /// Tests d'acceptation de T-S2-01 (roadmap, ch. 6) : grille de 1 m × 1 m en tableaux, hauteur entière en
    /// centimètres, sol sur un octet (9 types), humidité sur un octet, obstacles en masque de bits,
    /// cartes de 512×512 à 1 024×1 024.
    /// </summary>
    [TestFixture]
    public class TacticalMapTests
    {
        [TestCase(512, 512)]
        [TestCase(1024, 1024)]
        [TestCase(512, 1024)]
        [TestCase(777, 600)]
        public void Constructor_SizeInRange_AllocatesOneCellPerSquareMetre(int width, int height)
        {
            var map = new TacticalMap(width, height);
            Assert.That(map.Width, Is.EqualTo(width));
            Assert.That(map.Height, Is.EqualTo(height));
            Assert.That(map.CellCount, Is.EqualTo(width * height));
            Assert.That(map.Heights.Length, Is.EqualTo(width * height));
            Assert.That(map.Grounds.Length, Is.EqualTo(width * height));
            Assert.That(map.Wetness.Length, Is.EqualTo(width * height));
            Assert.That(map.Blockers.Length, Is.EqualTo(width * height));
        }

        [TestCase(511, 512)]
        [TestCase(512, 511)]
        [TestCase(1025, 512)]
        [TestCase(512, 1025)]
        [TestCase(0, 0)]
        [TestCase(-512, 512)]
        public void Constructor_SizeOutOfRange_Throws(int width, int height)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TacticalMap(width, height));
        }

        [Test]
        public void Bounds_MatchSpecification()
        {
            Assert.That(TacticalMap.MinSize, Is.EqualTo(512));
            Assert.That(TacticalMap.MaxSize, Is.EqualTo(1024));
        }

        [Test]
        public void Constructor_NewMap_IsFlatDryGrassWithoutBlockers()
        {
            var map = new TacticalMap(512, 512);
            for (int i = 0; i < map.CellCount; i++)
            {
                if (map.Heights[i] != 0 || map.Grounds[i] != GroundType.Grass || map.Wetness[i] != 0
                    || map.Blockers[i] != BlockerFlags.None)
                {
                    Assert.Fail($"cellule {i} non initialisée");
                }
            }
        }

        [Test]
        public void GroundType_HasNineSpecifiedKindsOnOneByte()
        {
            Assert.That(Enum.GetUnderlyingType(typeof(GroundType)), Is.EqualTo(typeof(byte)));
            Assert.That(Enum.GetNames(typeof(GroundType)), Is.EqualTo(new[]
            {
                "Grass", "Road", "Mud", "Snow", "Sand", "Rock", "ShallowWater", "DeepWater", "Cobblestone",
            }));
            Assert.That((byte)GroundType.Grass, Is.EqualTo(0));
            Assert.That((byte)GroundType.Cobblestone, Is.EqualTo(8));
        }

        [Test]
        public void BlockerFlags_IsBitMaskOnOneByte()
        {
            Assert.That(Enum.GetUnderlyingType(typeof(BlockerFlags)), Is.EqualTo(typeof(byte)));
            Assert.That(typeof(BlockerFlags).IsDefined(typeof(FlagsAttribute), false), Is.True);
            Assert.That(BlockerFlags.Movement & BlockerFlags.Vision, Is.EqualTo(BlockerFlags.None));
        }

        [Test]
        public void Index_IsRowMajor()
        {
            var map = new TacticalMap(600, 512);
            Assert.That(map.Index(0, 0), Is.EqualTo(0));
            Assert.That(map.Index(1, 0), Is.EqualTo(1));
            Assert.That(map.Index(0, 1), Is.EqualTo(600));
            Assert.That(map.Index(599, 511), Is.EqualTo(600 * 512 - 1));
        }

        [Test]
        public void SetHeight_Centimetres_ReadBackAtSameCellOnly()
        {
            var map = new TacticalMap(512, 512);
            map.SetHeight(10, 20, 123456);
            map.SetHeight(11, 20, -350);
            Assert.That(map.GetHeight(10, 20), Is.EqualTo(123456));
            Assert.That(map.GetHeight(11, 20), Is.EqualTo(-350));
            Assert.That(map.GetHeight(10, 21), Is.EqualTo(0));
            Assert.That(map.Heights[map.Index(10, 20)], Is.EqualTo(123456));
        }

        [Test]
        public void SetGround_EveryKind_ReadBack()
        {
            var map = new TacticalMap(512, 512);
            foreach (GroundType g in Enum.GetValues(typeof(GroundType)))
            {
                map.SetGround((int)g, 3, g);
                Assert.That(map.GetGround((int)g, 3), Is.EqualTo(g));
            }
        }

        [Test]
        public void SetGround_UndefinedValue_Throws()
        {
            var map = new TacticalMap(512, 512);
            Assert.Throws<ArgumentOutOfRangeException>(() => map.SetGround(0, 0, (GroundType)9));
            Assert.That(map.GetGround(0, 0), Is.EqualTo(GroundType.Grass));
        }

        [Test]
        public void SetWetness_FullByteRange_ReadBack()
        {
            var map = new TacticalMap(512, 512);
            map.SetWetness(5, 5, 255);
            map.SetWetness(6, 5, 1);
            Assert.That(map.GetWetness(5, 5), Is.EqualTo(255));
            Assert.That(map.GetWetness(6, 5), Is.EqualTo(1));
        }

        [Test]
        public void SetBlockers_CombinedFlags_ReadBackAsMask()
        {
            var map = new TacticalMap(512, 512);
            map.SetBlockers(7, 8, BlockerFlags.Movement | BlockerFlags.Vision);
            map.SetBlockers(8, 8, BlockerFlags.Vision);
            Assert.That(map.GetBlockers(7, 8), Is.EqualTo(BlockerFlags.Movement | BlockerFlags.Vision));
            Assert.That(map.GetBlockers(8, 8) & BlockerFlags.Movement, Is.EqualTo(BlockerFlags.None));
            Assert.That(map.GetBlockers(8, 8) & BlockerFlags.Vision, Is.EqualTo(BlockerFlags.Vision));
        }

        [Test]
        public void Spans_WriteThroughToMap()
        {
            var map = new TacticalMap(512, 512);
            int i = map.Index(100, 200);
            map.Heights[i] = 42;
            map.Grounds[i] = GroundType.Snow;
            map.Wetness[i] = 9;
            map.Blockers[i] = BlockerFlags.Movement;
            Assert.That(map.GetHeight(100, 200), Is.EqualTo(42));
            Assert.That(map.GetGround(100, 200), Is.EqualTo(GroundType.Snow));
            Assert.That(map.GetWetness(100, 200), Is.EqualTo(9));
            Assert.That(map.GetBlockers(100, 200), Is.EqualTo(BlockerFlags.Movement));
        }

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(512, 0)]
        [TestCase(0, 512)]
        public void Accessors_OutOfBounds_Throw(int x, int y)
        {
            var map = new TacticalMap(512, 512);
            Assert.That(map.InBounds(x, y), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => map.Index(x, y));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.GetHeight(x, y));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.SetGround(x, y, GroundType.Road));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.GetWetness(x, y));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.SetBlockers(x, y, BlockerFlags.Vision));
        }

        [Test]
        public void InBounds_Corners_True()
        {
            var map = new TacticalMap(512, 600);
            Assert.That(map.InBounds(0, 0), Is.True);
            Assert.That(map.InBounds(511, 599), Is.True);
            Assert.That(map.InBounds(512, 599), Is.False);
        }
    }
}
