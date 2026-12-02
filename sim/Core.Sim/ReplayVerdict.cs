namespace Core.Sim
{
    /// <summary>
    /// Verdict d'un replay : statut, tick concerné (premier point de contrôle divergent, ou fin du replay si
    /// tout concorde), hash attendu et hash obtenu (nuls hors <see cref="ReplayStatus.HashMismatch"/>).
    /// </summary>
    public readonly struct ReplayVerdict
    {
        public readonly ReplayStatus Status;
        public readonly long Tick;
        public readonly ulong Expected;
        public readonly ulong Actual;

        public ReplayVerdict(ReplayStatus status, long tick, ulong expected, ulong actual)
        {
            Status = status;
            Tick = tick;
            Expected = expected;
            Actual = actual;
        }

        public bool IsOk => Status == ReplayStatus.Ok;

        public override string ToString() => $"{Status} au tick {Tick} (attendu {Expected:X16}, obtenu {Actual:X16})";
    }
}
