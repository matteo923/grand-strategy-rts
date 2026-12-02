using System;
using System.Buffers.Binary;
using System.IO;
using Core.Math;

namespace Core.Sim
{
    /// <summary>
    /// Écrivain de snapshot binaire versionné. Chaque simulation écrit ses champs un par un, dans un ordre fixe
    /// (aucune réflexion) ; le lecteur relit les mêmes champs dans le même ordre (<see cref="SnapshotReader"/>).
    /// Format, little-endian à largeur fixe : <c>"GSRS"</c>, format du conteneur (int, <see cref="FormatVersion"/>),
    /// version de la simulation (int, ≥ 1), champs, puis somme xxHash64 (graine 0) de tous les octets précédents.
    /// Types : octet, bool (0 ou 1), int, uint, long, ulong (4 ou 8 octets), <see cref="Fix"/> = <c>Raw</c>,
    /// chaîne = longueur (int) + unités UTF-16, <see cref="Pcg32State"/> = état puis incrément, nombre = int.
    /// </summary>
    public sealed class SnapshotWriter
    {
        /// <summary>Version du conteneur (en-tête, types, somme) ; distincte de la version de la simulation.</summary>
        public const int FormatVersion = 1;

        internal static readonly byte[] Magic = { (byte)'G', (byte)'S', (byte)'R', (byte)'S' };

        private readonly Stream _output;
        private readonly StateHasher _hasher = new StateHasher(0);
        private readonly byte[] _scratch = new byte[8];
        private bool _completed;

        /// <summary>Écrit l'en-tête ; <paramref name="version"/> est la version du format de la simulation.</summary>
        public SnapshotWriter(Stream output, int version)
        {
            if (version < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(version), version, "La version d'un snapshot commence à 1.");
            }
            _output = output ?? throw new ArgumentNullException(nameof(output));
            Version = version;
            Put(Magic);
            WriteInt32(FormatVersion);
            WriteInt32(version);
        }

        public int Version { get; }

        public void WriteByte(byte value)
        {
            _scratch[0] = value;
            Put(new ReadOnlySpan<byte>(_scratch, 0, 1));
        }

        public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

        public void WriteInt32(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(_scratch, value);
            Put(new ReadOnlySpan<byte>(_scratch, 0, 4));
        }

        public void WriteUInt32(uint value) => WriteInt32(unchecked((int)value));

        public void WriteInt64(long value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(_scratch, value);
            Put(new ReadOnlySpan<byte>(_scratch, 0, 8));
        }

        public void WriteUInt64(ulong value) => WriteInt64(unchecked((long)value));

        public void WriteFix(Fix value) => WriteInt64(value.Raw);

        public void WritePcg32(Pcg32State value)
        {
            WriteUInt64(value.State);
            WriteUInt64(value.Increment);
        }

        /// <summary>Nombre d'éléments d'un tableau, écrit avant ses éléments (relu par <see cref="SnapshotReader.ReadCount"/>).</summary>
        public void WriteCount(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Nombre d'éléments négatif.");
            }
            WriteInt32(count);
        }

        public void WriteString(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            WriteInt32(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(_scratch, value[i]);
                Put(new ReadOnlySpan<byte>(_scratch, 0, 2));
            }
        }

        /// <summary>Écrit la somme de contrôle ; plus aucune écriture n'est possible ensuite.</summary>
        public void Complete()
        {
            EnsureOpen();
            BinaryPrimitives.WriteUInt64LittleEndian(_scratch, _hasher.Digest());
            _output.Write(new ReadOnlySpan<byte>(_scratch, 0, 8));
            _completed = true;
        }

        private void Put(ReadOnlySpan<byte> bytes)
        {
            EnsureOpen();
            _hasher.Write(bytes);
            _output.Write(bytes);
        }

        private void EnsureOpen()
        {
            if (_completed)
            {
                throw new InvalidOperationException("Snapshot déjà terminé par Complete().");
            }
        }
    }
}
