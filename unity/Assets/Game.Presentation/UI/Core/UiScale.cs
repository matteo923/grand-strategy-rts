using System;
using Core.Data;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Mise à l'échelle de l'interface (T-S6-09), en pourcentage entier : bornes, pas et défaut de
    /// <c>data/base/ui/ui_theme.json</c> (80 à 150 % par pas de 10). Sans <c>UnityEngine</c>.
    /// </summary>
    public sealed class UiScale
    {
        private UiScale(int min, int max, int step, int defaultPercent)
        {
            MinPercent = min;
            MaxPercent = max;
            StepPercent = step;
            DefaultPercent = defaultPercent;
        }

        public int MinPercent { get; }

        public int MaxPercent { get; }

        public int StepPercent { get; }

        public int DefaultPercent { get; }

        /// <summary>Taille d'un jeton (pixels à 100 %) à l'échelle donnée, arrondie au plus proche (moitié vers le haut).</summary>
        public static int Px(int basePx, int percent) => ((basePx * percent) + 50) / 100;

        /// <summary>Échelle ramenée entre les bornes, au pas le plus proche compté depuis le minimum.</summary>
        public int Clamp(int percent)
        {
            int p = Math.Min(MaxPercent, Math.Max(MinPercent, percent));
            int steps = ((p - MinPercent) + (StepPercent / 2)) / StepPercent;
            return Math.Min(MaxPercent, MinPercent + (steps * StepPercent));
        }

        public int Increase(int percent) => Clamp(Clamp(percent) + StepPercent);

        public int Decrease(int percent) => Clamp(Clamp(percent) - StepPercent);

        internal static UiScale Load(JsonValue v)
        {
            int min = v.Get("min_percent").AsInt(), max = v.Get("max_percent").AsInt();
            int step = v.Get("step_percent").AsInt(), def = v.Get("default_percent").AsInt();
            if (min < 1 || max < min || step < 1 || def < min || def > max || (def - min) % step != 0)
            {
                throw v.Error("échelle : min ≤ défaut ≤ max, pas positif, défaut sur un pas depuis le minimum");
            }
            return new UiScale(min, max, step, def);
        }
    }
}
