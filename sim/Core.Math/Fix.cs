using System;
using System.Globalization;

namespace Core.Math
{
    /// <summary>
    /// Nombre en point fixe Q32.32 dans un <c>long</c> (ADR-002) : 32 bits signés de partie entière,
    /// 32 bits de fraction, résolution 2^-32. Multiplication et division arrondies au plus proche
    /// (moitié loin de zéro). Dépassement : <see cref="OverflowException"/> dans les builds Debug
    /// (tests), bouclage déterministe en complément à deux en Release. Division par zéro : toujours une exception.
    /// </summary>
    public readonly struct Fix : IEquatable<Fix>, IComparable<Fix>
    {
        private const int FractionBits = 32;
        private const long FractionMask = 0xFFFFFFFFL;

        /// <summary>Valeur brute : la valeur réelle vaut <c>Raw / 2^32</c>.</summary>
        public readonly long Raw;

        private Fix(long raw) => Raw = raw;

        public static readonly Fix Zero = new Fix(0);
        public static readonly Fix One = new Fix(1L << FractionBits);
        public static readonly Fix Epsilon = new Fix(1);
        public static readonly Fix MaxValue = new Fix(long.MaxValue);
        public static readonly Fix MinValue = new Fix(long.MinValue);

        // Constantes mathématiques arrondies au plus proche de x * 2^32 (calculées à 80 chiffres).
        public static readonly Fix Pi = new Fix(13493037705L);
        public static readonly Fix HalfPi = new Fix(6746518852L);
        public static readonly Fix TwoPi = new Fix(26986075409L);

        public static Fix FromRaw(long raw) => new Fix(raw);

        /// <summary><paramref name="numerator"/> / <paramref name="denominator"/>, arrondi au plus proche.</summary>
        public static Fix FromRatio(long numerator, long denominator) => new Fix(numerator) / new Fix(denominator);

        public static explicit operator Fix(int value) => new Fix((long)value << FractionBits);

        public static explicit operator Fix(long value)
        {
            if (value > int.MaxValue || value < int.MinValue)
            {
                Overflow();
            }
            return new Fix(unchecked(value << FractionBits));
        }

        /// <summary>Partie entière, tronquée vers zéro (comme un transtypage C#).</summary>
        public static explicit operator int(Fix value) => (int)TruncateRaw(value.Raw);

        /// <summary>Partie entière, tronquée vers zéro (comme un transtypage C#).</summary>
        public static explicit operator long(Fix value) => TruncateRaw(value.Raw);

        public static Fix operator +(Fix a, Fix b)
        {
#if DEBUG
            return new Fix(checked(a.Raw + b.Raw));
#else
            return new Fix(unchecked(a.Raw + b.Raw));
#endif
        }

        public static Fix operator -(Fix a, Fix b)
        {
#if DEBUG
            return new Fix(checked(a.Raw - b.Raw));
#else
            return new Fix(unchecked(a.Raw - b.Raw));
#endif
        }

        public static Fix operator -(Fix a)
        {
#if DEBUG
            return new Fix(checked(-a.Raw));
#else
            return new Fix(unchecked(-a.Raw));
#endif
        }

        public static Fix operator *(Fix a, Fix b)
        {
            bool negative = (a.Raw ^ b.Raw) < 0;
            UInt128Ops.Mul(Magnitude(a.Raw), Magnitude(b.Raw), out ulong hi, out ulong lo);
            const ulong half = 1UL << (FractionBits - 1);
            lo = unchecked(lo + half);
            if (lo < half)
            {
                hi++;
            }
            if ((hi >> FractionBits) != 0)
            {
                Overflow();
            }
            return FromMagnitude(unchecked((hi << FractionBits) | (lo >> FractionBits)), negative);
        }

        public static Fix operator /(Fix a, Fix b)
        {
            if (b.Raw == 0)
            {
                throw new DivideByZeroException("Fix : division par zéro");
            }
            bool negative = (a.Raw ^ b.Raw) < 0;
            ulong ua = Magnitude(a.Raw), ub = Magnitude(b.Raw);
            ulong integer = ua / ub, rem = ua % ub;
            ulong fraction = UInt128Ops.Div(rem >> FractionBits, rem << FractionBits, ub, out ulong rem2);
            if (rem2 >= ub - rem2)
            {
                fraction++;
            }
            if ((integer >> FractionBits) != 0)
            {
                Overflow();
            }
            return FromMagnitude(unchecked((integer << FractionBits) + fraction), negative);
        }

        public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
        public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;
        public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
        public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
        public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
        public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;

        public static Fix Abs(Fix a) => a.Raw < 0 ? -a : a;
        public static Fix Min(Fix a, Fix b) => a.Raw <= b.Raw ? a : b;
        public static Fix Max(Fix a, Fix b) => a.Raw >= b.Raw ? a : b;

        /// <summary>Plus grand entier inférieur ou égal.</summary>
        public static Fix Floor(Fix a) => new Fix(a.Raw & ~FractionMask);

        /// <summary>Plus petit entier supérieur ou égal.</summary>
        public static Fix Ceiling(Fix a) => Floor(a + new Fix(FractionMask));

        public bool Equals(Fix other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fix other && Raw == other.Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);

        /// <summary>Écriture décimale invariante à 10 décimales tronquées (débogage, journaux).</summary>
        public override string ToString()
        {
            ulong m = Magnitude(Raw);
            ulong fraction = m & (ulong)FractionMask;
            var digits = new char[10];
            for (int i = 0; i < digits.Length; i++)
            {
                fraction *= 10;
                digits[i] = (char)('0' + (int)(fraction >> FractionBits));
                fraction &= (ulong)FractionMask;
            }
            string integer = (m >> FractionBits).ToString(CultureInfo.InvariantCulture);
            return (Raw < 0 ? "-" : string.Empty) + integer + "." + new string(digits);
        }

        internal static ulong Magnitude(long v) => v < 0 ? unchecked((ulong)(-(v + 1)) + 1UL) : (ulong)v;

        // Remet le signe ; une magnitude au-delà de la plage signée est un dépassement.
        internal static Fix FromMagnitude(ulong m, bool negative)
        {
            if (m > (negative ? 1UL << 63 : long.MaxValue))
            {
                Overflow();
            }
            return new Fix(unchecked(negative ? -(long)m : (long)m));
        }

        private static long TruncateRaw(long raw) => (raw < 0 ? raw + FractionMask : raw) >> FractionBits;

        // Détection de dépassement des builds de test ; en Release, le résultat boucle de façon déterministe.
        internal static void Overflow()
        {
#if DEBUG
            throw new OverflowException("Fix : dépassement de la plage Q32.32");
#endif
        }
    }
}
