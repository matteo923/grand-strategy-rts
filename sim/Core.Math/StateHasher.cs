using System;
using System.Buffers.Binary;

namespace Core.Math
{
    /// <summary>
    /// Hash d'état 64 bits : xxHash64 en flux sur une suite canonique d'octets. Chaque valeur est écrite en
    /// little-endian à largeur fixe (<c>int</c> 4 octets, <c>long</c> 8, <c>bool</c> 1 octet valant 0 ou 1,
    /// <c>Fix</c> = sa valeur brute sur 8 octets, chaîne = longueur en <c>int</c> puis unités UTF-16 sur 2 octets).
    /// <see cref="Digest"/> rend donc exactement <c>XxHash64.Hash(octets écrits, graine)</c>, sur toute machine.
    /// L'appelant écrit les champs dans un ordre fixe (tableaux triés par identifiant, jamais un dictionnaire).
    /// Classe et non struct : copier un hacheur en cours dupliquerait son état en silence. Une seule allocation,
    /// à la construction ; les écritures n'allouent rien.
    /// </summary>
    public sealed class StateHasher
    {
        private readonly byte[] _buffer = new byte[XxHash64.StripeLength];
        private ulong _seed;
        private ulong _v1;
        private ulong _v2;
        private ulong _v3;
        private ulong _v4;
        private long _length;
        private int _buffered;

        public StateHasher(ulong seed = 0)
        {
            Reset(seed);
        }

        /// <summary>Nombre d'octets écrits depuis la construction ou le dernier <see cref="Reset"/>.</summary>
        public long Length => _length;

        /// <summary>Oublie tout ce qui a été écrit et repart avec la graine <paramref name="seed"/>.</summary>
        public void Reset(ulong seed)
        {
            _seed = seed;
            _v1 = unchecked(seed + XxHash64.Prime1 + XxHash64.Prime2);
            _v2 = unchecked(seed + XxHash64.Prime2);
            _v3 = seed;
            _v4 = unchecked(seed - XxHash64.Prime1);
            _length = 0;
            _buffered = 0;
        }

        public void Write(byte value)
        {
            _buffer[_buffered++] = value;
            _length++;
            if (_buffered == XxHash64.StripeLength)
            {
                FlushBuffer();
            }
        }

        public void Write(bool value) => Write(value ? (byte)1 : (byte)0);

        public void Write(int value) => Write(unchecked((uint)value));

        public void Write(uint value)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            Write(bytes);
        }

        public void Write(long value) => Write(unchecked((ulong)value));

        public void Write(ulong value)
        {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
            Write(bytes);
        }

        public void Write(Fix value) => Write(value.Raw);

        /// <summary>Longueur puis unités UTF-16 : <c>"ab","c"</c> et <c>"a","bc"</c> donnent des hashs distincts.</summary>
        public void Write(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            Write(value.Length);
            Span<byte> bytes = stackalloc byte[2];
            for (int i = 0; i < value.Length; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes, value[i]);
                Write(bytes);
            }
        }

        /// <summary>Octets bruts, dans l'ordre (par exemple un bloc déjà sérialisé).</summary>
        public void Write(ReadOnlySpan<byte> data)
        {
            _length += data.Length;
            if (_buffered > 0)
            {
                int take = System.Math.Min(XxHash64.StripeLength - _buffered, data.Length);
                data.Slice(0, take).CopyTo(new Span<byte>(_buffer, _buffered, take));
                _buffered += take;
                data = data.Slice(take);
                if (_buffered < XxHash64.StripeLength)
                {
                    return;
                }
                FlushBuffer();
            }
            while (data.Length >= XxHash64.StripeLength)
            {
                XxHash64.ConsumeStripe(data.Slice(0, XxHash64.StripeLength), ref _v1, ref _v2, ref _v3, ref _v4);
                data = data.Slice(XxHash64.StripeLength);
            }
            data.CopyTo(_buffer);
            _buffered = data.Length;
        }

        /// <summary>Hash de tout ce qui a été écrit. Non destructif : on peut continuer à écrire ensuite.</summary>
        public ulong Digest()
        {
            ulong h = _length >= XxHash64.StripeLength
                ? XxHash64.Converge(_v1, _v2, _v3, _v4)
                : unchecked(_seed + XxHash64.Prime5);
            return XxHash64.Finish(h, (ulong)_length, new ReadOnlySpan<byte>(_buffer, 0, _buffered));
        }

        private void FlushBuffer()
        {
            XxHash64.ConsumeStripe(_buffer, ref _v1, ref _v2, ref _v3, ref _v4);
            _buffered = 0;
        }
    }
}
