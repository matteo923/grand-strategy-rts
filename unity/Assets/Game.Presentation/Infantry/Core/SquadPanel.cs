#nullable enable
using System;
using Core.Data;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Panneau de l'escouade sélectionnée (T-S6-05), sans <c>UnityEngine</c> : une icône par soldat de l'escouade (morts compris,
    /// par indice croissant) avec santé, munitions du chargeur et suppression. Lecture seule de la simulation, sans allocation.
    /// </summary>
    public static class SquadPanel
    {
        /// <summary>
        /// Remplit <paramref name="icons"/> avec les soldats de <paramref name="squad"/> (au plus sa longueur) ; rend leur nombre.
        /// <paramref name="maxHitPoints"/> : points de vie d'un soldat indemne (fournis par la mise en place de la bataille).
        /// </summary>
        public static int Fill(InfantrySimulation sim, int squad, int maxHitPoints, DataRegistry<WeaponDefinition> weapons, Span<SoldierIcon> icons)
        {
            if (sim == null || weapons == null || maxHitPoints <= 0)
            {
                throw new ArgumentException("simulation, armes et points de vie maximaux requis");
            }
            Soldiers soldiers = sim.Soldiers;
            FireControl? fire = sim.Fire;
            int n = 0;
            for (int i = 0; i < soldiers.Count && n < icons.Length; i++)
            {
                if (soldiers.SquadOf(i) != squad)
                {
                    continue;
                }
                int weapon = fire == null ? -1 : fire.WeaponOf(i);
                icons[n++] = new SoldierIcon
                {
                    Soldier = i,
                    Role = soldiers.RoleOf(i),
                    HealthPercent = Math.Min(100, soldiers.HitPointsOf(i) * 100 / maxHitPoints),
                    AmmoPercent = weapon < 0 ? 0 : fire!.AmmoOf(i) * 100 / weapons[weapon].Magazine,
                    Suppression = fire?.Morale == null ? SuppressionLevel.Calm : fire.Morale.SuppressionLevelOf(i),
                    Dead = soldiers.IsDead(i),
                    Wounded = soldiers.StateOf(i) == SoldierState.Wounded,
                    Controlled = sim.Direct != null && sim.Direct.IsControlled(i),
                };
            }
            return n;
        }
    }
}
