// T-S2-02 : tests d'acceptation des décors et bâtiments posés sur la carte, écrits depuis la spécification du ticket :
// un décor a un type, une position, une orientation et des points de vie ; couverture, hauteur et drapeaux viennent
// de son type ; un bâtiment porte des points de vie par segment. Valeurs de test : voir PropDataTests.
using System;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Props;

namespace Tests.Unit
{
    [TestFixture]
    public class PropLayerTests
    {
        private static DataRegistry<PropDefinition> Types() =>
            PropDefinition.Load(new StrictJsonReader(), PropDataTests.Props, "props.json");

        private static DataRegistry<BuildingDefinition> BuildingTypes() =>
            BuildingDefinition.Load(new StrictJsonReader(), PropDataTests.Buildings, "buildings.json");

        private static FVec2 At(int x, int y) => new FVec2((Fix)x, (Fix)y);

        [Test]
        public void Add_Decor_TypePositionOrientationEtPointsDeVieDuType()
        {
            DataRegistry<PropDefinition> types = Types();
            var layer = new PropLayer(types, 4);
            int wall = types.IndexOf("prop.wall");
            int i = layer.Add(wall, At(10, 20), Fix.HalfPi);
            Assert.That(i, Is.EqualTo(0));
            Assert.That(layer.Count, Is.EqualTo(1));
            Assert.That(layer.TypeOf(i), Is.EqualTo(wall));
            Assert.That(layer.PositionOf(i), Is.EqualTo(At(10, 20)));
            Assert.That(layer.OrientationOf(i), Is.EqualTo(Fix.HalfPi));
            Assert.That(layer.HitPointsOf(i), Is.EqualTo(400));
            Assert.That(layer.IsDestroyed(i), Is.False);
        }

        [Test]
        public void Add_Decor_CouvertureHauteurEtDrapeauxDuType()
        {
            DataRegistry<PropDefinition> types = Types();
            var layer = new PropLayer(types, 4);
            int bush = layer.Add(types.IndexOf("prop.bush"), At(1, 1), Fix.Zero);
            Assert.That(layer.CoverOf(bush), Is.EqualTo(CoverLevel.Light));
            Assert.That(layer.HeightCmOf(bush), Is.EqualTo(150));
            Assert.That(layer.BlockersOf(bush), Is.EqualTo(BlockerFlags.Vision));
        }

        [Test]
        public void Add_OrientationHorsDeZeroADeuxPi_Refusee()
        {
            var layer = new PropLayer(Types(), 4);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Add(0, At(1, 1), Fix.TwoPi));
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Add(0, At(1, 1), -Fix.One));
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Add(3, At(1, 1), Fix.Zero));
            Assert.That(layer.Count, Is.Zero);
        }

        [Test]
        public void Add_CapaciteAtteinte_Refuse()
        {
            var layer = new PropLayer(Types(), 1);
            layer.Add(0, At(1, 1), Fix.Zero);
            Assert.Throws<InvalidOperationException>(() => layer.Add(0, At(2, 2), Fix.Zero));
        }

        [Test]
        public void ApplyDamage_JusquaZero_DetruitEtBorneAZero()
        {
            DataRegistry<PropDefinition> types = Types();
            var layer = new PropLayer(types, 4);
            int post = layer.Add(types.IndexOf("prop.post"), At(1, 1), Fix.Zero);
            Assert.That(layer.ApplyDamage(post, 3), Is.False);
            Assert.That(layer.HitPointsOf(post), Is.EqualTo(2));
            Assert.That(layer.ApplyDamage(post, 10), Is.True);
            Assert.That(layer.HitPointsOf(post), Is.Zero);
            Assert.That(layer.IsDestroyed(post), Is.True);
            Assert.That(layer.ApplyDamage(post, 1), Is.False, "un décor déjà détruit ne l'est pas une seconde fois");
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.ApplyDamage(post, -1));
        }

        [Test]
        public void WriteHash_MemesDecorsMemesDegats_MemeHash_SinonDifferent()
        {
            ulong Hash(int damage)
            {
                var layer = new PropLayer(Types(), 8);
                layer.Add(0, At(3, 4), Fix.Pi);
                layer.Add(2, At(5, 6), Fix.Zero);
                layer.ApplyDamage(1, damage);
                var hasher = new StateHasher();
                layer.WriteHash(hasher);
                return hasher.Digest();
            }
            Assert.That(Hash(1), Is.EqualTo(Hash(1)));
            Assert.That(Hash(2), Is.Not.EqualTo(Hash(1)));
        }

        [Test]
        public void Building_Add_PointsDeVieParSegmentDuType()
        {
            DataRegistry<BuildingDefinition> types = BuildingTypes();
            var layer = new BuildingLayer(types, 2);
            int b = layer.Add(0, At(100, 50), Fix.Pi);
            Assert.That(layer.TypeOf(b), Is.Zero);
            Assert.That(layer.PositionOf(b), Is.EqualTo(At(100, 50)));
            Assert.That(layer.OrientationOf(b), Is.EqualTo(Fix.Pi));
            Assert.That(layer.SegmentCountOf(b), Is.EqualTo(4));
            Assert.That(layer.SegmentHitPointsOf(b, 0), Is.EqualTo(900));
            Assert.That(layer.SegmentHitPointsOf(b, 3), Is.EqualTo(200));
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.SegmentHitPointsOf(b, 4));
        }

        [Test]
        public void Building_ApplySegmentDamage_SeulCeSegmentTouche()
        {
            var layer = new BuildingLayer(BuildingTypes(), 2);
            int first = layer.Add(0, At(100, 50), Fix.Zero);
            int second = layer.Add(0, At(200, 50), Fix.Zero);
            Assert.That(layer.ApplySegmentDamage(second, 3, 150), Is.False);
            Assert.That(layer.SegmentHitPointsOf(second, 3), Is.EqualTo(50));
            Assert.That(layer.ApplySegmentDamage(second, 3, 60), Is.True);
            Assert.That(layer.IsSegmentDestroyed(second, 3), Is.True);
            Assert.That(layer.SegmentHitPointsOf(second, 0), Is.EqualTo(900));
            Assert.That(layer.SegmentHitPointsOf(first, 3), Is.EqualTo(200));
        }

        [Test]
        public void Building_FenetresDeGarnison_SeulesCellesDesMursDebout()
        {
            var layer = new BuildingLayer(BuildingTypes(), 1);
            int b = layer.Add(0, At(100, 50), Fix.Zero);
            Assert.That(layer.UsableWindowCountOf(b), Is.EqualTo(3));
            layer.ApplySegmentDamage(b, 0, 900);
            Assert.That(layer.UsableWindowCountOf(b), Is.EqualTo(1));
        }

        [Test]
        public void Building_WriteHash_DependDesPointsDeVieDesSegments()
        {
            ulong Hash(int segment)
            {
                var layer = new BuildingLayer(BuildingTypes(), 1);
                layer.Add(0, At(1, 2), Fix.Zero);
                layer.ApplySegmentDamage(0, segment, 10);
                var hasher = new StateHasher();
                layer.WriteHash(hasher);
                return hasher.Digest();
            }
            Assert.That(Hash(1), Is.EqualTo(Hash(1)));
            Assert.That(Hash(2), Is.Not.EqualTo(Hash(1)));
        }
    }
}
