using System;
using System.Buffers.Binary;
using System.IO;
using Core.Math;

namespace Core.Sim
{
    /// <summary>
    /// Lecteur de snapshot (format : <see cref="SnapshotWriter"/>). Lecture stricte : signature, format, version,
    /// troncature, booléen hors {0, 1}, nombre impossible et somme de contrôle fausse lèvent
    /// <see cref="InvalidDataException"/>. Relire les champs dans l'ordre d'écriture, puis appeler <see cref="ReadEnd"/>.
    /// </summary>
    public sealed class SnapshotReader
    {
        private const int ChecksumSize = 8;

        private readonly Stream _input;
        private readonly StateHasher _hasher = new StateHasher(0);
        private readonly byte[] _scratch = new byte[8];

        /// <summary>Lit et vérifie l'en-tête.</summary>
        public SnapshotReader(Stream input)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            Take(4);
            if (!new ReadOnlySpan<byte>(_scratch, 0, 4).SequenceEqual(SnapshotWriter.Magic))
            {
                throw new InvalidDataException("pas un snapshot (signature GSRS absente)");
            }
            int format = ReadInt32();
            if (format != SnapshotWriter.FormatVersion)
            {
                throw new InvalidDataException($"format de snapshot {format} non pris en charge (attendu {SnapshotWriter.FormatVersion})");
            }
            Version = ReadInt32();
            if (Version < 1)
            {
                throw new InvalidDataException($"version de snapshot invalide : {Version}");
            }
        }

        /// <summary>Version du format de la simulation qui a écrit ce snapshot.</summary>
        public int Version { get; }

        public byte ReadByte()
        {
            Take(1);
            return _scratch[0];
        }

        public bool ReadBool()
        {
            byte b = ReadByte();
            if (b > 1)
            {
                throw new InvalidDataException($"booléen invalide : {b}");
            }
            return b == 1;
        }

        public int ReadInt32()
        {
            Take(4);
            return BinaryPrimitives.ReadInt32LittleEndian(_scratch);
        }

        public uint ReadUInt32() => unchecked((uint)ReadInt32());

        public long ReadInt64()
        {
            Take(8);
            return BinaryPrimitives.ReadInt64LittleEndian(_scratch);
        }

        public ulong ReadUInt64() => unchecked((ulong)ReadInt64());

        public Fix ReadFix() => Fix.FromRaw(ReadInt64());

        public Pcg32State ReadPcg32()
        {
            ulong state = ReadUInt64();
            return new Pcg32State(state, ReadUInt64());
        }

        /// <summary>
        /// Nombre d'éléments écrit par <see cref="SnapshotWriter.WriteCount"/>, chacun d'au moins
        /// <paramref name="elementSize"/> octets. Négatif, ou plus grand que ce qui reste du flux (s'il est
        /// positionnable) : <see cref="InvalidDataException"/>, avant toute allocation.
        /// </summary>
        public int ReadCount(int elementSize)
        {
            if (elementSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(elementSize), elementSize, "Taille d'élément d'au moins 1 octet.");
            }
            int count = ReadInt32();
            if (count < 0)
            {
                throw new InvalidDataException($"nombre d'éléments négatif : {count}");
            }
            if (_input.CanSeek && (long)count * elementSize > _input.Length - _input.Position - ChecksumSize)
            {
                throw new InvalidDataException($"{count} éléments annoncés, plus que le snapshot n'en contient");
            }
            return count;
        }

        public string ReadString()
        {
            int length = ReadCount(2);
            var chars = new char[length];
            for (int i = 0; i < length; i++)
            {
                Take(2);
                chars[i] = (char)BinaryPrimitives.ReadUInt16LittleEndian(_scratch);
            }
            return new string(chars);
        }

        /// <summary>
        /// Vérifie la somme de contrôle et la fin du flux. Un champ non lu, un octet altéré ou des octets en trop
        /// lèvent <see cref="InvalidDataException"/>.
        /// </summary>
        public void ReadEnd()
        {
            ulong expected = _hasher.Digest();
            Fill(new Span<byte>(_scratch, 0, ChecksumSize));
            if (BinaryPrimitives.ReadUInt64LittleEndian(_scratch) != expected)
            {
                throw new InvalidDataException("somme de contrôle du snapshot invalide (octet altéré ou champ non lu)");
            }
            if (_input.Read(new Span<byte>(_scratch, 0, 1)) > 0)
            {
                throw new InvalidDataException("octets en trop après la somme de contrôle du snapshot");
            }
        }

        private void Take(int count)
        {
            var span = new Span<byte>(_scratch, 0, count);
            Fill(span);
            _hasher.Write(span);
        }

        private void Fill(Span<byte> destination)
        {
            while (destination.Length > 0)
            {
                int n = _input.Read(destination);
                if (n <= 0)
                {
                    throw new InvalidDataException("snapshot tronqué");
                }
                destination = destination.Slice(n);
            }
        }
    }
}
