namespace Sim.Tactical.Vehicles
{
    /// <summary>Manœuvre en cours de l'IA subordonnée d'un véhicule (T-S5-08). Valeurs stables (snapshot).</summary>
    public enum VehicleManeuver : byte
    {
        /// <summary>À l'arrêt : face à la menace, ou en attente.</summary>
        Idle,

        /// <summary>Vers la destination de l'ordre.</summary>
        Moving,

        /// <summary>Recul sous le feu, en marche arrière.</summary>
        Recoil,

        /// <summary>Marche arrière pour se dégager d'un obstacle.</summary>
        Unstick,

        /// <summary>Détour de côté après le dégagement.</summary>
        Detour,

        /// <summary>Vers une position défilée.</summary>
        Defilade,

        /// <summary>Repli du véhicule endommagé.</summary>
        Retreat,
    }
}
