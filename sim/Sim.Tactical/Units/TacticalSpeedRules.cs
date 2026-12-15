using System;
using Core.Data;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Vitesses de la bataille tactique (T-S6-04), lues dans <c>data/base/units/tactical_speeds.json</c> (schéma
    /// <c>data/schemas/tactical_speeds.schema.json</c>) : pourcentages entiers de la vitesse normale, 0 = pause.
    /// </summary>
    public sealed class TacticalSpeedRules
    {
        private static readonly string[] Keys = { "certainty", "default_percent", "sources", "speeds_percent" };

        private readonly int[] _speeds;

        private TacticalSpeedRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            JsonValue list = root.Get("speeds_percent");
            _speeds = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                _speeds[i] = list[i].AsInt();
            }
            JsonValue node = root.Get("default_percent");
            DefaultPercent = node.AsInt();
            string problem = SimSpeed.Check(_speeds, DefaultPercent);
            if (problem != null)
            {
                throw list.Error(problem);
            }
        }

        /// <summary>Vitesses permises, croissantes (copie).</summary>
        public int[] SpeedsPercent => (int[])_speeds.Clone();

        /// <summary>Vitesse au début d'une bataille solo.</summary>
        public int DefaultPercent { get; }

        /// <summary>Vitesse d'une bataille : réglable en solo, figée à la normale en multijoueur.</summary>
        public SimSpeed CreateSpeed(bool solo) => new SimSpeed(_speeds, DefaultPercent, solo);

        public static TacticalSpeedRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new TacticalSpeedRules(reader.Parse(text, source));
        }
    }
}
