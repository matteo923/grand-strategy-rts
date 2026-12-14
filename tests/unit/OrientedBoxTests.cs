// T-S5-02 : tests d'acceptation de la boîte orientée (Core.Math), écrits depuis la spécification du ticket : boîtes
// orientées pour la coque et la tourelle (cap autour de la verticale), lancer de rayon (segment paramétré par t dans
// [0, 1]) qui rend l'entrée, la sortie et la face d'entrée ; aucun dépassement de Fix sur un tir à 2 000 m.
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class OrientedBoxTests
    {
        private static Fix F(int v) => (Fix)v;

        private static Fix R(int num, int den) => Fix.FromRatio(num, den);

        private static FVec3 V(Fix x, Fix y, Fix z) => new FVec3(x, y, z);

        private static FVec3 V(int x, int y, int z) => new FVec3(F(x), F(y), F(z));

        // Boîte de 4 × 2 × 2 m centrée en (10, 0, 1), cap nul : X local = +X monde.
        private static OrientedBox Box(Fix yaw) => new OrientedBox(V(10, 0, 1), V(2, 1, 1), yaw);

        private static void Near(Fix actual, Fix expected, string what) =>
            Assert.That(Fix.Abs(actual - expected), Is.LessThanOrEqualTo(R(1, 1000)), what + " : " + actual + " au lieu de " + expected);

        [Test]
        public void IntersectSegment_AxeX_EntreParLaFaceArriereLocale()
        {
            bool hit = Box(Fix.Zero).IntersectSegment(V(0, 0, 1), V(20, 0, 1), out Fix enter, out Fix exit, out BoxFace face);
            Assert.That(hit, Is.True);
            Near(enter, R(8, 20), "entrée");
            Near(exit, R(12, 20), "sortie");
            Assert.That(face, Is.EqualTo(BoxFace.NegativeX));
        }

        [Test]
        public void IntersectSegment_SensInverse_EntreParLaFaceAvant()
        {
            Box(Fix.Zero).IntersectSegment(V(20, 0, 1), V(0, 0, 1), out Fix enter, out _, out BoxFace face);
            Near(enter, R(8, 20), "entrée");
            Assert.That(face, Is.EqualTo(BoxFace.PositiveX));
        }

        [Test]
        public void IntersectSegment_CapQuartDeTour_FaceGaucheLocale()
        {
            // Cap π/2 : X local = +Y monde, Y local (gauche) = -X monde. Un tir vers +X vient de -X monde = +Y local.
            bool hit = Box(Fix.HalfPi).IntersectSegment(V(0, 0, 1), V(20, 0, 1), out Fix enter, out _, out BoxFace face);
            Assert.That(hit, Is.True);
            Near(enter, R(9, 20), "entrée (demi-largeur 1 m le long de X monde)");
            Assert.That(face, Is.EqualTo(BoxFace.PositiveY));
        }

        [Test]
        public void IntersectSegment_TirPlongeant_FaceDuHaut()
        {
            bool hit = Box(Fix.Zero).IntersectSegment(V(10, 0, 10), V(10, 0, 0), out Fix enter, out _, out BoxFace face);
            Assert.That(hit, Is.True);
            Near(enter, R(8, 10), "entrée");
            Assert.That(face, Is.EqualTo(BoxFace.PositiveZ));
        }

        [Test]
        public void IntersectSegment_ACote_TropCourt_OuParallele_Manque()
        {
            OrientedBox box = Box(Fix.Zero);
            Assert.That(box.IntersectSegment(V(0, 3, 1), V(20, 3, 1), out _, out _, out _), Is.False, "à côté");
            Assert.That(box.IntersectSegment(V(0, 0, 1), V(7, 0, 1), out _, out _, out _), Is.False, "trop court");
            Assert.That(box.IntersectSegment(V(0, 0, 3), V(20, 0, 3), out _, out _, out _), Is.False, "parallèle au-dessus");
            Assert.That(box.IntersectSegment(V(0, 5, 1), V(20, -5, 1), out _, out _, out _), Is.True, "diagonale par le centre");
        }

        [Test]
        public void IntersectSegment_DepartDedans_EntreeNulleSansFace()
        {
            bool hit = Box(Fix.Zero).IntersectSegment(V(10, 0, 1), V(20, 0, 1), out Fix enter, out Fix exit, out BoxFace face);
            Assert.That(hit, Is.True);
            Assert.That(enter, Is.EqualTo(Fix.Zero));
            Near(exit, R(2, 10), "sortie");
            Assert.That(face, Is.EqualTo(BoxFace.Inside));
        }

        [Test]
        public void IntersectSegment_TirA2000m_SansDepassement()
        {
            var box = new OrientedBox(V(1000, 500, 1), V(F(3), R(3, 2), F(1)), R(7, 10));
            FVec3 from = V(F(-1000), R(4991, 10), F(1)), to = V(1000, 500, 1);
            Assert.That(box.IntersectSegment(from, to, out Fix enter, out _, out BoxFace face), Is.True);
            Assert.That(enter, Is.GreaterThan(R(99, 100)).And.LessThan(Fix.One));
            Assert.That(face, Is.Not.EqualTo(BoxFace.Inside));
        }

        [Test]
        public void ToLocalEtToWorld_SontInverses_EtContains()
        {
            OrientedBox box = Box(R(3, 5));
            FVec3 p = V(R(105, 10), R(5, 10), R(15, 10));
            FVec3 back = box.ToWorld(box.ToLocal(p));
            Near(back.X, p.X, "x");
            Near(back.Y, p.Y, "y");
            Near(back.Z, p.Z, "z");
            Assert.That(box.Contains(V(10, 0, 1)), Is.True);
            Assert.That(box.Contains(V(10, 0, 3)), Is.False);
        }
    }
}
