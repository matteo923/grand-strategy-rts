namespace Sim.Tactical.Units
{
    /// <summary>
    /// Genre d'un ordre d'infanterie (T-S3-05). Valeurs stables (hash, snapshots) : ajouter à la fin.
    /// </summary>
    public enum OrderKind : byte
    {
        None = 0,
        Move = 1,
        MoveFast = 2,
        Sneak = 3,
        Hold = 4,
        Face = 5,
        Garrison = 6,
        Retreat = 7,
        Follow = 8,
    }
}
