using System;

namespace Core.Math
{
    /// <summary>
    /// Fonctions de <see cref="Fix"/> sans flottant (ADR-002) : racine carrée par la méthode de Newton
    /// entière, <c>Sin</c>, <c>Cos</c> et <c>Atan2</c> par tables de 4 096 intervalles avec interpolation
    /// linéaire. Les tables sont calculées au chargement en arithmétique entière (séries en Q2.62),
    /// donc identiques sur toutes les machines.
    /// </summary>
    public static class FixMath
    {
        /// <summary>Nombre d'intervalles des tables (un quart de tour pour le sinus, [0, 1] pour l'arc tangente).</summary>
        public const int TableIntervals = 4096;

        private const int IndexBits = 12; // 2^12 = TableIntervals
        private const ulong FractionMask = 0xFFFFFFFFUL;
        private const int TurnBits = IndexBits + 2 + 32; // position dans un tour : quadrant, index, fraction
        private const ulong TurnMask = (1UL << TurnBits) - 1;

        // pi/2 * 2^62 et 2^64 / (2 pi), arrondis au plus proche (calculés à 80 chiffres).
        private const ulong HalfPiQ62 = 7244019458077122842UL;
        private const ulong InvTwoPiQ64 = 2935890503282001226UL;

        // sin(k pi / 8192) et atan(k / 4096) pour k = 0..4096, en Q32.32.
        private static readonly long[] SinTable = BuildSinTable();
        private static readonly long[] AtanTable = BuildAtanTable();

        /// <summary>Racine carrée (partie entière de la racine exacte, en 2^-32) ; refuse un argument négatif.</summary>
        public static Fix Sqrt(Fix x)
        {
            if (x.Raw < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(x), "FixMath.Sqrt : argument négatif");
            }
            if (x.Raw == 0)
            {
                return Fix.Zero;
            }
            // Racine entière de N = Raw * 2^32 (96 bits au plus), par Newton depuis une valeur par excès.
            ulong u = (ulong)x.Raw, hi = u >> 32, lo = u << 32;
            int bits = hi != 0 ? 128 - UInt128Ops.LeadingZeros(hi) : 64 - UInt128Ops.LeadingZeros(lo);
            ulong y = 1UL << ((bits + 1) / 2);
            while (true)
            {
                ulong next = (y + UInt128Ops.Div(hi, lo, y, out _)) >> 1;
                if (next >= y)
                {
                    return Fix.FromRaw((long)y);
                }
                y = next;
            }
        }

        /// <summary>Sinus d'un angle en radians.</summary>
        public static Fix Sin(Fix radians) => Fix.FromRaw(SinOfTurn(TurnPosition(radians.Raw)));

        /// <summary>Cosinus d'un angle en radians.</summary>
        public static Fix Cos(Fix radians) => Fix.FromRaw(SinOfTurn((TurnPosition(radians.Raw) + (TurnMask + 1) / 4) & TurnMask));

        /// <summary>Angle de (x, y) en radians, dans [-pi, pi] ; <c>Atan2(0, 0) = 0</c>.</summary>
        public static Fix Atan2(Fix y, Fix x)
        {
            ulong ux = Fix.Magnitude(x.Raw), uy = Fix.Magnitude(y.Raw);
            if (ux == 0 && uy == 0)
            {
                return Fix.Zero;
            }
            bool swap = uy > ux;
            ulong num = swap ? ux : uy, den = swap ? uy : ux;
            // Position dans la table : num / den * 4096, en Q12.32.
            ulong position = UInt128Ops.Div(num >> (32 - IndexBits), num << (32 + IndexBits), den, out _);
            int i = (int)(position >> 32);
            long angle = i >= TableIntervals ? AtanTable[TableIntervals] : Lerp(AtanTable[i], AtanTable[i + 1], position & FractionMask);
            if (swap)
            {
                angle = Fix.HalfPi.Raw - angle;
            }
            if (x.Raw < 0)
            {
                angle = Fix.Pi.Raw - angle;
            }
            return Fix.FromRaw(y.Raw < 0 ? -angle : angle);
        }

