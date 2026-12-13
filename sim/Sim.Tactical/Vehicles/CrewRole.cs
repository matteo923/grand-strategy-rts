namespace Sim.Tactical.Vehicles
{
    /// <summary>Fonctions d'un poste d'équipage (T-S5-01), combinables ; <see cref="Crewman"/> : servant.</summary>
    [System.Flags]
    public enum CrewRole
    {
        Commander = 1,
        Gunner = 2,
        Loader = 4,
        Driver = 8,
        RadioOperator = 16,
        Crewman = 32,
    }
}
