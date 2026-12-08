namespace Sim.Tactical.Navigation
{
    /// <summary>État d'une recherche découpée en tranches (T-S3-03).</summary>
    public enum SearchStatus : byte
    {
        Idle = 0,
        Running = 1,
        Found = 2,
        NotFound = 3,
    }
}
