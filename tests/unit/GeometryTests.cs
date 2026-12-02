// T-S1-02 : tests d'acceptation de Geometry (segment-segment, segment-cercle, point dans polygone)
// et de GridTraversal (DDA d'Amanatides-Woo), écrits depuis la spécification du ticket.
using System.Collections.Generic;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class GeometryTests
    {
        private static Fix F(int v) => (Fix)v;

        private static Fix R(long n, long d) => Fix.FromRatio(n, d);

        private static FVec2 V(int x, int y) => new FVec2(F(x), F(y));

        [Test]
        public void SegmentSegment_Croisement_ParametreSurAB()
        {
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(4, 4), V(0, 4), V(4, 0), out Fix t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 2)));
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(4, 0), V(1, -1), V(1, 3), out t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 4)));
        }

        [Test]
        public void SegmentSegment_ExtremiteTouchee_Intersecte()
        {
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 0), V(2, 0), V(2, 5), out Fix t), Is.True);
            Assert.That(t, Is.EqualTo(Fix.One));
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 0), V(1, 0), V(1, 5), out t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 2)));
        }

        [Test]
        public void SegmentSegment_DisjointsOuParalleles_Faux()
        {
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 0), V(3, -1), V(3, 1), out _), Is.False);
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 0), V(0, 1), V(2, 1), out _), Is.False);
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 2), V(2, 0), new FVec2(R(11, 10), R(9, 10)), out _), Is.False);
        }

        [Test]
        public void SegmentSegment_Colineaires_PremierContactSurAB()
        {
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(4, 0), V(6, 0), V(2, 0), out Fix t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 2)));
            Assert.That(Geometry.SegmentSegment(V(1, 0), V(3, 0), V(0, 0), V(5, 0), out t), Is.True);
            Assert.That(t, Is.EqualTo(Fix.Zero));
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(2, 0), V(3, 0), V(5, 0), out _), Is.False);
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(0, 0), V(-1, 0), V(1, 0), out t), Is.True);
            Assert.That(Geometry.SegmentSegment(V(0, 0), V(0, 0), V(-1, 1), V(1, 1), out _), Is.False);
        }

        [Test]
        public void SegmentCircle_Traverse_ParametreDEntree()
        {
            Assert.That(Geometry.SegmentCircle(V(-10, 0), V(10, 0), V(0, 0), F(5), out Fix t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 4)));
            Assert.That(Geometry.SegmentCircle(V(10, 3), V(-10, 3), V(0, 0), F(5), out t), Is.True);
            Assert.That(t, Is.EqualTo(R(3, 10)));
        }

        [Test]
        public void SegmentCircle_DepartDedansOuTangent_Intersecte()
        {
            Assert.That(Geometry.SegmentCircle(V(1, 1), V(20, 20), V(0, 0), F(5), out Fix t), Is.True);
            Assert.That(t, Is.EqualTo(Fix.Zero));
            Assert.That(Geometry.SegmentCircle(V(-5, 5), V(5, 5), V(0, 0), F(5), out t), Is.True);
            Assert.That(t, Is.EqualTo(R(1, 2)));
            Assert.That(Geometry.SegmentCircle(V(2, 0), V(2, 0), V(0, 0), F(5), out t), Is.True);
        }

        [Test]
        public void SegmentCircle_Manque_Faux()
        {
            Assert.That(Geometry.SegmentCircle(V(-10, 6), V(10, 6), V(0, 0), F(5), out _), Is.False);
            Assert.That(Geometry.SegmentCircle(V(-10, 0), V(-6, 0), V(0, 0), F(5), out _), Is.False);
            Assert.That(Geometry.SegmentCircle(V(6, 0), V(10, 0), V(0, 0), F(5), out _), Is.False);
            Assert.That(Geometry.SegmentCircle(V(6, 0), V(6, 0), V(0, 0), F(5), out _), Is.False);
        }

        [Test]
        public void SegmentCircle_GrandesCoordonnees_SansDepassement()
        {
            Assert.That(Geometry.SegmentCircle(V(-20000, 1), V(20000, 1), V(15000, 0), F(2), out Fix t), Is.True);
            Assert.That(Fix.Abs(t - (R(35000, 40000) - R(17320508, 40000 * 10000000L))).Raw, Is.LessThan(1L << 12));
        }

        [Test]
        public void PointInPolygon_Concave_IntérieurExtérieurEtBord()
        {
            // Polygone en U : creux entre x = 1 et x = 2 au-dessus de y = 1.
            FVec2[] u = { V(0, 0), V(3, 0), V(3, 3), V(2, 3), V(2, 1), V(1, 1), V(1, 3), V(0, 3) };
            Assert.That(Geometry.PointInPolygon(new FVec2(R(1, 2), R(5, 2)), u), Is.True);
            Assert.That(Geometry.PointInPolygon(new FVec2(R(3, 2), R(1, 2)), u), Is.True);
            Assert.That(Geometry.PointInPolygon(new FVec2(R(3, 2), R(5, 2)), u), Is.False);
            Assert.That(Geometry.PointInPolygon(V(4, 1), u), Is.False);
            Assert.That(Geometry.PointInPolygon(V(-1, 3), u), Is.False);
            Assert.That(Geometry.PointInPolygon(V(0, 0), u), Is.True);
            Assert.That(Geometry.PointInPolygon(new FVec2(R(3, 2), F(1)), u), Is.True);
            Assert.That(Geometry.PointInPolygon(new FVec2(F(3), R(1, 3)), u), Is.True);
            Assert.That(Geometry.PointInPolygon(V(1, 2), u), Is.True);
            Assert.That(Geometry.PointInPolygon(V(0, 0), new FVec2[0]), Is.False);
        }

        [Test]
        public void PointInPolygon_SommetAlaHauteurDuPoint_PasDeDoubleComptage()
        {
            FVec2[] losange = { V(0, -2), V(2, 0), V(0, 2), V(-2, 0) };
            Assert.That(Geometry.PointInPolygon(V(-5, 0), losange), Is.False);
            Assert.That(Geometry.PointInPolygon(V(1, 0), losange), Is.True);
            Assert.That(Geometry.PointInPolygon(V(3, 0), losange), Is.False);
        }

        private static List<(int, int)> Parcours(FVec2 from, FVec2 to, Fix cellSize)
        {
            var cells = new List<(int, int)>();
            var walk = new GridTraversal(from, to, cellSize);
            while (walk.MoveNext())
            {
                cells.Add((walk.X, walk.Y));
            }
            return cells;
        }

        [Test]
        public void GridTraversal_Horizontal_CellulesDansLOrdre()
        {
            Assert.That(Parcours(new FVec2(R(1, 2), R(1, 2)), new FVec2(R(7, 2), R(1, 2)), Fix.One),
                Is.EqualTo(new[] { (0, 0), (1, 0), (2, 0), (3, 0) }));
            Assert.That(Parcours(new FVec2(R(-1, 2), R(-3, 2)), new FVec2(R(-1, 2), R(-3, 2)), Fix.One),
                Is.EqualTo(new[] { (-1, -2) }));
        }

        [Test]
        public void GridTraversal_Oblique_CellulesTraverseesSeulement()
        {
            Assert.That(Parcours(new FVec2(R(1, 2), R(1, 2)), new FVec2(R(5, 2), R(3, 2)), Fix.One),
                Is.EqualTo(new[] { (0, 0), (1, 0), (1, 1), (2, 1) }));
            Assert.That(Parcours(new FVec2(R(5, 2), R(1, 4)), new FVec2(R(-1, 2), R(5, 4)), Fix.One),
                Is.EqualTo(new[] { (2, 0), (1, 0), (0, 0), (0, 1), (-1, 1) }));
        }

        [Test]
        public void GridTraversal_PassageParUnCoin_XAvantY()
        {
            Assert.That(Parcours(new FVec2(R(1, 2), R(1, 2)), new FVec2(R(3, 2), R(3, 2)), Fix.One),
                Is.EqualTo(new[] { (0, 0), (1, 0), (1, 1) }));
        }

        [Test]
        public void GridTraversal_TailleDeCellule_CoordonneesDivisees()
        {
            Assert.That(Parcours(V(1, 1), V(9, 1), F(4)), Is.EqualTo(new[] { (0, 0), (1, 0), (2, 0) }));
            Assert.That(Parcours(new FVec2(F(3) - Fix.Epsilon, F(0)), new FVec2(F(3), F(0)), F(3)),
                Is.EqualTo(new[] { (0, 0), (1, 0) }));
        }
    }
}
