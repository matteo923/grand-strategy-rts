using System;
using Core.Data;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Règles de la navigation (T-S3-03), lues dans <c>data/base/units/navigation.json</c> (schéma
    /// <c>data/schemas/navigation.schema.json</c>) : taille des clusters, seuil du champ de flux, budget de la file de
    /// requêtes par tick (en unités de travail déterministes, calibré pour 0,5 ms), marge du champ de flux, seuil de
    /// l'état « débloquer » (T-S3-08).
    /// </summary>
    public sealed class NavigationRules
    {
        private static readonly string[] Keys =
            { "cluster_size_cells", "flow_field_group_threshold", "work_units_per_tick", "flow_field_margin_cells", "stuck_ticks", "certainty", "sources" };

        private NavigationRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            ClusterSize = Integer(root, "cluster_size_cells", 4, 256);
            FlowFieldGroupThreshold = Integer(root, "flow_field_group_threshold", 1, 10000);
            WorkUnitsPerTick = Integer(root, "work_units_per_tick", 1, 10000000);
            FlowFieldMargin = Integer(root, "flow_field_margin_cells", 0, 1024);
            StuckTicks = Integer(root, "stuck_ticks", 1, 1200);
        }

        /// <summary>Côté d'un cluster du graphe abstrait, en cellules.</summary>
        public int ClusterSize { get; }

        /// <summary>Un ordre de groupe passe par un champ de flux au-delà de ce nombre de destinations (strictement).</summary>
        public int FlowFieldGroupThreshold { get; }

        /// <summary>Budget de travail de la file de requêtes par tick (cellules ou nœuds développés, cellules lissées).</summary>
        public int WorkUnitsPerTick { get; }

        /// <summary>Marge du champ de flux autour du rectangle englobant soldats et destinations, en cellules.</summary>
        public int FlowFieldMargin { get; }

        /// <summary>
        /// Débloquer (T-S3-08) : ticks consécutifs de pas droit refusé par le terrain après lesquels un soldat qui suit un
        /// chemin ou un champ de flux redemande un chemin depuis sa position.
        /// </summary>
        public int StuckTicks { get; }

        public static NavigationRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new NavigationRules(reader.Parse(text, source));
        }

        private static int Integer(JsonValue root, string name, int min, int max)
        {
            JsonValue node = root.Get(name);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"{name} : entier entre {min} et {max} attendu");
            }
            return value;
        }
    }
}
