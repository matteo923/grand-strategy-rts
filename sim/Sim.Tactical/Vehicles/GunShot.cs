using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Dernier coup tiré par un canon (T-S5-06), pour la vue et les tests : ni hash ni snapshot. <see cref="Vehicle"/> = -1
    /// pour un coup manqué (aucun véhicule sur le trajet) ; <see cref="Outcome"/> n'a alors pas de sens.
    /// </summary>
    public readonly struct GunShot
    {
        public GunShot(int shell, FVec3 from, FVec3 to, int vehicle, ShotOutcome outcome)
        {
            Shell = shell;
            From = from;
            To = to;
            Vehicle = vehicle;
            Outcome = outcome;
        }

        /// <summary>Ligne de la dotation d'obus tirée.</summary>
        public int Shell { get; }

        /// <summary>Bouche du canon, en m.</summary>
        public FVec3 From { get; }

        /// <summary>Point d'impact sur le blindage, ou bout du tracé pour un coup manqué, en m.</summary>
        public FVec3 To { get; }

        /// <summary>Véhicule touché, -1 pour aucun.</summary>
        public int Vehicle { get; }

        public ShotOutcome Outcome { get; }
    }
}
