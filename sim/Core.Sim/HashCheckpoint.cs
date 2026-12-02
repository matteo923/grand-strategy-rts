namespace Core.Sim
{
    /// <summary>Point de contrôle d'un replay : hash de l'état après <see cref="Tick"/> ticks joués.</summary>
    public readonly struct HashCheckpoint : System.IEquatable<HashCheckpoint>
    {
        public readonly long Tick;
        public readonly ulong Hash;

        public HashCheckpoint(long tick, ulong hash)
        {
            Tick = tick;
            Hash = hash;
        }

        public bool Equals(HashCheckpoint other) => Tick == other.Tick && Hash == other.Hash;

        public override bool Equals(object obj) => obj is HashCheckpoint other && Equals(other);

        public override int GetHashCode() => unchecked((int)Tick * 31 + (int)Hash);

        public override string ToString() => $"({Tick}, {Hash:X16})";
    }
}
