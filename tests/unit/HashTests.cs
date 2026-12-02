// T-S1-04 : tests d'acceptation du hachage, écrits depuis la spécification du ticket :
// xxHash64 conforme aux vecteurs connus, StateHasher qui écrit les entiers dans un ordre canonique.
// Vecteurs : xsum_sanity_check de la référence C (Y. Collet, xxhash.c) et paquet Python `xxhash`
// (liaison de la bibliothèque C), recalculés pour cette PR.
using System;
using System.Text;
using Core.Math;
using NUnit.Framework;

namespace Tests.Unit
{
    [TestFixture]
    public class HashTests
    {
        private const ulong Prime32 = 2654435761UL;
        private const ulong Prime64 = 11400714785074694797UL;

        // Tampon de xsum_sanity_check : octet i = (générateur >> 56), générateur *= PRIME64 à chaque pas.
        private static byte[] SanityBuffer(int length)
        {
            var buffer = new byte[length];
            ulong generator = Prime32;
            for (int i = 0; i < length; i++)
            {
                buffer[i] = (byte)(generator >> 56);
                generator = unchecked(generator * Prime64);
            }
            return buffer;
        }

        [TestCase(0, 0UL, 0xEF46DB3751D8E999UL)]
        [TestCase(0, Prime32, 0xAC75FDA2929B17EFUL)]
        [TestCase(1, 0UL, 0xE934A84ADB052768UL)]
        [TestCase(1, Prime32, 0x5014607643A9B4C3UL)]
        [TestCase(14, 0UL, 0x8282DCC4994E35C8UL)]
        [TestCase(14, Prime32, 0xC3BD6BF63DEB6DF0UL)]
        [TestCase(222, 0UL, 0xB641AE8CB691C174UL)]
        [TestCase(222, Prime32, 0x20CB8AB7AE10C14AUL)]
        [TestCase(2367, 0UL, 0xA82418DDEC0EA581UL)]
        [TestCase(2367, Prime32, 0xA36A93C18052673AUL)]
        public void Hash_TamponDeReference_VecteurConnu(int length, ulong seed, ulong expected)
        {
            Assert.That(XxHash64.Hash(SanityBuffer(length), seed), Is.EqualTo(expected));
        }

        [TestCase("", 0xEF46DB3751D8E999UL)]
        [TestCase("a", 0xD24EC4F1A98C6E5BUL)]
        [TestCase("abc", 0x44BC2CF5AD770999UL)]
        [TestCase("Nobody inspects the spammish repetition", 0xFBCEA83C8A378BF1UL)]
        public void Hash_TexteAscii_VecteurConnu(string text, ulong expected)
        {
            Assert.That(XxHash64.Hash(Encoding.ASCII.GetBytes(text)), Is.EqualTo(expected));
        }

        [Test]
        public void Hash_SousTranche_NeLitQueLaTranche()
        {
            byte[] buffer = SanityBuffer(300);
            Assert.That(XxHash64.Hash(new ReadOnlySpan<byte>(buffer, 0, 222)), Is.EqualTo(0xB641AE8CB691C174UL));
        }

        // Ordre canonique : chaque entier en little-endian à largeur fixe, booléen sur un octet,
        // chaîne = longueur (int) puis unités UTF-16 en little-endian. Référence : struct.pack('<…') + xxhash.
        private static StateHasher Exemple(ulong seed)
        {
            var hasher = new StateHasher(seed);
            hasher.Write(1);
            hasher.Write(-2L);
            hasher.Write(ulong.MaxValue);
            hasher.Write(true);
            hasher.Write((byte)0x7F);
            hasher.Write(0xDEADBEEFu);
            hasher.Write("tir");
            return hasher;
        }

        [Test]
        public void Digest_SuiteDeValeurs_VecteurConnu()
        {
            Assert.That(Exemple(0).Digest(), Is.EqualTo(0xC4D6E7C70E6D4CDCUL));
            Assert.That(Exemple(42).Digest(), Is.EqualTo(0x7271DF6396492970UL));
        }

