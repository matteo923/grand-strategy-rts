// T-S3-06 : tracé des chemins et aperçu du trajet, logique pure. Le tracé lit le chemin lissé du Navigator (points de
// passage restants) ; l'aperçu, avant le clic droit, est un segment du point de départ au curseur, coloré selon que la
// cellule visée est franchissable : aucune recherche de chemin côté présentation (elle seule est tranchée et déterministe).
using System;
using Core.Math;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;

namespace Game.Presentation.Selection
{
    public static class PathTrace
    {
        /// <summary>
        /// Écrit la position du soldat puis ses points de passage restants (le dernier = but) ; seulement la position s'il n'a
        /// pas de chemin (en attente, champ de flux, arrivé). Retourne le nombre de points écrits (tronqué à la sortie).
        /// </summary>
        public static int Route(Soldiers soldiers, Navigator navigator, int soldier, Span<FVec2> output)
        {
            if (output.Length == 0)
            {
                return 0;
            }
            output[0] = soldiers.PositionOf(soldier);
            int n = 1;
            int current = navigator.CurrentWaypoint(soldier);
            if (current < 0)
            {
                return n;
            }
            int count = navigator.WaypointCount(soldier);
            for (int k = current; k < count && n < output.Length; k++)
            {
                output[n++] = navigator.Waypoint(soldier, k);
            }
            return n;
        }

        /// <summary>Départ de l'aperçu : la position, ou avec Maj (ordre mis en file) la fin du trajet en cours.</summary>
        public static FVec2 PreviewStart(Soldiers soldiers, Navigator navigator, int soldier, bool queued)
        {
            if (queued && navigator.CurrentWaypoint(soldier) >= 0)
            {
                return navigator.Waypoint(soldier, navigator.WaypointCount(soldier) - 1);
            }
            return soldiers.PositionOf(soldier);
        }

        /// <summary>Vrai si le point est sur la carte et sa cellule franchissable (poids de navigation non nul).</summary>
        public static bool IsReachable(NavGrid grid, FVec2 point)
        {
            if (point.X < Fix.Zero || point.Y < Fix.Zero || point.X >= (Fix)grid.Width || point.Y >= (Fix)grid.Height)
            {
                return false;
            }
            return grid.WeightAt(((int)point.Y * grid.Width) + (int)point.X) != 0;
        }
    }
}
