using System;

namespace Core.Sim
{
    /// <summary>
    /// En-tête d'un replay : version du jeu qui l'a produit, hash des données chargées (registre et mods),
    /// graine de la partie, intervalle des points de contrôle de hash (en ticks).
    /// </summary>
    public readonly struct ReplayHeader : IEquatable<ReplayHeader>
    {
        public readonly int Version;
        public readonly ulong DataHash;
        public readonly ulong Seed;
        public readonly int CheckpointInterval;

        public ReplayHeader(int version, ulong dataHash, ulong seed, int checkpointInterval)
        {
            if (checkpointInterval < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(checkpointInterval), "intervalle de points de contrôle < 1");
            }
            Version = version;
            DataHash = dataHash;
            Seed = seed;
            CheckpointInterval = checkpointInterval;
        }

        public bool Equals(ReplayHeader other) =>
            Version == other.Version && DataHash == other.DataHash && Seed == other.Seed
            && CheckpointInterval == other.CheckpointInterval;

        public override bool Equals(object obj) => obj is ReplayHeader other && Equals(other);

        public override int GetHashCode() => unchecked(Version * 31 + (int)DataHash) * 31 + (int)Seed;
    }
}
