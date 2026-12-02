// T-S1-01 : propriétés de Fix (Q32.32) : (a+b)-b = a, aller-retour multiplication-division,
// monotonie des tables, écart avec double sous 2^-20 sur des entrées aléatoires.
using System;
using Core.Math;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class FixPropertyTests
    {
        private const double Un = 4294967296.0; // 2^32
        private static readonly double Tolerance = System.Math.Pow(2, -20);

        private static double D(Fix f) => f.Raw / Un;

        private static bool Proche(Fix f, double attendu) => System.Math.Abs(D(f) - attendu) < Tolerance;

        // Réduit un long à une plage où a + b ne déborde pas.
        private static Fix Borne(long raw, int bits) => Fix.FromRaw(raw >> (64 - bits));

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Addition_PuisSoustraction_RendA(long a, long b)
        {
            Fix fa = Borne(a, 62), fb = Borne(b, 62);
            return (fa + fb) - fb == fa;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool MultiplicationPuisDivision_ParAuMoinsUn_RendAAUnEpsilonPres(long a, long b)
        {
            Fix fa = Borne(a, 48), fb = Borne(b, 48);
            if (Fix.Abs(fb) < Fix.One)
            {
                fb = fb < Fix.Zero ? fb - Fix.One : fb + Fix.One;
            }
            return Fix.Abs((fa * fb) / fb - fa) <= Fix.Epsilon;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Operations_EcartAvecDouble_Sous2Puissance20(long a, long b)
        {
            Fix fa = Borne(a, 48), fb = Borne(b, 48);
            bool ok = Proche(fa + fb, D(fa) + D(fb)) && Proche(fa - fb, D(fa) - D(fb)) && Proche(fa * fb, D(fa) * D(fb));
            if (Fix.Abs(fb) >= Fix.One)
            {
                ok &= Proche(fa / fb, D(fa) / D(fb));
            }
            return ok;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Sqrt_EcartAvecDouble_Sous2Puissance20(long a)
        {
            Fix x = Fix.FromRaw(a == long.MinValue ? long.MaxValue : System.Math.Abs(a));
            return Proche(FixMath.Sqrt(x), System.Math.Sqrt(D(x)));
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Trigonometrie_EcartAvecDouble_Sous2Puissance20(long a, long b)
        {
            Fix x = Fix.FromRaw(a), y = Borne(b, 48);
            return Proche(FixMath.Sin(x), System.Math.Sin(D(x)))
                && Proche(FixMath.Cos(x), System.Math.Cos(D(x)))
                && Proche(FixMath.Atan2(y, x), System.Math.Atan2(D(y), D(x)));
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Tables_SinEtAtan_Monotones(uint u, uint v)
        {
            // Deux points du premier quart de tour (sin croît, cos décroît) et deux pentes de [0, 1] (atan croît).
            ulong p = System.Math.Min(u, v), q = System.Math.Max(u, v);
            Fix a = Fix.FromRaw((long)(p * (ulong)Fix.HalfPi.Raw >> 32)), b = Fix.FromRaw((long)(q * (ulong)Fix.HalfPi.Raw >> 32));
            Fix ra = Fix.FromRaw((long)(p >> 0)), rb = Fix.FromRaw((long)q);
            return FixMath.Sin(a) <= FixMath.Sin(b) && FixMath.Cos(a) >= FixMath.Cos(b)
                && FixMath.Atan2(ra, Fix.One) <= FixMath.Atan2(rb, Fix.One);
        }
    }
}
