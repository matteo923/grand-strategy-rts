namespace Core.Data
{
    /// <summary>
    /// Conversion d'un nombre JSON (texte déjà validé par la grammaire RFC 8259) en entier ou en <c>Fix</c>, par
    /// algorithmes entiers seulement (ADR-004 : jamais via <c>double</c> ; aucune dépendance à la culture).
    /// </summary>
    internal static class DecimalText
    {
        private const int FractionBits = 32;

        /// <summary>Nombre de chiffres décimaux au-delà duquel la partie entière dépasse 2^31 (Q32.32).</summary>
        private const int MaxIntegerDigits = 10;

        /// <summary>Plafond de l'exposant lu : au-delà, le résultat est 0 ou un dépassement de toute façon.</summary>
        private const long ExponentCap = 1000000000L;

        /// <summary>Entier signé 64 bits sans partie fractionnaire ni exposant ; faux si hors forme ou hors bornes.</summary>
        public static bool TryParseInt64(string text, out long value)
        {
            value = 0;
            bool negative = text[0] == '-';
            ulong limit = negative ? 1UL << 63 : (1UL << 63) - 1;
            ulong m = 0;
            for (int i = negative ? 1 : 0; i < text.Length; i++)
            {
                int d = text[i] - '0';
                if (d < 0 || d > 9 || m > (limit - (ulong)d) / 10)
                {
                    return false;
                }
                m = (m * 10) + (ulong)d;
            }
            value = negative ? unchecked((long)(0UL - m)) : (long)m;
            return true;
        }

        /// <summary>
        /// Valeur Q32.32 la plus proche (moitié loin de zéro, comme <c>Fix</c> * et /) ; faux si hors de
        /// [-2^31, 2^31 - 2^-32] après arrondi.
        /// </summary>
        public static bool TryParseFixRaw(string text, out long raw)
        {
            raw = 0;
            int i = 0;
            bool negative = text[0] == '-';
            if (negative)
            {
                i++;
            }

            // Chiffres significatifs (zéros de tête retirés) et position de la virgule : valeur = 0,D x 10^point.
            var digits = new System.Text.StringBuilder(text.Length);
            long point = 0;
            bool fraction = false;
            for (; i < text.Length && text[i] != 'e' && text[i] != 'E'; i++)
            {
                char c = text[i];
                if (c == '.')
                {
                    fraction = true;
                }
                else if (digits.Length == 0 && c == '0')
                {
                    if (fraction)
                    {
                        point--;
                    }
                }
                else
                {
                    digits.Append(c);
                    if (!fraction)
                    {
                        point++;
                    }
                }
            }
            if (digits.Length == 0)
            {
                return true; // zéro, quel que soit l'exposant
            }
            if (i < text.Length)
            {
                point += ReadExponent(text, i + 1);
            }

            // Partie entière >= 10^(point - 1) : au-delà de 10 chiffres, elle dépasse 2^31.
            if (point > MaxIntegerDigits)
            {
                return false;
            }
            // Valeur < 10^point <= 10^-10 < 2^-33 (demi-pas de Fix) : arrondie à zéro.
            if (point <= -MaxIntegerDigits)
            {
                return true;
            }

            ulong whole = 0;
            for (int k = 0; k < point; k++)
            {
                whole = (whole * 10) + (ulong)(k < digits.Length ? digits[k] - '0' : 0);
            }
            if (whole > 1UL << 31)
            {
                return false;
            }

            // Fraction en base 10 (chiffres après la virgule), doublée 33 fois : chaque retenue sortante est un bit.
            int start = point > 0 ? (int)point : 0;
            int zeros = point < 0 ? (int)-point : 0;
            int length = zeros + (digits.Length > start ? digits.Length - start : 0);
            var frac = new byte[length];
            for (int k = start; k < digits.Length; k++)
            {
                frac[zeros + k - start] = (byte)(digits[k] - '0');
            }
            ulong bits = 0;
            int roundBit = 0;
            for (int b = 0; b <= FractionBits; b++)
            {
                int carry = 0;
                for (int k = length - 1; k >= 0; k--)
                {
                    int v = (frac[k] * 2) + carry;
                    carry = v >= 10 ? 1 : 0;
                    frac[k] = (byte)(v - (carry * 10));
                }
                if (b < FractionBits)
                {
                    bits = (bits << 1) | (uint)carry;
                }
                else
                {
                    roundBit = carry;
                }
            }

            ulong magnitude = (whole << FractionBits) + bits + (ulong)roundBit;
            ulong limit = negative ? 1UL << 63 : (1UL << 63) - 1;
            if (magnitude > limit)
            {
                return false;
            }
            raw = negative ? unchecked((long)(0UL - magnitude)) : (long)magnitude;
            return true;
        }

        private static long ReadExponent(string text, int i)
        {
            bool negative = false;
            if (text[i] == '+' || text[i] == '-')
            {
                negative = text[i] == '-';
                i++;
            }
            long e = 0;
            for (; i < text.Length; i++)
            {
                e = e >= ExponentCap ? ExponentCap : (e * 10) + (text[i] - '0');
            }
            return negative ? -e : e;
        }
    }
}
