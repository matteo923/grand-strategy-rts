using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Première face de blindage franchie par un tir (T-S5-02) : paramètre <see cref="T"/> sur le segment du tir (dans
    /// [0, 1]), point d'impact, partie, face, blindage de la face (<see cref="VehicleDefinition.Armor"/>) et normale
    /// extérieure unitaire en repère monde, pente incluse (cos θ = -d·n, T-S5-03).
    /// </summary>
    public readonly struct ArmorHit
    {
        public ArmorHit(Fix t, FVec3 point, VehiclePart part, ArmorSide side, ArmorFace face, FVec3 normal)
        {
            T = t;
            Point = point;
            Part = part;
            Side = side;
            Face = face;
            Normal = normal;
        }

        public Fix T { get; }

        public FVec3 Point { get; }

        public VehiclePart Part { get; }

        public ArmorSide Side { get; }

        public ArmorFace Face { get; }

        public FVec3 Normal { get; }
    }
}
