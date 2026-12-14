namespace Sim.Tactical.Vehicles
{
    /// <summary>Issue d'un tir contre une face de blindage (T-S5-03). Valeurs stables.</summary>
    public enum ShotOutcome
    {
        /// <summary>Angle d'impact au-delà du seuil de ricochet, sans surcalibre : aucun dégât.</summary>
        Ricochet,

        /// <summary>Marge m &lt; 1 : arrêté par le blindage, aucun dégât interne.</summary>
        Stopped,

        /// <summary>Marge m ≥ 1 : percée, composants et équipiers touchés.</summary>
        Penetrated,
    }
}
