using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Core.Sim
{
    /// <summary>
    /// Replay = en-tête (version, hash des données, graine, intervalle) + commandes jouées + points de contrôle de hash.
    /// Format binaire, little-endian à largeur fixe :
    /// <c>"GSRP"</c>, format (int), version (int), hash des données (ulong), graine (ulong), intervalle (int),
    /// tick de fin (long), nombre de commandes (int), commandes (<see cref="Command.SerializedSize"/> octets :
    /// tick, joueur, séquence, type, A, B, C, D), nombre de points de contrôle (int), points (tick long, hash ulong).
    /// </summary>
    public sealed class Replay
    {
        /// <summary>Version du format de fichier ; un autre numéro est refusé à la lecture.</summary>
        public const int FormatVersion = 1;

        private static readonly byte[] Magic = { (byte)'G', (byte)'S', (byte)'R', (byte)'P' };

        public Replay(ReplayHeader header)
        {
            Header = header;
        }

        public ReplayHeader Header { get; }

        /// <summary>Commandes, triées par (tick, joueur, séquence).</summary>
        public List<Command> Commands { get; } = new List<Command>();

        /// <summary>Points de contrôle, par tick strictement croissant.</summary>
        public List<HashCheckpoint> Checkpoints { get; } = new List<HashCheckpoint>();

        /// <summary>Nombre de ticks joués par la partie enregistrée.</summary>
        public long EndTick { get; set; }

        public void Write(Stream output)
        {
            Span<byte> b = stackalloc byte[Command.SerializedSize];
            output.Write(Magic, 0, Magic.Length);
            WriteInt(output, b, FormatVersion);
            WriteInt(output, b, Header.Version);
            WriteLong(output, b, unchecked((long)Header.DataHash));
            WriteLong(output, b, unchecked((long)Header.Seed));
            WriteInt(output, b, Header.CheckpointInterval);
            WriteLong(output, b, EndTick);
            WriteInt(output, b, Commands.Count);
            foreach (var c in Commands)
            {
                BinaryPrimitives.WriteInt64LittleEndian(b, c.Tick);
                BinaryPrimitives.WriteInt32LittleEndian(b.Slice(8), c.Player);
                BinaryPrimitives.WriteInt32LittleEndian(b.Slice(12), c.Sequence);
                BinaryPrimitives.WriteInt32LittleEndian(b.Slice(16), c.Type);
                BinaryPrimitives.WriteInt64LittleEndian(b.Slice(20), c.A);
                BinaryPrimitives.WriteInt64LittleEndian(b.Slice(28), c.B);
                BinaryPrimitives.WriteInt64LittleEndian(b.Slice(36), c.C);
                BinaryPrimitives.WriteInt64LittleEndian(b.Slice(44), c.D);
                output.Write(b);
            }
            WriteInt(output, b, Checkpoints.Count);
            foreach (var p in Checkpoints)
            {
                WriteLong(output, b, p.Tick);
                WriteLong(output, b, unchecked((long)p.Hash));
            }
        }

        /// <summary>Lit un replay ; tout fichier abîmé, tronqué ou d'un autre format lève <see cref="InvalidDataException"/>.</summary>
        public static Replay Read(Stream input)
        {
            Span<byte> b = stackalloc byte[Command.SerializedSize];
            ReadExactly(input, b.Slice(0, 4));
            if (!b.Slice(0, 4).SequenceEqual(Magic))
            {
                throw new InvalidDataException("pas un replay (signature GSRP absente)");
            }
            int format = ReadInt(input, b);
            if (format != FormatVersion)
            {
                throw new InvalidDataException($"format de replay {format} non pris en charge (attendu {FormatVersion})");
            }
            int version = ReadInt(input, b);
            ulong dataHash = unchecked((ulong)ReadLong(input, b));
            ulong seed = unchecked((ulong)ReadLong(input, b));
            int interval = ReadInt(input, b);
            if (interval < 1)
            {
                throw new InvalidDataException($"intervalle de points de contrôle invalide : {interval}");
            }
            var replay = new Replay(new ReplayHeader(version, dataHash, seed, interval)) { EndTick = ReadLong(input, b) };
            int count = ReadCount(input, b);
            for (int i = 0; i < count; i++)
            {
                ReadExactly(input, b);
                var c = new Command(
                    BinaryPrimitives.ReadInt64LittleEndian(b),
                    BinaryPrimitives.ReadInt32LittleEndian(b.Slice(8)),
                    BinaryPrimitives.ReadInt32LittleEndian(b.Slice(12)),
                    BinaryPrimitives.ReadInt32LittleEndian(b.Slice(16)),
                    BinaryPrimitives.ReadInt64LittleEndian(b.Slice(20)),
                    BinaryPrimitives.ReadInt64LittleEndian(b.Slice(28)),
                    BinaryPrimitives.ReadInt64LittleEndian(b.Slice(36)),
                    BinaryPrimitives.ReadInt64LittleEndian(b.Slice(44)));
                if (c.Tick < 0 || (i > 0 && Command.CompareKeys(replay.Commands[i - 1], c) >= 0))
                {
                    throw new InvalidDataException($"commande {i} hors d'ordre ou en double : {c}");
                }
                replay.Commands.Add(c);
            }
            count = ReadCount(input, b);
            for (int i = 0; i < count; i++)
            {
                var p = new HashCheckpoint(ReadLong(input, b), unchecked((ulong)ReadLong(input, b)));
                if (p.Tick < 0 || (i > 0 && replay.Checkpoints[i - 1].Tick >= p.Tick))
                {
                    throw new InvalidDataException($"point de contrôle {i} hors d'ordre : tick {p.Tick}");
                }
                replay.Checkpoints.Add(p);
            }
            return replay;
        }

        private static void WriteInt(Stream s, Span<byte> b, int v)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b, v);
            s.Write(b.Slice(0, 4));
        }

        private static void WriteLong(Stream s, Span<byte> b, long v)
        {
            BinaryPrimitives.WriteInt64LittleEndian(b, v);
            s.Write(b.Slice(0, 8));
        }

        private static int ReadInt(Stream s, Span<byte> b)
        {
            ReadExactly(s, b.Slice(0, 4));
            return BinaryPrimitives.ReadInt32LittleEndian(b);
        }

        private static long ReadLong(Stream s, Span<byte> b)
        {
            ReadExactly(s, b.Slice(0, 8));
            return BinaryPrimitives.ReadInt64LittleEndian(b);
        }

        private static int ReadCount(Stream s, Span<byte> b)
        {
            int count = ReadInt(s, b);
            if (count < 0)
            {
                throw new InvalidDataException($"nombre d'éléments négatif : {count}");
            }
            return count;
        }

        private static void ReadExactly(Stream s, Span<byte> destination)
        {
            while (destination.Length > 0)
            {
                int n = s.Read(destination);
                if (n <= 0)
                {
                    throw new InvalidDataException("replay tronqué");
                }
                destination = destination.Slice(n);
            }
        }
    }
}
