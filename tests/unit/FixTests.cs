// T-S1-01 : tests d'acceptation de Fix (Q32.32), écrits depuis la spécification du ticket.
using System;
using System.Numerics;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class FixTests
    {
        private const double Un = 4294967296.0; // 2^32

        private static double D(Fix f) => f.Raw / Un;

        [Test]
        public void Constantes_Q32_32_ValeursBrutesAttendues()
        {
            Assert.That(Fix.One.Raw, Is.EqualTo(1L << 32));
            Assert.That(Fix.Zero.Raw, Is.EqualTo(0L));
            Assert.That(Fix.Epsilon.Raw, Is.EqualTo(1L));
            Assert.That(D(Fix.Pi), Is.EqualTo(System.Math.PI).Within(1.0 / Un));
            Assert.That(D(Fix.HalfPi), Is.EqualTo(System.Math.PI / 2).Within(1.0 / Un));
            Assert.That(D(Fix.TwoPi), Is.EqualTo(System.Math.PI * 2).Within(1.0 / Un));
        }

        [Test]
        public void Conversions_EntierAllerRetour_Exact()
        {
            foreach (int i in new[] { 0, 1, -1, 42, -42, int.MaxValue, int.MinValue })
            {
                Assert.That((int)(Fix)i, Is.EqualTo(i));
            }
            Assert.That(((Fix)7).Raw, Is.EqualTo(7L << 32));
            Assert.That((long)(Fix)(-3), Is.EqualTo(-3L));
        }

        [Test]
        public void Conversions_VersEntier_TronqueVersZero()
        {
            Assert.That((int)Fix.FromRatio(7, 2), Is.EqualTo(3));
            Assert.That((int)Fix.FromRatio(-7, 2), Is.EqualTo(-3));
            Assert.That(Fix.Floor(Fix.FromRatio(-7, 2)), Is.EqualTo((Fix)(-4)));
            Assert.That(Fix.Ceiling(Fix.FromRatio(7, 2)), Is.EqualTo((Fix)4));
        }

        [Test]
        public void Multiplication_ContreBigInteger_ArrondiAuPlusProche()
        {
            var g = new Pcg(12345);
            for (int n = 0; n < 2000; n++)
            {
                long a = g.Next() >> (int)(g.Next() & 31);
                long b = g.Next() >> (int)(g.Next() & 31);
                BigInteger p = (BigInteger)a * b;
                BigInteger q = BigInteger.Divide(BigInteger.Abs(p) + (BigInteger.One << 31), BigInteger.One << 32) * p.Sign;
                if (q > long.MaxValue || q < long.MinValue)
                {
                    continue;
                }
                Assert.That((Fix.FromRaw(a) * Fix.FromRaw(b)).Raw, Is.EqualTo((long)q), $"{a} * {b}");
            }
        }

        [Test]
        public void Division_ContreBigInteger_ArrondiAuPlusProche()
        {
            var g = new Pcg(678);
            for (int n = 0; n < 2000; n++)
            {
                long a = g.Next() >> (int)(g.Next() & 31);
                long b = g.Next() >> (int)(g.Next() & 63);
                if (b == 0)
                {
                    continue;
                }
                BigInteger num = BigInteger.Abs((BigInteger)a << 32), den = BigInteger.Abs(b);
                BigInteger q = BigInteger.Divide(num * 2 + den, den * 2) * (Math.Sign(a) * Math.Sign(b));
                if (q > long.MaxValue || q < long.MinValue)
                {
                    continue;
                }
                Assert.That((Fix.FromRaw(a) / Fix.FromRaw(b)).Raw, Is.EqualTo((long)q), $"{a} / {b}");
            }
        }

        [Test]
        public void Division_ParZero_Leve()
        {
            Assert.Throws<DivideByZeroException>(() => _ = Fix.One / Fix.Zero);
        }

        [Test]
        public void Depassement_EnBuildDeTest_Detecte()
        {
            Assert.Throws<OverflowException>(() => _ = Fix.MaxValue + Fix.Epsilon);
            Assert.Throws<OverflowException>(() => _ = Fix.MinValue - Fix.Epsilon);
            Assert.Throws<OverflowException>(() => _ = (Fix)100000 * (Fix)100000);
            Assert.Throws<OverflowException>(() => _ = (Fix)100000 / Fix.FromRatio(1, 100000));
            Assert.Throws<OverflowException>(() => _ = -Fix.MinValue);
            Assert.Throws<OverflowException>(() => _ = (Fix)(1L << 40));
        }

        [Test]
        public void Sqrt_CarresParfaits_Exacts()
        {
            Assert.That(FixMath.Sqrt((Fix)4), Is.EqualTo((Fix)2));
            Assert.That(FixMath.Sqrt((Fix)1), Is.EqualTo(Fix.One));
            Assert.That(FixMath.Sqrt(Fix.Zero), Is.EqualTo(Fix.Zero));
            Assert.That(FixMath.Sqrt(Fix.FromRatio(1, 4)), Is.EqualTo(Fix.FromRatio(1, 2)));
            Assert.That(FixMath.Sqrt((Fix)65536 * (Fix)16384), Is.EqualTo((Fix)32768));
            Assert.Throws<ArgumentOutOfRangeException>(() => FixMath.Sqrt(-Fix.One));
        }

        [Test]
        public void SinCos_ValeursRemarquables_ErreurSous1e4()
        {
            Assert.That(FixMath.Sin(Fix.Zero), Is.EqualTo(Fix.Zero));
            Assert.That(FixMath.Sin(Fix.HalfPi), Is.EqualTo(Fix.One));
            Assert.That(FixMath.Cos(Fix.Zero), Is.EqualTo(Fix.One));
            for (int k = -4000; k <= 4000; k++)
            {
                Fix x = Fix.FromRatio(k, 100);
                Assert.That(D(FixMath.Sin(x)), Is.EqualTo(System.Math.Sin(D(x))).Within(1e-4), $"sin {k}");
                Assert.That(D(FixMath.Cos(x)), Is.EqualTo(System.Math.Cos(D(x))).Within(1e-4), $"cos {k}");
            }
        }

        [Test]
        public void Sin_NoeudsDeLaTable_MonotoneSurLePremierQuart()
        {
            Fix precedent = FixMath.Sin(Fix.Zero);
            for (int i = 1; i <= 4096; i++)
            {
                Fix s = FixMath.Sin(Fix.HalfPi * Fix.FromRatio(i, 4096));
                Assert.That(s >= precedent, $"noeud {i}");
                precedent = s;
            }
        }

        [Test]
        public void Atan2_Quadrants_ErreurSous1e4()
        {
            Assert.That(FixMath.Atan2(Fix.Zero, Fix.Zero), Is.EqualTo(Fix.Zero));
            Assert.That(D(FixMath.Atan2(Fix.Zero, -Fix.One)), Is.EqualTo(System.Math.PI).Within(1e-9));
            for (int y = -50; y <= 50; y += 3)
            {
                for (int x = -50; x <= 50; x += 7)
                {
                    double attendu = System.Math.Atan2(y, x);
                    Assert.That(D(FixMath.Atan2((Fix)y, (Fix)x)), Is.EqualTo(attendu).Within(1e-4), $"atan2({y}, {x})");
                }
            }
        }

        [Test]
        public void Comparaisons_EtEgalite_SurLaValeurBrute()
        {
            Fix un = Fix.One, aussiUn = Fix.FromRaw(1L << 32);
            Assert.That(un > Fix.Zero && Fix.Zero < un && un >= aussiUn && un <= aussiUn && un == aussiUn);
            Assert.That(Fix.One.CompareTo(Fix.Zero), Is.EqualTo(1));
            Assert.That(Fix.FromRatio(1, 2).Equals(Fix.FromRaw(1L << 31)));
            Assert.That(Fix.Abs(-Fix.One), Is.EqualTo(Fix.One));
            Assert.That(Fix.FromRatio(-3, 2).ToString(), Is.EqualTo("-1.5000000000"));
        }

        /// <summary>Générateur de test (PCG32 minimal), pour des entrées reproductibles.</summary>
        private sealed class Pcg
        {
            private ulong _state;

            public Pcg(ulong seed) => _state = seed * 6364136223846793005UL + 1442695040888963407UL;

            public long Next() => (long)(((ulong)Next32() << 32) | Next32());

            private uint Next32()
            {
                ulong old = _state;
                _state = old * 6364136223846793005UL + 1442695040888963407UL;
                uint xs = (uint)(((old >> 18) ^ old) >> 27);
                int rot = (int)(old >> 59);
                return (xs >> rot) | (xs << ((-rot) & 31));
            }
        }
    }
}
