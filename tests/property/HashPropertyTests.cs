// T-S1-04 : propriétés du hachage : le résultat ne dépend pas du découpage des écritures, et
// StateHasher écrit chaque entier en little-endian, quel que soit le boutisme de la machine.
using System;
using Core.Math;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class HashPropertyTests
    {
        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool Write_DecoupageQuelconque_EgalUnBloc(byte[] data, ulong seed, int cut1, int cut2)
        {
            data = data ?? Array.Empty<byte>();
            int a = data.Length == 0 ? 0 : (int)((uint)cut1 % (uint)(data.Length + 1));
            int b = data.Length == 0 ? 0 : (int)((uint)cut2 % (uint)(data.Length + 1));
            int lo = System.Math.Min(a, b), hi = System.Math.Max(a, b);
            var hasher = new StateHasher(seed);
            hasher.Write(new ReadOnlySpan<byte>(data, 0, lo));
            hasher.Write(new ReadOnlySpan<byte>(data, lo, hi - lo));
            hasher.Write(new ReadOnlySpan<byte>(data, hi, data.Length - hi));
            return hasher.Digest() == XxHash64.Hash(data, seed) && hasher.Length == data.Length;
        }

        [FsCheck.NUnit.Property(MaxTest = 500)]
        public bool Write_Entiers_EgalOctetsLittleEndian(long[] values, ulong seed)
        {
            values = values ?? Array.Empty<long>();
            var bytes = new byte[values.Length * 12];
            var hasher = new StateHasher(seed);
            for (int i = 0; i < values.Length; i++)
            {
                hasher.Write(values[i]);
                hasher.Write((int)values[i]);
                ulong v = (ulong)values[i];
                for (int k = 0; k < 8; k++)
                {
                    bytes[i * 12 + k] = (byte)(v >> (8 * k));
                }
                for (int k = 0; k < 4; k++)
                {
                    bytes[i * 12 + 8 + k] = (byte)(v >> (8 * k));
                }
            }
            return hasher.Digest() == XxHash64.Hash(bytes, seed);
        }
    }
}
