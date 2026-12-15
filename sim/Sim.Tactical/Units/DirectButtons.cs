using System;

namespace Sim.Tactical.Units
{
    /// <summary>Boutons tenus d'une entrée directe (T-S6-01). Valeurs stables (commandes, replays, hash) : ajouter à la fin.</summary>
    [Flags]
    public enum DirectButtons : byte
    {
        None = 0,

        /// <summary>Gâchette tenue : tire à la cadence de l'arme sur la cible du cône de visée.</summary>
        Fire = 1,

        /// <summary>En train de viser : le réflexe « se coucher sous le feu » est suspendu.</summary>
        Aim = 2,

        /// <summary>Recharge si le chargeur n'est pas plein.</summary>
        Reload = 4,

        /// <summary>Course (debout seulement : accroupi et couché n'ont qu'une vitesse).</summary>
        Run = 8,
    }
}
