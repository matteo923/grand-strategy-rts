using Core.Data;
using Core.Math;
using Game.Presentation.Terrain;
using Sim.Tactical.Units;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Réglages de <c>data/base/render/legibility.json</c> (T-S6-07) : estompage des dernières positions ennemies connues, pas et
    /// plafond des échantillons de l'aperçu de ligne de vue, taille et couleurs de la jauge de survol. Présentation seulement ;
    /// sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>. Bornes vérifiées par le schéma.
    /// </summary>
    public sealed class LegibilitySettings
    {
        private LegibilitySettings(JsonValue root)
        {
            MemoryFadeSeconds = root.Get("memory_fade_s").AsInt();
            PathSampleM = (Fix)root.Get("path_sample_m").AsInt();
            PathMaxSamples = root.Get("path_max_samples").AsInt();
            GaugeWidthPx = root.Get("gauge_width_px").AsInt();
            GaugeHeightPx = root.Get("gauge_height_px").AsInt();
            GaugeEmpty = Rgb(root.Get("gauge_empty"));
            GaugeLow = Rgb(root.Get("gauge_low"));
            GaugeHigh = Rgb(root.Get("gauge_high"));
            PathHidden = Rgb(root.Get("path_hidden"));
            PathExposed = Rgb(root.Get("path_exposed"));
            Ghost = Rgb(root.Get("ghost"));
            if (MemoryFadeSeconds < 1 || PathSampleM <= Fix.Zero || PathMaxSamples < 2)
            {
                throw root.Error("estompage, pas des échantillons et plafond doivent être positifs");
            }
        }

        /// <summary>Durée d'estompage d'un ennemi perdu de vue, en secondes de bataille.</summary>
        public int MemoryFadeSeconds { get; }

        public int MemoryFadeTicks => MemoryFadeSeconds * SoldierMovement.TicksPerSecond;

        /// <summary>Pas entre deux échantillons de ligne de vue le long d'un trajet, en mètres.</summary>
        public Fix PathSampleM { get; }

        public int PathMaxSamples { get; }

        public int GaugeWidthPx { get; }

        public int GaugeHeightPx { get; }

        public RgbColor GaugeEmpty { get; }

        public RgbColor GaugeLow { get; }

        public RgbColor GaugeHigh { get; }

        public RgbColor PathHidden { get; }

        public RgbColor PathExposed { get; }

        public RgbColor Ghost { get; }

        public static LegibilitySettings Load(IJsonReader reader, string text, string source) =>
            new LegibilitySettings(reader.Parse(text, source));

        /// <summary>Couleur de la jauge pour une chance de 0 à 1 (bornée) : interpolation de <see cref="GaugeLow"/> à <see cref="GaugeHigh"/>.</summary>
        public RgbColor GaugeColor(Fix chance)
        {
            Fix t = Fix.Min(Fix.One, Fix.Max(Fix.Zero, chance));
            return new RgbColor(Mix(GaugeLow.R, GaugeHigh.R, t), Mix(GaugeLow.G, GaugeHigh.G, t), Mix(GaugeLow.B, GaugeHigh.B, t));
        }

        private static byte Mix(byte a, byte b, Fix t) => (byte)((int)(((Fix)b - (Fix)a) * t) + a);

        private static RgbColor Rgb(JsonValue v)
        {
            if (v.Count != 3)
            {
                throw v.Error("couleur : trois entiers [r, v, b] attendus");
            }
            return new RgbColor((byte)v[0].AsInt(), (byte)v[1].AsInt(), (byte)v[2].AsInt());
        }
    }
}
