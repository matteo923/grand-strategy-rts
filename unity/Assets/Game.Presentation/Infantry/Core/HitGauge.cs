#nullable enable
using System;
using Core.Math;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Jauge de chance de toucher au survol d'une cible (T-S6-07), sans <c>UnityEngine</c> : pour chaque soldat sélectionné du camp,
    /// P_touche d'un coup sur la cible (<see cref="FireControl.PreviewHitChance"/>, même calcul que le tir). Rien si la cible n'est
    /// pas un ennemi repéré par le camp (la jauge ne trahit pas un ennemi caché). Lecture seule, sans allocation.
    /// La chance de percer un véhicule a sa propre jauge (T-S5-09, <c>Ballistics.EstimatePenetrationChance</c>).
    /// </summary>
    public static class HitGauge
    {
        public static HitGaugeReading Read(InfantrySimulation sim, int side, UnitSelection selection, int target)
        {
            FireControl fire = sim.Fire ?? throw new InvalidOperationException("jauge : règles de combat requises");
            Visibility visibility = sim.Visibility ?? throw new InvalidOperationException("jauge : visibilité requise");
            if (selection == null)
            {
                throw new ArgumentNullException(nameof(selection));
            }
            if (visibility.SideOf(target) == side || !visibility.IsVisibleTo(side, target))
            {
                return default;
            }
            int shooters = 0;
            Fix sum = Fix.Zero, best = Fix.Zero;
            int n = Math.Min(selection.Capacity, sim.Soldiers.Count);
            for (int i = 0; i < n; i++)
            {
                if (!selection.IsSelected(i) || visibility.SideOf(i) != side)
                {
                    continue;
                }
                Fix p = fire.PreviewHitChance(i, target);
                if (p > Fix.Zero)
                {
                    shooters++;
                    sum += p;
                    best = Fix.Max(best, p);
                }
            }
            return shooters == 0 ? default : new HitGaugeReading(shooters, sum / (Fix)shooters, best);
        }
    }
}
