using Core.Math;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Lecture de visée d'un soldat (T-S6-02), rendue par <see cref="FireControl.ReadDirectAim"/> pour le réticule de la caméra
    /// épaule : cible courante (−1 : aucune), distance (celle de la cible, sinon la distance de repli demandée), probabilité de
    /// toucher qu'utilisera le prochain coup (<see cref="CombatRules.HitChance"/>, mêmes facteurs que le tir), visée et
    /// rechargement restants (ticks), munitions dans le chargeur.
    /// </summary>
    public readonly struct DirectAim
    {
        public DirectAim(int target, Fix distanceM, Fix hitChance, int aimTicksLeft, int reloadTicksLeft, int ammo)
        {
            Target = target;
            DistanceM = distanceM;
            HitChance = hitChance;
            AimTicksLeft = aimTicksLeft;
            ReloadTicksLeft = reloadTicksLeft;
            Ammo = ammo;
        }

        public int Target { get; }

        public Fix DistanceM { get; }

        /// <summary>P_touche du prochain coup ; sans cible : homme debout, à découvert, à <see cref="DistanceM"/>.</summary>
        public Fix HitChance { get; }

        public int AimTicksLeft { get; }

        public int ReloadTicksLeft { get; }

        public int Ammo { get; }
    }
}
