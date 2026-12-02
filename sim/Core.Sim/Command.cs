using System;

namespace Core.Sim
{
    /// <summary>
    /// Commande d'un joueur ou de l'IA, horodatée au tick où elle est jouée. Clé d'ordre total :
    /// (<see cref="Tick"/>, <see cref="Player"/>, <see cref="Sequence"/>), unique dans une partie.
    /// Taille fixe et sans référence : sérialisable telle quelle, copiable sans allocation. <see cref="Type"/>
    /// désigne le verbe (défini par chaque simulation), <see cref="A"/> à <see cref="D"/> ses arguments entiers
    /// (identifiants, coordonnées en <c>Fix.Raw</c>…).
    /// </summary>
    public readonly struct Command : IEquatable<Command>
    {
        /// <summary>Taille d'une commande sérialisée (octets) : 8 + 3 x 4 + 4 x 8.</summary>
        public const int SerializedSize = 52;

        public readonly long Tick;
        public readonly int Player;
        public readonly int Sequence;
        public readonly int Type;
        public readonly long A;
        public readonly long B;
        public readonly long C;
        public readonly long D;

        public Command(long tick, int player, int sequence, int type, long a, long b, long c, long d)
        {
            Tick = tick;
            Player = player;
            Sequence = sequence;
            Type = type;
            A = a;
            B = b;
            C = c;
            D = d;
        }

        /// <summary>Compare les clés (tick, joueur, séquence) seulement.</summary>
        public static int CompareKeys(in Command x, in Command y)
        {
            if (x.Tick != y.Tick)
            {
                return x.Tick < y.Tick ? -1 : 1;
            }
            if (x.Player != y.Player)
            {
                return x.Player < y.Player ? -1 : 1;
            }
            return x.Sequence == y.Sequence ? 0 : (x.Sequence < y.Sequence ? -1 : 1);
        }

        public bool Equals(Command other) =>
            Tick == other.Tick && Player == other.Player && Sequence == other.Sequence && Type == other.Type
            && A == other.A && B == other.B && C == other.C && D == other.D;

        public override bool Equals(object obj) => obj is Command other && Equals(other);

        public override int GetHashCode() => unchecked((int)Tick * 31 + Player) * 31 + Sequence;

        public override string ToString() => $"Command(t={Tick}, j={Player}, s={Sequence}, type={Type}, {A}, {B}, {C}, {D})";
    }
}