        // Fraction de tour de l'angle, sur TurnBits bits : réduction modulo 2 pi sans division.
        private static ulong TurnPosition(long raw)
        {
            UInt128Ops.Mul(Fix.Magnitude(raw), InvTwoPiQ64, out ulong hi, out ulong lo);
            ulong position = ((hi << (TurnBits - 32)) | (lo >> (96 - TurnBits))) & TurnMask;
            return raw < 0 ? (TurnMask + 1 - position) & TurnMask : position;
        }

        private static long SinOfTurn(ulong position)
        {
            int quadrant = (int)(position >> (TurnBits - 2));
            int i = (int)(position >> 32) & (TableIntervals - 1);
            ulong fraction = position & FractionMask;
            long value = (quadrant & 1) == 0
                ? Lerp(SinTable[i], SinTable[i + 1], fraction)
                : Lerp(SinTable[TableIntervals - i], SinTable[TableIntervals - i - 1], fraction);
            return quadrant >= 2 ? -value : value;
        }

        // a + (b - a) * fraction, fraction en Q0.32 ; |b - a| < 2^22, donc pas de dépassement.
        private static long Lerp(long a, long b, ulong fraction) => a + ((((b - a) * (long)fraction) + (1L << 31)) >> 32);

        private static ulong MulQ62(ulong a, ulong b)
        {
            UInt128Ops.Mul(a, b, out ulong hi, out ulong lo);
            return (hi << 2) | (lo >> 62);
        }

        private static long RoundQ62ToQ32(ulong v) => (long)((v + (1UL << 29)) >> 30);

        // Série de Taylor de sin x en Q2.62, x = k pi / 8192 dans [0, pi/2].
        private static long[] BuildSinTable()
        {
            var table = new long[TableIntervals + 1];
            for (int k = 0; k <= TableIntervals; k++)
            {
                UInt128Ops.Mul((ulong)k, HalfPiQ62, out ulong hi, out ulong lo);
                ulong x = (hi << (64 - IndexBits)) | (lo >> IndexBits);
                ulong x2 = MulQ62(x, x), term = x, sum = x;
                bool subtract = true;
                for (ulong n = 1; term != 0; n += 2)
                {
                    term = MulQ62(term, x2) / ((n + 1) * (n + 2));
                    sum = subtract ? sum - term : sum + term;
                    subtract = !subtract;
                }
                table[k] = RoundQ62ToQ32(sum);
            }
            return table;
        }

        // Série d'Euler en Q2.62 : atan x = somme des a_n, a_0 = x / (1 + x^2),
        // a_n = a_(n-1) * 2n / (2n + 1) * x^2 / (1 + x^2), avec x = k / 4096 dans [0, 1].
        private static long[] BuildAtanTable()
        {
            var table = new long[TableIntervals + 1];
            for (int k = 0; k <= TableIntervals; k++)
            {
                ulong d = (1UL << (2 * IndexBits)) + ((ulong)k * (ulong)k);
                ulong a = UInt128Ops.Div((ulong)k << (IndexBits - 2), 0, d, out _); // k 2^12 2^62 / d
                ulong y = UInt128Ops.Div(((ulong)k * (ulong)k) >> 2, ((ulong)k * (ulong)k) << 62, d, out _);
                ulong sum = a;
                for (ulong n = 1; a != 0; n++)
                {
                    UInt128Ops.Mul(MulQ62(a, y), 2 * n, out ulong hi, out ulong lo);
                    a = UInt128Ops.Div(hi, lo, (2 * n) + 1, out _);
                    sum += a;
                }
                table[k] = RoundQ62ToQ32(sum);
            }
            return table;
        }
    }
}
