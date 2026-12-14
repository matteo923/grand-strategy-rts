namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// État d'un équipier (T-S5-04) : valide, blessé (hors de combat, reste à bord), tué, sorti (équipage qui abandonne le
    /// véhicule ; l'appelant en fait des soldats). Valeurs stables.
    /// </summary>
    public enum CrewStatus : byte
    {
        Active = 0,
        Wounded = 1,
        Dead = 2,
        BailedOut = 3,
    }
}