        [Test]
        public void Digest_Vide_EgalXxHash64DuVide()
        {
            Assert.That(new StateHasher(0).Digest(), Is.EqualTo(0xEF46DB3751D8E999UL));
        }

        [Test]
        public void Write_EntiersLittleEndian_EgalXxHash64DesOctets()
        {
            var hasher = new StateHasher(7);
            hasher.Write(0x0102030405060708L);
            hasher.Write(-1);
            hasher.Write(false);
            byte[] bytes = { 8, 7, 6, 5, 4, 3, 2, 1, 0xFF, 0xFF, 0xFF, 0xFF, 0 };
            Assert.That(hasher.Digest(), Is.EqualTo(XxHash64.Hash(bytes, 7)));
        }

        [Test]
        public void Write_Fix_EcritLaValeurBrute()
        {
            var a = new StateHasher(0);
            a.Write(Fix.FromRaw(-123456789012L));
            var b = new StateHasher(0);
            b.Write(-123456789012L);
            Assert.That(a.Digest(), Is.EqualTo(b.Digest()));
        }

        [Test]
        public void Write_OrdreDifferent_HashDifferent()
        {
            var a = new StateHasher(0);
            a.Write(1);
            a.Write(2);
            var b = new StateHasher(0);
            b.Write(2);
            b.Write(1);
            Assert.That(a.Digest(), Is.Not.EqualTo(b.Digest()));
        }

        [Test]
        public void Write_LargeurFixe_IntEtLongDistincts()
        {
            var a = new StateHasher(0);
            a.Write(5);
            var b = new StateHasher(0);
            b.Write(5L);
            Assert.That(a.Digest(), Is.Not.EqualTo(b.Digest()));
        }

        [Test]
        public void Write_Chaines_LongueurPrefixeeSansCollisionDeConcatenation()
        {
            var a = new StateHasher(0);
            a.Write("ab");
            a.Write("c");
            var b = new StateHasher(0);
            b.Write("a");
            b.Write("bc");
            Assert.That(a.Digest(), Is.Not.EqualTo(b.Digest()));
        }

        [Test]
        public void Digest_NonDestructif_PermetDeContinuer()
        {
            var hasher = new StateHasher(0);
            for (int i = 0; i < 10; i++)
            {
                hasher.Write((long)i);
            }
            ulong first = hasher.Digest();
            Assert.That(hasher.Digest(), Is.EqualTo(first));
            hasher.Write(10L);
            var reference = new StateHasher(0);
            for (int i = 0; i <= 10; i++)
            {
                reference.Write((long)i);
            }
            Assert.That(hasher.Digest(), Is.EqualTo(reference.Digest()));
        }

        [Test]
        public void Reset_NouvelleGraine_RepartDeZero()
        {
            StateHasher hasher = Exemple(0);
            hasher.Reset(42);
            Assert.That(hasher.Digest(), Is.EqualTo(new StateHasher(42).Digest()));
            Assert.That(hasher.Length, Is.EqualTo(0));
        }

        [Test]
        public void Write_LongFlux_EgalXxHash64EnUnBloc()
        {
            byte[] buffer = SanityBuffer(2367);
            var hasher = new StateHasher(Prime32);
            hasher.Write(new ReadOnlySpan<byte>(buffer, 0, 5));
            for (int i = 5; i < 1000; i++)
            {
                hasher.Write(buffer[i]);
            }
            hasher.Write(new ReadOnlySpan<byte>(buffer, 1000, 1367));
            Assert.That(hasher.Length, Is.EqualTo(2367));
            Assert.That(hasher.Digest(), Is.EqualTo(0xA36A93C18052673AUL));
        }

        [Test]
        public void Write_ChaineNulle_Refusee()
        {
            Assert.Throws<ArgumentNullException>(() => new StateHasher(0).Write((string)null!));
        }
    }
}
