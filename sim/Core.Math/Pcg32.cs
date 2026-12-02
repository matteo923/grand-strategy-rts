using System;

namespace Core.Math
{
    /// <summary>
    /// Générateur PCG32 (PCG-XSH-RR 64/32, M. E. O'Neill, pcg-random.org), identique bit à bit à
    /// <c>pcg32_random_r</c> de pcg-c-basic (ADR-002). Un flux par système, créé par <see cref="ForStream"/> ;
    /// son état (<see cref="Save"/>, <see cref="Restore"/>) va dans le snapshot. Classe et non struct :
    /// copier un générateur mutable dupliquerait le flux en silence.
    /// </summary>
    public sealed class Pcg32
    {
        private const ulong Multiplier = 6364136223846793005UL;

        private ulong _state;
        private ulong _increment;

        /// <summary>Équivalent de <c>pcg32_srandom_r(rng, seed, sequence)</c>.</summary>
        public Pcg32(ulong seed, ulong sequence)
        {
            _state = 0;
            _increment = unchecked((sequence << 1) | 1UL);
            NextUInt();
            _state = unchecked(_state + seed);
            NextUInt();
        }

        /// <summary>
        /// Flux nommé (<c>tir</c>, <c>ia</c>, <c>evenements</c>, <c>carte</c>…) dérivé de la graine de la partie.
        /// Le nom est haché par FNV-1a 64 sur ses unités UTF-16 (stable entre processus) : ce hachage donne la
        /// séquence, et l'état initial vient de SplitMix64(graine xor hachage). Deux noms donnent deux flux
        /// indépendants ; changer cette dérivation change toutes les parties et tous les replays.
        /// </summary>
        public static Pcg32 ForStream(ulong seed, string streamName)
        {
            if (streamName == null)
            {
                throw new ArgumentNullException(nameof(streamName));
            }
            if (streamName.Length == 0)
            {
                throw new ArgumentException("Nom de flux vide.", nameof(streamName));
            }
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < streamName.Length; i++)
            {
                hash = unchecked((hash ^ streamName[i]) * 1099511628211UL);
            }
            return new Pcg32(SplitMix64(seed ^ hash), hash);
        }

        /// <summary>32 bits uniformes (<c>pcg32_random_r</c>).</summary>
        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + _increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorShifted >> rot) | (xorShifted << (-rot & 31));
        }

        /// <summary>
        /// Entier uniforme dans [0, <paramref name="bound"/>), sans biais : les tirages sous
        /// 2^32 mod borne sont rejetés (<c>pcg32_boundedrand_r</c>).
        /// </summary>
        public uint NextUInt(uint bound)
        {
            if (bound == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), "La borne doit être strictement positive.");
            }
            uint threshold = unchecked(0u - bound) % bound;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                {
                    return r % bound;
                }
            }
        }

        /// <summary>Entier uniforme dans [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>), sans biais.</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Intervalle vide.");
            }
            uint span = (uint)((long)maxExclusive - minInclusive);
            return (int)((long)minInclusive + NextUInt(span));
        }

        /// <summary><see cref="Fix"/> uniforme dans [0, 1) : 32 bits tirés forment la fraction Q32.32 entière.</summary>
        public Fix NextFix() => Fix.FromRaw(NextUInt());

        /// <summary>
        /// Mélange de Fisher-Yates en place, sans allocation, dans l'ordre de la référence C
        /// (de la fin vers le début, échange avec un indice tiré dans [0, i]).
        /// </summary>
        public void Shuffle<T>(Span<T> items)
        {
            for (int i = items.Length; i > 1; i--)
            {
                int j = (int)NextUInt((uint)i);
                T tmp = items[j];
                items[j] = items[i - 1];
                items[i - 1] = tmp;
            }
        }

        public Pcg32State Save() => new Pcg32State(_state, _increment);

        public void Restore(Pcg32State state)
        {
            if ((state.Increment & 1UL) == 0)
            {
                throw new ArgumentException("Incrément pair : état PCG32 invalide.", nameof(state));
            }
            _state = state.State;
            _increment = state.Increment;
        }

        private static ulong SplitMix64(ulong x)
        {
            unchecked
            {
                ulong z = x + 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
