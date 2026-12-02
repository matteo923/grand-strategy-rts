namespace Core.Math
{
    /// <summary>
    /// Arithmétique non signée sur 128 bits (netstandard2.1 n'a ni <c>UInt128</c> ni <c>Math.BigMul</c> 64 bits).
    /// Sert à <see cref="Fix"/> et <see cref="FixMath"/> : produit exact 64 x 64 et division 128 / 64.
    /// </summary>
    internal static class UInt128Ops
    {
        private const ulong Mask32 = 0xFFFFFFFFUL;

        /// <summary>Produit exact <paramref name="a"/> x <paramref name="b"/> = hi:lo.</summary>
        public static void Mul(ulong a, ulong b, out ulong hi, out ulong lo)
        {
            ulong a0 = a & Mask32, a1 = a >> 32, b0 = b & Mask32, b1 = b >> 32;
            ulong p00 = a0 * b0, p01 = a0 * b1, p10 = a1 * b0, p11 = a1 * b1;
            ulong mid = (p00 >> 32) + (p01 & Mask32) + (p10 & Mask32);
            lo = (mid << 32) | (p00 & Mask32);
            hi = p11 + (p01 >> 32) + (p10 >> 32) + (mid >> 32);
        }

        /// <summary>
        /// Quotient de hi:lo par <paramref name="d"/>, exige <c>hi &lt; d</c> (quotient sur 64 bits).
        /// Algorithme divlu de Hacker's Delight (H. Warren, 2e éd., § 9-4) : deux chiffres de 32 bits.
        /// </summary>
        public static ulong Div(ulong hi, ulong lo, ulong d, out ulong rem)
        {
            const ulong b = 1UL << 32;
            int s = LeadingZeros(d);
            d <<= s;
            ulong vn1 = d >> 32, vn0 = d & Mask32;
            ulong un32 = s == 0 ? hi : (hi << s) | (lo >> (64 - s));
            ulong un10 = lo << s;
            ulong un1 = un10 >> 32, un0 = un10 & Mask32;

            ulong q1 = un32 / vn1, rhat = un32 - (q1 * vn1);
            while (q1 >= b || q1 * vn0 > (b * rhat) + un1)
            {
                q1--;
                rhat += vn1;
                if (rhat >= b)
                {
                    break;
                }
            }
            ulong un21 = unchecked((un32 * b) + un1 - (q1 * d));
            ulong q0 = un21 / vn1;
            rhat = un21 - (q0 * vn1);
            while (q0 >= b || q0 * vn0 > (b * rhat) + un0)
            {
                q0--;
                rhat += vn1;
                if (rhat >= b)
                {
                    break;
                }
            }
            rem = unchecked((un21 * b) + un0 - (q0 * d)) >> s;
            return (q1 * b) + q0;
        }

        /// <summary>Nombre de zéros en tête (64 pour 0).</summary>
        public static int LeadingZeros(ulong x)
        {
            if (x == 0)
            {
                return 64;
            }
            int n = 0;
            if (x <= 0x00000000FFFFFFFFUL) { n += 32; x <<= 32; }
            if (x <= 0x0000FFFFFFFFFFFFUL) { n += 16; x <<= 16; }
            if (x <= 0x00FFFFFFFFFFFFFFUL) { n += 8; x <<= 8; }
            if (x <= 0x0FFFFFFFFFFFFFFFUL) { n += 4; x <<= 4; }
            if (x <= 0x3FFFFFFFFFFFFFFFUL) { n += 2; x <<= 2; }
            if (x <= 0x7FFFFFFFFFFFFFFFUL) { n += 1; }
            return n;
        }
    }
}
