// T-S1-07 : propriétés de la conversion texte décimal -> Fix du lecteur JSON (ADR-004 et ADR-007 : algorithme
// entier, jamais via double). Référence calculée en BigInteger, arrondi au plus proche, moitié loin de zéro.
using System.Numerics;
using System.Text;
using Core.Data;
using Core.Math;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class JsonNumberPropertyTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();
        private static readonly BigInteger One = BigInteger.One << 32;

        /// <summary>Écriture décimale exacte d'un Fix (2^-32 a 32 décimales).</summary>
        private static string Exact(long raw)
        {
            BigInteger m = BigInteger.Abs(new BigInteger(raw));
            BigInteger frac = (m % One) * BigInteger.Pow(10, 32) / One;
            string text = (m / One).ToString() + "." + frac.ToString().PadLeft(32, '0');
            return raw < 0 ? "-" + text : text;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool AsFix_EcritureExacteDUnFix_AllerRetour(long raw)
        {
            return Reader.Parse(Exact(raw), "p.json").AsFix().Raw == raw;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool AsFix_DecimalQuelconque_ArrondiAuPlusProche(int whole, byte[] digits, sbyte exponent, bool negative)
        {
            var sb = new StringBuilder();
            foreach (byte d in digits ?? new byte[0])
            {
                sb.Append((char)('0' + (d % 10)));
            }
            string frac = sb.Length == 0 ? "0" : sb.ToString();
            BigInteger w = BigInteger.Abs(new BigInteger(whole) / 1000); // garde de la marge sous 2^31
            int e = exponent % 4;
            string text = (negative ? "-" : "") + w + "." + frac + "e" + e;

            // valeur = N / 10^k avec N entier ; attendu = round(N x 2^32 / 10^k), moitié loin de zéro.
            BigInteger n = BigInteger.Parse(w + frac);
            int k = frac.Length - e;
            BigInteger num = n * One, den = BigInteger.One;
            if (k >= 0)
            {
                den = BigInteger.Pow(10, k);
            }
            else
            {
                num *= BigInteger.Pow(10, -k);
            }
            BigInteger q = BigInteger.DivRem(num, den, out BigInteger r);
            if (2 * r >= den)
            {
                q += 1;
            }
            if (negative)
            {
                q = -q;
            }
            return Reader.Parse(text, "p.json").AsFix() == Fix.FromRaw((long)q);
        }
    }
}
