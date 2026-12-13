using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Boîte interne traversée par un tir (T-S5-02) : composant ou poste (rang dans <see cref="VehicleDefinition.Components"/>
    /// ou <see cref="VehicleDefinition.Crew"/>), paramètres d'entrée et de sortie sur le segment du tir, dans [0, 1].
    /// </summary>
    public readonly struct InternalHit
    {
        public InternalHit(InternalKind kind, int index, Fix enter, Fix exit)
        {
            Kind = kind;
            Index = index;
            Enter = enter;
            Exit = exit;
        }

        public InternalKind Kind { get; }

        public int Index { get; }

        public Fix Enter { get; }

        public Fix Exit { get; }
    }
}
