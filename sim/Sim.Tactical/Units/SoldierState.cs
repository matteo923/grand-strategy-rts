namespace Sim.Tactical.Units
{
    /// <summary>
    /// État d'un soldat (T-S3-01) : inactif, marche, visée, tir, rechargement, blessé, mort. Valeurs stables (hash,
    /// snapshots) : ajouter à la fin. <see cref="Dead"/> est définitif.
    /// </summary>
    public enum SoldierState : byte
    {
        Idle = 0,
        Moving = 1,
        Aiming = 2,
        Firing = 3,
        Reloading = 4,
        Wounded = 5,
        Dead = 6,
    }
}
