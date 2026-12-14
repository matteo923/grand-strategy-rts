using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Boîte interne d'un composant ou d'un poste d'équipage (T-S5-02) : partie qui la contient, centre dans le repère de
    /// cette partie (origine au centre de la boîte de la partie, X devant, Y à gauche, Z en haut) et dimensions complètes, en m.
    /// </summary>
    public readonly struct InternalBox
    {
        public InternalBox(VehiclePart part, FVec3 center, FVec3 size)
        {
            Part = part;
            Center = center;
            Size = size;
        }

        public VehiclePart Part { get; }

        public FVec3 Center { get; }

        public FVec3 Size { get; }
    }
}
