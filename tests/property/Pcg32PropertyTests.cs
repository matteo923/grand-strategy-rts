// T-S1-03 : propriétés du RNG PCG32 sur graines quelconques : tirage borné dans [0, borne),
// NextFix dans [0, 1), mélange = permutation, sauvegarde et restauration rejouent la même suite.
using System;
using Core.Math;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class Pcg32PropertyTests
    {
        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool NextUIntBorne_ToujoursSousLaBorne(ulong graine, ulong sequence, uint borne)
        {
            uint b = borne == 0 ? 1 : borne;
            var rng = new Pcg32(graine, sequence);
            for (int i = 0; i < 8; i++)
            {
                if (rng.NextUInt(b) >= b)
                {
                    return false;
                }
            }
            return true;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool NextInt_DansLIntervalle(ulong graine, int a, int b)
        {
            if (a == b)
            {
                return true;
            }
            int min = System.Math.Min(a, b), max = System.Math.Max(a, b);
            int v = new Pcg32(graine, 1UL).NextInt(min, max);
            return v >= min && v < max;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool NextFix_DansZeroUn(ulong graine, ulong sequence)
        {
            Fix f = new Pcg32(graine, sequence).NextFix();
            return f >= Fix.Zero && f < Fix.One;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool Shuffle_RendUnePermutation(ulong graine, byte taille)
        {
            var t = new int[taille];
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = i;
            }
            new Pcg32(graine, 2UL).Shuffle(t.AsSpan());
            var vu = new bool[taille];
            foreach (int v in t)
            {
                if (v < 0 || v >= taille || vu[v])
                {
                    return false;
                }
                vu[v] = true;
            }
            return true;
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool SaveRestore_RejoueLaSuite(ulong graine, ulong sequence, byte avance)
        {
            var rng = new Pcg32(graine, sequence);
            for (int i = 0; i < avance; i++)
            {
                rng.NextUInt();
            }
            Pcg32State etat = rng.Save();
            uint x = rng.NextUInt(), y = rng.NextUInt();
            var autre = new Pcg32(0UL, 0UL);
            autre.Restore(etat);
            return autre.NextUInt() == x && autre.NextUInt() == y;
        }
    }
}
