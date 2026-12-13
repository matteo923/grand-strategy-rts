namespace Sim.Tactical.Vehicles
{
    /// <summary>Composant interne d'un véhicule (T-S5-01) : nature et partie qui le contient.</summary>
    public readonly struct VehicleComponent
    {
        public VehicleComponent(ComponentKind kind, VehiclePart part)
        {
            Kind = kind;
            Part = part;
        }

        public ComponentKind Kind { get; }

        public VehiclePart Part { get; }
    }
}
