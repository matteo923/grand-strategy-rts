// T-S1-03 : tests d'acceptation du RNG PCG32, écrits depuis la spécification du ticket :
// vecteurs de référence de PCG32, test du χ² sur la distribution, tirage sans biais (rejet), NextFix,
// mélange de Fisher-Yates, flux nommés et indépendants, sauvegarde et restauration d'état.
using System;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class Pcg32Tests
    {
        // Valeurs critiques du χ² au seuil p = 0,001 (tables usuelles), par nombre de degrés de liberté.
        private const double Chi2_5ddl = 20.515;
        private const double Chi2_9ddl = 27.877;
        private const double Chi2_15ddl = 37.697;
        private const double Chi2_255ddl = 330.52;

        private static double Chi2(long[] observes, double attendu)
        {
            double somme = 0;
            foreach (long o in observes)
            {
                somme += (o - attendu) * (o - attendu) / attendu;
            }
            return somme;
        }

        // Référence : pcg32-demo de pcg-c-basic (M. E. O'Neill), pcg32_srandom_r(&rng, 42u, 54u), premier tour.
        [Test]
        public void NextUInt_Graine42Sequence54_VecteursDeReference()
        {
            var rng = new Pcg32(42UL, 54UL);
            uint[] attendus = { 0xa15c02b7u, 0x7b47f409u, 0xba1d3330u, 0x83d2f293u, 0xbfa4784bu, 0xcbed606eu };
            foreach (uint attendu in attendus)
            {
                Assert.That(rng.NextUInt(), Is.EqualTo(attendu));
            }
        }

        // Suite de pcg32-demo : 65 pièces puis 33 dés par pcg32_boundedrand_r (rejet), sur le même générateur.
        [Test]
        public void NextUIntBorne_SuiteDePcg32Demo_PiecesEtDesDeReference()
        {
            var rng = new Pcg32(42UL, 54UL);
            for (int i = 0; i < 6; i++)
            {
                rng.NextUInt();
            }
            const string pieces = "HHTTTHTHHHTHTTTHHHHHTTTHHHTHTHTHTTHTTTHHHHHHTTTTHHTTTTTHTTTTTTTHT";
            foreach (char p in pieces)
            {
                Assert.That(rng.NextUInt(2) == 1 ? 'H' : 'T', Is.EqualTo(p));
            }
            int[] des = { 3, 4, 1, 1, 2, 2, 3, 2, 4, 3, 2, 4, 3, 3, 5, 2, 3, 1, 3, 1, 5, 1, 4, 1, 5, 6, 4, 6, 6, 2, 6, 3, 3 };
            foreach (int d in des)
            {
                Assert.That((int)rng.NextUInt(6) + 1, Is.EqualTo(d));
            }

            // Puis le mélange des 52 cartes de la démo (même ordre d'échanges que Fisher-Yates de la référence C).
            var cartes = new int[52];
            for (int i = 0; i < cartes.Length; i++)
            {
                cartes[i] = i;
            }
            rng.Shuffle(cartes.AsSpan());
            int[] attendu =
            {
                46, 51, 22, 11, 10, 13, 8, 38, 49, 17, 40, 50, 42, 3, 15, 12, 2, 36, 1, 41, 27, 47, 7, 24, 48, 6,
                21, 0, 14, 44, 32, 23, 19, 5, 33, 39, 30, 35, 9, 29, 43, 18, 4, 20, 26, 31, 34, 16, 28, 45, 25, 37,
            };
            Assert.That(cartes, Is.EqualTo(attendu));
        }

        [Test]
        public void NextUIntBorne_Chi2SurDixValeurs_SousLeSeuil()
        {
            var rng = new Pcg32(2026UL, 3UL);
            const int tirages = 100_000;
            var compte = new long[10];
            for (int i = 0; i < tirages; i++)
            {
                compte[rng.NextUInt(10)]++;
            }
            Assert.That(Chi2(compte, tirages / 10.0), Is.LessThan(Chi2_9ddl));
        }

        // Borne 3 * 2^30 : un modulo naïf rendrait les valeurs < 2^30 deux fois plus probables (1/2 au lieu de 1/3).
        [Test]
        public void NextUIntBorne_BorneNonPuissanceDeDeux_SansBiaisDeModulo()
        {
            var rng = new Pcg32(7UL, 11UL);
            const uint borne = 3u << 30;
            const int tirages = 60_000;
            int bas = 0;
            for (int i = 0; i < tirages; i++)
            {
                uint v = rng.NextUInt(borne);
                Assert.That(v, Is.LessThan(borne));
                if (v < 1u << 30)
                {
                    bas++;
                }
            }
            Assert.That(bas / (double)tirages, Is.EqualTo(1.0 / 3).Within(0.01));
        }

        [Test]
        public void NextUIntBorne_BorneZero_Exception()
        {
            var rng = new Pcg32(1UL, 1UL);
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextUInt(0));
        }

        [Test]
        public void NextInt_Intervalle_BornesRespecteesEtAtteintes()
        {
            var rng = new Pcg32(5UL, 6UL);
            bool min = false, max = false;
            for (int i = 0; i < 1000; i++)
            {
                int v = rng.NextInt(-3, 4);
                Assert.That(v, Is.InRange(-3, 3));
                min |= v == -3;
                max |= v == 3;
            }
            Assert.That(min && max, Is.True);
            Assert.That(rng.NextInt(int.MinValue, int.MaxValue), Is.LessThan(int.MaxValue));
            Assert.That(rng.NextInt(9, 10), Is.EqualTo(9));
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(4, 4));
        }

        [Test]
        public void NextFix_Chi2SurSeizeClasses_DansZeroUn()
        {
            var rng = new Pcg32(99UL, 1UL);
            const int tirages = 100_000;
            var compte = new long[16];
            for (int i = 0; i < tirages; i++)
            {
                Fix f = rng.NextFix();
                Assert.That(f >= Fix.Zero && f < Fix.One, Is.True);
                compte[f.Raw >> 28]++;
            }
            Assert.That(Chi2(compte, tirages / 16.0), Is.LessThan(Chi2_15ddl));
        }

        [Test]
        public void NextFix_ResolutionComplete_32BitsDeFraction()
        {
            var a = new Pcg32(8UL, 8UL);
            var b = new Pcg32(8UL, 8UL);
            Assert.That(a.NextFix().Raw, Is.EqualTo((long)b.NextUInt()));
        }

        // Les 6 permutations de 3 éléments doivent être équiprobables.
        [Test]
        public void Shuffle_TroisElements_Chi2SurLesSixPermutations()
        {
            var rng = new Pcg32(31UL, 4UL);
            const int tirages = 60_000;
            var compte = new long[6];
            var t = new int[3];
            for (int i = 0; i < tirages; i++)
            {
                t[0] = 0;
                t[1] = 1;
                t[2] = 2;
                rng.Shuffle(t.AsSpan());
                // Rang lexicographique de la permutation.
                int rang = t[0] * 2 + (t[1] > t[2] ? 1 : 0);
                compte[rang]++;
            }
            Assert.That(Chi2(compte, tirages / 6.0), Is.LessThan(Chi2_5ddl));
        }

        [Test]
        public void Shuffle_TableauxVideEtSingleton_InchangesSansTirage()
        {
            var rng = new Pcg32(3UL, 3UL);
            var temoin = new Pcg32(3UL, 3UL);
            rng.Shuffle(Span<int>.Empty);
            var un = new[] { 42 };
            rng.Shuffle(un.AsSpan());
            Assert.That(un[0], Is.EqualTo(42));
            Assert.That(rng.NextUInt(), Is.EqualTo(temoin.NextUInt()));
        }

        [Test]
        public void SaveRestore_ApresTirages_RejoueLaMemeSuite()
        {
            var rng = new Pcg32(123UL, 456UL);
            for (int i = 0; i < 17; i++)
            {
                rng.NextUInt();
            }
            Pcg32State etat = rng.Save();
            var premiere = new uint[100];
            for (int i = 0; i < premiere.Length; i++)
            {
                premiere[i] = rng.NextUInt();
            }
            rng.Restore(etat);
            for (int i = 0; i < premiere.Length; i++)
            {
                Assert.That(rng.NextUInt(), Is.EqualTo(premiere[i]));
            }

            var copie = new Pcg32(0UL, 0UL);
            copie.Restore(etat);
            Assert.That(copie.Save(), Is.EqualTo(etat));
        }

        [Test]
        public void Restore_IncrementPair_Exception()
        {
            var rng = new Pcg32(1UL, 1UL);
            Assert.Throws<ArgumentException>(() => rng.Restore(new Pcg32State(5UL, 4UL)));
        }

        [Test]
        public void ForStream_MemeGraineMemeNom_MemeSuite()
        {
            var a = Pcg32.ForStream(2026UL, "tir");
            var b = Pcg32.ForStream(2026UL, "tir");
            for (int i = 0; i < 100; i++)
            {
                Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
            }
        }

        // Valeur figée : le nom d'un flux est haché de façon stable (FNV-1a 64), pas par string.GetHashCode
        // (aléatoire d'un processus à l'autre). Changer cette valeur change toutes les parties et replays.
        [Test]
        public void ForStream_ValeurFigee_StableEntreProcessus()
        {
            Pcg32State etat = Pcg32.ForStream(1UL, "tir").Save();
            Assert.That(etat.Increment, Is.EqualTo(0xADE59C3288BF5049UL));
            Assert.That(Pcg32.ForStream(1UL, "tir").NextUInt(), Is.EqualTo(0x42DA4553u));
        }

        [Test]
        public void ForStream_NomVide_Exception()
        {
            Assert.Throws<ArgumentException>(() => Pcg32.ForStream(1UL, ""));
            Assert.Throws<ArgumentNullException>(() => Pcg32.ForStream(1UL, null!));
        }

        // Flux indépendants : les paires (a mod 16, b mod 16) tirées en parallèle sur deux flux de même graine
        // couvrent les 256 cases uniformément, et les suites diffèrent.
        [Test]
        public void ForStream_NomsDifferents_FluxIndependants()
        {
            var a = Pcg32.ForStream(2026UL, "tir");
            var b = Pcg32.ForStream(2026UL, "ia");
            const int tirages = 256_000;
            var compte = new long[256];
            int egaux = 0;
            for (int i = 0; i < tirages; i++)
            {
                uint x = a.NextUInt(), y = b.NextUInt();
                egaux += x == y ? 1 : 0;
                compte[((x & 15) << 4) | (y & 15)]++;
            }
            Assert.That(egaux, Is.LessThan(3));
            Assert.That(Chi2(compte, tirages / 256.0), Is.LessThan(Chi2_255ddl));
        }

        [Test]
        public void ForStream_GrainesDifferentes_SuitesDifferentes()
        {
            Assert.That(Pcg32.ForStream(1UL, "carte").NextUInt(), Is.Not.EqualTo(Pcg32.ForStream(2UL, "carte").NextUInt()));
        }
    }
}
