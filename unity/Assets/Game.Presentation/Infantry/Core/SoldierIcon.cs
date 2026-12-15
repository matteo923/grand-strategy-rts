using Sim.Tactical.Combat;

namespace Game.Presentation.Infantry
{
    /// <summary>Icône d'un soldat dans le panneau d'escouade (T-S6-05) : copie de l'état lu dans la simulation.</summary>
    public struct SoldierIcon
    {
        /// <summary>Indice du soldat dans <c>Soldiers</c>.</summary>
        public int Soldier;

        /// <summary>Rôle (rang du registre des rôles).</summary>
        public int Role;

        /// <summary>Points de vie restants, en pourcentage du maximum (0 à 100, arrondi vers le bas).</summary>
        public int HealthPercent;

        /// <summary>Munitions du chargeur, en pourcentage de sa capacité (0 sans arme).</summary>
        public int AmmoPercent;

        public SuppressionLevel Suppression;

        public bool Dead;

        /// <summary>Blessé grave (immobile).</summary>
        public bool Wounded;

        /// <summary>Tenu en contrôle direct par un joueur.</summary>
        public bool Controlled;
    }
}
