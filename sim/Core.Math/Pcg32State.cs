using System;

namespace Core.Math
{
    /// <summary>
    /// État complet d'un <see cref="Pcg32"/> : à écrire dans le snapshot pour reprendre le flux au même point.
    /// <see cref="Increment"/> est toujours impair.
    /// </summary>
    public readonly struct Pcg32State : IEquatable<Pcg32State>
    {
        public readonly ulong State;
        public readonly ulong Increment;

        public Pcg32State(ulong state, ulong increment)
        {
            State = state;
            Increment = increment;
        }

        public bool Equals(Pcg32State other) => State == other.State && Increment == other.Increment;

        public override bool Equals(object obj) => obj is Pcg32State other && Equals(other);

        public override int GetHashCode() => unchecked(State ^ (Increment * 0x9E3779B97F4A7C15UL)).GetHashCode();

        public static bool operator ==(Pcg32State a, Pcg32State b) => a.Equals(b);

        public static bool operator !=(Pcg32State a, Pcg32State b) => !a.Equals(b);
    }
}
