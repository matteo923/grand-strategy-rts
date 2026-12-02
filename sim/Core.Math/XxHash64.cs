using System;
using System.Buffers.Binary;

namespace Core.Math
{
    /// <summary>
    /// xxHash64 (Y. Collet, spécification XXH64 de xxhash.c), identique bit à bit à <c>XXH64(data, len, seed)</c>.
    /// Les mots sont lus en little-endian quel que soit le boutisme de la machine : le hash est le même partout.
    /// Aucune allocation. Pour hacher un état champ par champ, utiliser <see cref="StateHasher"/>.
    /// </summary>
    public static class XxHash64
    {
        internal const ulong Prime1 = 0x9E3779B185EBCA87UL;
        internal const ulong Prime2 = 0xC2B2AE3D27D4EB4FUL;
        internal const ulong Prime3 = 0x165667B19E3779F9UL;
        internal const ulong Prime4 = 0x85EBCA77C2B2AE63UL;
        internal const ulong Prime5 = 0x27D4EB2F165667C5UL;

        /// <summary>Taille d'une bande traitée par les quatre accumulateurs.</summary>
        internal const int StripeLength = 32;

        /// <summary>Hash de <paramref name="data"/> avec la graine <paramref name="seed"/>.</summary>
        public static ulong Hash(ReadOnlySpan<byte> data, ulong seed = 0)
        {
            ulong h;
            int offset = 0;
            if (data.Length >= StripeLength)
            {
                ulong v1 = unchecked(seed + Prime1 + Prime2);
                ulong v2 = unchecked(seed + Prime2);
                ulong v3 = seed;
                ulong v4 = unchecked(seed - Prime1);
                int limit = data.Length - StripeLength;
                while (offset <= limit)
                {
                    ConsumeStripe(data.Slice(offset, StripeLength), ref v1, ref v2, ref v3, ref v4);
                    offset += StripeLength;
                }
                h = Converge(v1, v2, v3, v4);
            }
            else
            {
                h = unchecked(seed + Prime5);
            }
            return Finish(h, (ulong)data.Length, data.Slice(offset));
        }

        /// <summary>Fait avancer les quatre accumulateurs sur une bande de 32 octets.</summary>
        internal static void ConsumeStripe(ReadOnlySpan<byte> stripe, ref ulong v1, ref ulong v2, ref ulong v3, ref ulong v4)
        {
            v1 = Round(v1, BinaryPrimitives.ReadUInt64LittleEndian(stripe));
            v2 = Round(v2, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(8)));
            v3 = Round(v3, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(16)));
            v4 = Round(v4, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(24)));
        }

        /// <summary>Réunit les quatre accumulateurs (entrée d'au moins 32 octets).</summary>
        internal static ulong Converge(ulong v1, ulong v2, ulong v3, ulong v4)
        {
            ulong h = unchecked(RotateLeft(v1, 1) + RotateLeft(v2, 7) + RotateLeft(v3, 12) + RotateLeft(v4, 18));
            h = MergeRound(h, v1);
            h = MergeRound(h, v2);
            h = MergeRound(h, v3);
            return MergeRound(h, v4);
        }

        /// <summary>Ajoute la longueur totale, consomme le reste (moins de 32 octets) et mélange.</summary>
        internal static ulong Finish(ulong h, ulong totalLength, ReadOnlySpan<byte> tail)
        {
            unchecked
            {
                h += totalLength;
                int i = 0;
                for (; i + 8 <= tail.Length; i += 8)
                {
                    h ^= Round(0, BinaryPrimitives.ReadUInt64LittleEndian(tail.Slice(i)));
                    h = RotateLeft(h, 27) * Prime1 + Prime4;
                }
                if (i + 4 <= tail.Length)
                {
                    h ^= BinaryPrimitives.ReadUInt32LittleEndian(tail.Slice(i)) * Prime1;
                    h = RotateLeft(h, 23) * Prime2 + Prime3;
                    i += 4;
                }
                for (; i < tail.Length; i++)
                {
                    h ^= tail[i] * Prime5;
                    h = RotateLeft(h, 11) * Prime1;
                }
                h ^= h >> 33;
                h *= Prime2;
                h ^= h >> 29;
                h *= Prime3;
                h ^= h >> 32;
                return h;
            }
        }

        private static ulong Round(ulong acc, ulong input)
        {
            unchecked
            {
                acc += input * Prime2;
                return RotateLeft(acc, 31) * Prime1;
            }
        }

        private static ulong MergeRound(ulong acc, ulong value)
        {
            unchecked
            {
                acc ^= Round(0, value);
                return acc * Prime1 + Prime4;
            }
        }

        private static ulong RotateLeft(ulong value, int count) => (value << count) | (value >> (64 - count));
    }
}
