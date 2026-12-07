using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Réglages de la navigation (T-S3-03), lus dans <c>data/base/units/navigation.json</c> (schéma
    /// <c>data/schemas/navigation.schema.json</c>). Le budget de la file est compté en cellules développées, pas en temps
    /// réel : la simulation reste déterministe, et la valeur est calibrée pour tenir 0,5 ms par tick. Immuable.
    /// </summary>
    public sealed class NavigationRules
    {
        private NavigationRules(JsonValue root)
        {
            ExpansionsPerTick = Int(root, "expansions_per_tick", 1, 1000000);
            JsonValue weight = root.Get("heuristic_weight");
            Fix heuristic = weight.AsFix();
            if (heuristic < Fix.One || heuristic > (Fix)3)
            {
                throw weight.Error($"« heuristic_weight » vaut {heuristic}, attendu entre 1 et 3");
            }
            HeuristicWeight256 = (long)(heuristic * (Fix)256);
            FlowFieldAboveMembers = Int(root, "flow_field_above_members", 1, 1000);
            StuckTicks = Int(root, "stuck_ticks", 1, 1000);
            JsonValue reach = root.Get("waypoint_reach_m");
            WaypointReach = reach.AsFix();
            if (WaypointReach < Fix.FromRatio(1, 20) || WaypointReach > (Fix)5)
            {
                throw reach.Error($"« waypoint_reach_m » vaut {WaypointReach}, attendu entre 0,05 et 5");
            }
            JsonValue crowd = root.Get("crowd_arrival_m");
            CrowdArrival = crowd.AsFix();
            if (CrowdArrival < Fix.Zero || CrowdArrival > (Fix)20)
            {
                throw crowd.Error($"« crowd_arrival_m » vaut {CrowdArrival}, attendu entre 0 et 20");
            }
        }

        /// <summary>Cellules développées au plus par tick (plus une recherche abstraite sur les clusters au plus).</summary>
        public int ExpansionsPerTick { get; }

        /// <summary>Facteur de l'heuristique octile en 256es (256 : admissible).</summary>
        public long HeuristicWeight256 { get; }

        /// <summary>Un groupe de strictement plus de soldats partage un champ de flux.</summary>
        public int FlowFieldAboveMembers { get; }

        /// <summary>Distance (m) à laquelle un point de passage intermédiaire est atteint.</summary>
        public Fix WaypointReach { get; }

        /// <summary>Ticks sans avancer avant l'état « débloquer » (nouvelle demande depuis la position courante).</summary>
        public int StuckTicks { get; }

        /// <summary>Distance (m) au but sous laquelle un soldat bloqué est tenu pour arrivé (foule autour du but).</summary>
        public Fix CrowdArrival { get; }

        public static NavigationRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new NavigationRules(reader.Parse(text, source));
        }

        private static int Int(JsonValue parent, string key, int min, int max)
        {
            JsonValue node = parent.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
