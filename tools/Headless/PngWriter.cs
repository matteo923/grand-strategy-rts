using System;
using System.IO;

namespace Tools.Headless
{
    /// <summary>
    /// Écrivain PNG en C# pur (T-S2-07) : RVB 8 bits, sans entrelacement, filtre « aucun », flux zlib en blocs
    /// « stockés » (sans compression : aucune bibliothèque native, octets identiques sur toutes les machines). CRC-32 et
    /// Adler-32 calculés ici. Les rangées sont écrites de la dernière à la première : la rangée <c>y = 0</c> de la carte
    /// est en bas de l'image, le nord en haut.
    /// </summary>
    public static class PngWriter
    {
        private const int MaxStoredBlock = 65535;
        private static readonly uint[] CrcTable = BuildCrcTable();

        /// <param name="rgb">Trois octets par pixel, rangée 0 d'abord (<c>3 × largeur × hauteur</c>).</param>
        public static byte[] Encode(int width, int height, ReadOnlySpan<byte> rgb)
        {
            if (width < 1 || height < 1 || rgb.Length != 3L * width * height)
            {
                throw new ArgumentException($"image {width}×{height} : {3L * width * height} octets attendus, {rgb.Length} reçus");
            }
            int stride = 3 * width;
            var raw = new byte[(stride + 1) * height];
            for (int row = 0; row < height; row++)
            {
                // Octet de filtre 0, puis la rangée de la carte height - 1 - row.
                rgb.Slice((height - 1 - row) * stride, stride).CopyTo(raw.AsSpan(row * (stride + 1) + 1));
            }
            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A });
            var ihdr = new byte[13];
            BigEndian(ihdr, 0, (uint)width);
            BigEndian(ihdr, 4, (uint)height);
            ihdr[8] = 8; // bits par composante
            ihdr[9] = 2; // RVB ; compression, filtre et entrelacement à 0
            Chunk(png, "IHDR", ihdr);
            Chunk(png, "IDAT", Zlib(raw));
            Chunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
        }

        private static byte[] Zlib(byte[] data)
        {
            int blocks = Math.Max(1, (data.Length + MaxStoredBlock - 1) / MaxStoredBlock);
            var z = new byte[2 + data.Length + 5 * blocks + 4];
            z[0] = 0x78; // méthode 8 (deflate), fenêtre de 32 Kio
            z[1] = 0x01; // (0x78 × 256 + 0x01) multiple de 31
            int o = 2;
            for (int b = 0; b < blocks; b++)
            {
                int start = b * MaxStoredBlock, len = Math.Min(MaxStoredBlock, data.Length - start);
                z[o++] = (byte)(b == blocks - 1 ? 1 : 0); // BFINAL, BTYPE = 00 (stocké)
                z[o++] = (byte)len;
                z[o++] = (byte)(len >> 8);
                z[o++] = (byte)~len;
                z[o++] = (byte)(~len >> 8);
                Array.Copy(data, start, z, o, len);
                o += len;
            }
            uint a = 1, s = 0;
            foreach (byte v in data)
            {
                a = (a + v) % 65521;
                s = (s + a) % 65521;
            }
            BigEndian(z, o, (s << 16) | a);
            return z;
        }

        private static void Chunk(Stream png, string type, byte[] data)
        {
            var head = new byte[8];
            BigEndian(head, 0, (uint)data.Length);
            for (int i = 0; i < 4; i++)
            {
                head[4 + i] = (byte)type[i];
            }
            uint crc = 0xFFFFFFFF;
            crc = Crc(crc, head.AsSpan(4));
            crc = Crc(crc, data) ^ 0xFFFFFFFF;
            var tail = new byte[4];
            BigEndian(tail, 0, crc);
            png.Write(head);
            png.Write(data);
            png.Write(tail);
        }

        private static uint Crc(uint crc, ReadOnlySpan<byte> data)
        {
            foreach (byte v in data)
            {
                crc = CrcTable[(crc ^ v) & 0xFF] ^ (crc >> 8);
            }
            return crc;
        }

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                }
                table[n] = c;
            }
            return table;
        }

        private static void BigEndian(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }
}
