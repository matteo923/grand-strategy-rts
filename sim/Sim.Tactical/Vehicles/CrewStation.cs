namespace Sim.Tactical.Vehicles
{
    /// <summary>Poste d'équipage (T-S5-01), un membre : fonctions tenues et partie où il siège.</summary>
    public readonly struct CrewStation
    {
        public CrewStation(CrewRole roles, VehiclePart part)
        {
            Roles = roles;
            Part = part;
        }

        public CrewRole Roles { get; }

        public VehiclePart Part { get; }
    }
}
