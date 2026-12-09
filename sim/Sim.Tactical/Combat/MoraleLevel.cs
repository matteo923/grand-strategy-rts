namespace Sim.Tactical.Combat
{
    /// <summary>
    /// État d'une escouade selon son moral (T-S4-05) : ferme, ébranlée (refuse d'avancer), rupture (repli au point de
    /// ralliement), reddition (définitive). Valeurs ordonnées et stables (hash, snapshots) : ajouter à la fin.
    /// </summary>
    public enum MoraleLevel : byte
    {
        Steady = 0,
        Shaken = 1,
        Broken = 2,
        Surrendered = 3,
    }
}
