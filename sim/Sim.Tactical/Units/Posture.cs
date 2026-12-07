namespace Sim.Tactical.Units
{
    /// <summary>Posture d'un soldat (T-S3-01). Valeurs stables (hash, snapshots) : ajouter à la fin.</summary>
    public enum Posture : byte
    {
        Standing = 0,
        Crouched = 1,
        Prone = 2,
    }
}
