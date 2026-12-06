namespace Sim.Tactical.Props
{
    /// <summary>Nature d'un segment de bâtiment (T-S2-02) ; valeurs stables, écrites <c>wall</c>, <c>roof</c>, <c>floor</c> dans les données.</summary>
    public enum SegmentKind : byte
    {
        Wall = 0,
        Roof = 1,
        Floor = 2,
    }
}
