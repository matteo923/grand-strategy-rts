namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Bruit fractal à hachage entier (T-S2-03) : valeurs de réseau tirées d'un hachage de (x, y, graine), interpolées
    /// en bilinéaire lissé (3t² − 2t³) en entiers 16 bits, puis sommées sur des octaves de longueur d'onde et de poids
    /// divisés par deux. Aucun flottant : même résultat sur toute machine. Valeurs dans [0, 65535].
    /// </summary>
    internal static class ValueNoise
    {
        internal const int One = 65536;

        /// <summary>Hachage entier de (x, y, graine) (mélangeur de type « lowbias32 »).</summary>
        internal static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = seed ^ ((uint)x * 0x8DA6B343u) ^ ((uint)y * 0xD8163841u);
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>Bruit de valeur à une octave, longueur d'onde <paramref name="wavelength"/> (≥ 1), dans [0, 65535].</summary>
        internal static int Sample(int x, int y, int wavelength, uint seed)
        {
            int cx = x / wavelength, cy = y / wavelength;
            long fx = Smooth((long)(x - cx * wavelength) * One / wavelength);
            long fy = Smooth((long)(y - cy * wavelength) * One / wavelength);
            long a = Hash(cx, cy, seed) & 0xFFFF, b = Hash(cx + 1, cy, seed) & 0xFFFF;
            long c = Hash(cx, cy + 1, seed) & 0xFFFF, d = Hash(cx + 1, cy + 1, seed) & 0xFFFF;
            long top = a + ((b - a) * fx >> 16);
            long bottom = c + ((d - c) * fx >> 16);
            return (int)(top + ((bottom - top) * fy >> 16));
        }

        /// <summary>Somme fractale de <paramref name="octaves"/> octaves, normalisée dans [0, 65535].</summary>
        internal static int Fractal(int x, int y, int wavelength, int octaves, uint seed)
        {
            long total = 0, weights = 0;
            for (int o = 0; o < octaves; o++)
            {
                int weight = 1 << (octaves - 1 - o);
                int wl = wavelength >> o;
                total += (long)Sample(x, y, wl < 1 ? 1 : wl, unchecked(seed + (uint)o * 0x9E3779B9u)) * weight;
                weights += weight;
            }
            return (int)(total / weights);
        }

        private static long Smooth(long t) => (t * t >> 16) * (3 * One - 2 * t) >> 16;
    }
}
