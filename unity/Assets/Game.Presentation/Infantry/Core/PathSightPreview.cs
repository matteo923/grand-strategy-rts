using System;
using Core.Math;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Aperçu de la ligne de vue le long d'un trajet (T-S6-07), sans <c>UnityEngine</c> : échantillons au départ puis tous les
    /// <c>step</c> mètres le long de la ligne brisée (départ, points de passage), arrivée comprise ; un échantillon est exposé si un
    /// ennemi connu du camp (positions vues ou mémorisées, <see cref="EnemyMemory.CopyThreats"/>) le voit, à moins de la portée de
    /// vue, par la ligne de vue de la simulation (<see cref="Visibility.HasLineOfSight(FVec2, Posture, FVec2, Posture)"/>).
    /// Lecture seule, sans allocation ; au-delà de la capacité des tampons, le reste du trajet n'est pas évalué.
    /// </summary>
    public static class PathSightPreview
    {
        /// <summary>Remplit <paramref name="samples"/> et <paramref name="exposed"/> ; rend le nombre d'échantillons.</summary>
        public static int Compute(Visibility visibility, FVec2 start, ReadOnlySpan<FVec2> waypoints, Posture posture,
            ReadOnlySpan<FVec2> threats, ReadOnlySpan<Posture> threatPostures, Fix step, Span<FVec2> samples, Span<bool> exposed)
        {
            if (visibility == null)
            {
                throw new ArgumentNullException(nameof(visibility));
            }
            if (step <= Fix.Zero || threatPostures.Length < threats.Length)
            {
                throw new ArgumentException("pas positif et une posture par menace attendus");
            }
            int capacity = Math.Min(samples.Length, exposed.Length), n = 0;
            Fix carry = Fix.Zero; // distance du prochain échantillon depuis le début du tronçon
            FVec2 a = start;
            for (int k = 0; k < waypoints.Length && n < capacity; k++)
            {
                FVec2 d = waypoints[k] - a;
                Fix length = d.Length;
                for (; carry <= length && n < capacity; carry += step)
                {
                    samples[n++] = length == Fix.Zero ? a : a + (d * (carry / length));
                }
                carry -= length;
                a = waypoints[k];
            }
            if (n < capacity && (n == 0 || samples[n - 1] != a))
            {
                samples[n++] = a; // arrivée
            }
            Fix range2 = visibility.Rules.MaxRange * visibility.Rules.MaxRange;
            for (int s = 0; s < n; s++)
            {
                bool seen = false;
                for (int t = 0; t < threats.Length && !seen; t++)
                {
                    seen = FVec2.DistanceSquared(samples[s], threats[t]) < range2
                        && visibility.HasLineOfSight(threats[t], threatPostures[t], samples[s], posture);
                }
                exposed[s] = seen;
            }
            return n;
        }
    }
}
