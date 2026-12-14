namespace Sim.Tactical.Vehicles
{
    /// <summary>État d'un véhicule (T-S5-04) : équipé, abandonné (capturable, réparable par une équipe), détruit (définitif). Valeurs stables.</summary>
    public enum VehicleCondition : byte
    {
        Crewed = 0,
        Abandoned = 1,
        Destroyed = 2,
    }
}
