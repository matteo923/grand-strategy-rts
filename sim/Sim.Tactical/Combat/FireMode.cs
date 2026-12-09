namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Mode de tir d'un soldat (T-S4-03) : à volonté, riposte seulement (contre une cible qui vise notre escouade), ne pas
    /// tirer, couvrir un secteur (cibles dans l'angle autour d'une direction). Valeurs stables (hash, snapshots, commandes) :
    /// ajouter à la fin.
    /// </summary>
    public enum FireMode : byte
    {
        FireAtWill = 0,
        ReturnFire = 1,
        HoldFire = 2,
        CoverSector = 3,
    }
}
