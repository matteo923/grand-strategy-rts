namespace Game.Presentation.Infantry
{
    /// <summary>Événement du fil (T-S6-05) : genre, escouade concernée (−1 si aucune) et tick de simulation où il a été vu.</summary>
    public readonly struct TacticalEvent
    {
        public TacticalEvent(TacticalEventKind kind, int squad, long tick)
        {
            Kind = kind;
            Squad = squad;
            Tick = tick;
        }

        public TacticalEventKind Kind { get; }

        public int Squad { get; }

        public long Tick { get; }
    }
}
