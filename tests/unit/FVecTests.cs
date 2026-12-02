// T-S1-02 : tests d'acceptation de FVec2, FVec3 et FBounds2, écrits depuis la spécification du ticket.
using System;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class FVecTests
    {
        private static Fix F(int v) => (Fix)v;

        private static Fix R(long n, long d) => Fix.FromRatio(n, d);

        [Test]
        public void FVec2_Operateurs_ComposanteParComposante()
        {
            var a = new FVec2(F(3), F(-4));
            var b = new FVec2(R(1, 2), F(2));
            Assert.That(a + b, Is.EqualTo(new FVec2(R(7, 2), F(-2))));
            Assert.That(a - b, Is.EqualTo(new FVec2(R(5, 2), F(-6))));
            Assert.That(-a, Is.EqualTo(new FVec2(F(-3), F(4))));
            Assert.That(a * F(2), Is.EqualTo(new FVec2(F(6), F(-8))));
            Assert.That(F(2) * a, Is.EqualTo(new FVec2(F(6), F(-8))));
            Assert.That(a / F(2), Is.EqualTo(new FVec2(R(3, 2), F(-2))));
            Assert.That(FVec2.Zero, Is.EqualTo(new FVec2(Fix.Zero, Fix.Zero)));
            Assert.That(a != b && a == new FVec2(F(3), F(-4)), Is.True);
        }

        [Test]
        public void FVec2_ProduitsEtLongueurs_Exacts()
        {
            var a = new FVec2(F(3), F(-4));
            var b = new FVec2(F(2), F(5));
            Assert.That(FVec2.Dot(a, b), Is.EqualTo(F(-14)));
            Assert.That(FVec2.Cross(a, b), Is.EqualTo(F(23)));
            Assert.That(FVec2.Cross(b, a), Is.EqualTo(F(-23)));
            Assert.That(a.LengthSquared, Is.EqualTo(F(25)));
            Assert.That(a.Length, Is.EqualTo(F(5)));
            Assert.That(FVec2.DistanceSquared(a, b), Is.EqualTo(F(82)));
        }

        [Test]
        public void FVec2_Normalized_LongueurUnAEpsilonPres_ZeroResteZero()
        {
            FVec2 n = new FVec2(F(300), F(-400)).Normalized();
            Assert.That(Fix.Abs(n.Length - Fix.One).Raw, Is.LessThanOrEqualTo(4L));
            Assert.That(Fix.Abs(n.X - R(3, 5)).Raw, Is.LessThanOrEqualTo(2L));
            Assert.That(FVec2.Zero.Normalized(), Is.EqualTo(FVec2.Zero));
        }

        [Test]
        public void FVec3_Operateurs_ProduitsEtLongueurs()
        {
            var a = new FVec3(F(1), F(2), F(2));
            var b = new FVec3(F(-3), F(0), R(1, 2));
            Assert.That(a + b, Is.EqualTo(new FVec3(F(-2), F(2), R(5, 2))));
            Assert.That(a - b, Is.EqualTo(new FVec3(F(4), F(2), R(3, 2))));
            Assert.That(-a * F(3), Is.EqualTo(new FVec3(F(-3), F(-6), F(-6))));
            Assert.That(a / F(2), Is.EqualTo(new FVec3(R(1, 2), F(1), F(1))));
            Assert.That(FVec3.Dot(a, b), Is.EqualTo(F(-2)));
            Assert.That(a.LengthSquared, Is.EqualTo(F(9)));
            Assert.That(a.Length, Is.EqualTo(F(3)));
            var x = new FVec3(F(1), F(0), F(0));
            var y = new FVec3(F(0), F(1), F(0));
            Assert.That(FVec3.Cross(x, y), Is.EqualTo(new FVec3(F(0), F(0), F(1))));
            Assert.That(FVec3.Cross(a, b), Is.EqualTo(new FVec3(F(1), R(-13, 2), F(6))));
            Assert.That(FVec3.Dot(FVec3.Cross(a, b), a), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void FVec_ToString_CultureInvariante()
        {
            Assert.That(new FVec2(R(1, 2), F(-3)).ToString(), Is.EqualTo("(0.5000000000, -3.0000000000)"));
            Assert.That(new FVec3(F(1), F(0), R(-1, 4)).ToString(), Is.EqualTo("(1.0000000000, 0.0000000000, -0.2500000000)"));
        }

        [Test]
        public void FBounds2_FromPoints_OrdonneLesBornes()
        {
            FBounds2 b = FBounds2.FromPoints(new FVec2(F(4), F(-1)), new FVec2(F(-2), F(3)));
            Assert.That(b.Min, Is.EqualTo(new FVec2(F(-2), F(-1))));
            Assert.That(b.Max, Is.EqualTo(new FVec2(F(4), F(3))));
            Assert.That(b.Size, Is.EqualTo(new FVec2(F(6), F(4))));
            Assert.Throws<ArgumentException>(() => new FBounds2(new FVec2(F(1), F(0)), new FVec2(F(0), F(0))));
        }

        [Test]
        public void FBounds2_ContainsEtIntersects_BordsInclus()
        {
            FBounds2 b = FBounds2.FromPoints(new FVec2(F(0), F(0)), new FVec2(F(2), F(2)));
            Assert.That(b.Contains(new FVec2(F(1), F(1))), Is.True);
            Assert.That(b.Contains(new FVec2(F(2), F(0))), Is.True);
            Assert.That(b.Contains(new FVec2(F(2) + Fix.Epsilon, F(1))), Is.False);
            Assert.That(b.Intersects(FBounds2.FromPoints(new FVec2(F(2), F(2)), new FVec2(F(3), F(3)))), Is.True);
            Assert.That(b.Intersects(FBounds2.FromPoints(new FVec2(F(1), F(-5)), new FVec2(F(1), F(5)))), Is.True);
            Assert.That(b.Intersects(FBounds2.FromPoints(new FVec2(F(3), F(0)), new FVec2(F(4), F(1)))), Is.False);
            Assert.That(b.Intersects(FBounds2.FromPoints(new FVec2(F(0), F(-2)), new FVec2(F(1), -Fix.Epsilon))), Is.False);
        }

        [Test]
        public void FBounds2_EncapsulateEtUnion_PlusPetiteBoiteEnglobante()
        {
            FBounds2 b = FBounds2.FromPoints(new FVec2(F(0), F(0)), new FVec2(F(1), F(1)));
            FBounds2 e = b.Encapsulate(new FVec2(F(-3), F(5)));
            Assert.That(e, Is.EqualTo(FBounds2.FromPoints(new FVec2(F(-3), F(0)), new FVec2(F(1), F(5)))));
            Assert.That(b.Encapsulate(new FVec2(R(1, 2), R(1, 2))), Is.EqualTo(b));
            FBounds2 u = FBounds2.Union(b, FBounds2.FromPoints(new FVec2(F(4), F(-2)), new FVec2(F(5), F(0))));
            Assert.That(u, Is.EqualTo(FBounds2.FromPoints(new FVec2(F(0), F(-2)), new FVec2(F(5), F(1)))));
        }
    }
}
