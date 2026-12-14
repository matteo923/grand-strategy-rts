using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Pose d'un véhicule (T-S5-02) : point au sol sous le centre de la coque (m), cap de la coque (rad, avant = (cos, sin))
    /// et cap de la tourelle relatif à la coque (rad). Pas de roulis ni de tangage : la coque reste horizontale.
    /// </summary>
    public readonly struct VehiclePose
    {
        public VehiclePose(FVec3 position, Fix hullYaw, Fix turretYaw)
        {
            Position = position;
            HullYaw = hullYaw;
            TurretYaw = turretYaw;
        }

        public FVec3 Position { get; }

        public Fix HullYaw { get; }

        public Fix TurretYaw { get; }
    }
}
