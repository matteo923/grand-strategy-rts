using System;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Horloge à pas fixe de la vue (T-S3-07) : convertit le temps des images (60 par seconde ou autre) en ticks de
    /// simulation (20 par seconde) et donne <see cref="Alpha"/>, la fraction du tick en cours, pour interpoler entre le
    /// tick précédent et le courant. Au plus <c>maxTicksPerFrame</c> ticks par image : un retard plus long est abandonné
    /// (pas de spirale de rattrapage). Sans <c>UnityEngine</c>, compilée aussi par <c>tests/unit</c>.
    /// </summary>
    public sealed class TickClock
    {
        // Tolérance d'arrondi : 3 images de 1/60 s font un tick de 1/20 s exactement.
        private const double Epsilon = 1e-9;

        private readonly double _tickSeconds;
        private readonly int _maxTicksPerFrame;
        private double _accumulated;

        public TickClock(int ticksPerSecond, int maxTicksPerFrame)
        {
            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "ticks par seconde ≤ 0");
            }
            if (maxTicksPerFrame <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxTicksPerFrame), maxTicksPerFrame, "ticks par image ≤ 0");
            }
            _tickSeconds = 1.0 / ticksPerSecond;
            _maxTicksPerFrame = maxTicksPerFrame;
        }

        public double TickSeconds => _tickSeconds;

        /// <summary>Fraction du tick en cours écoulée, dans [0, 1].</summary>
        public double Alpha => Math.Min(1.0, Math.Max(0.0, _accumulated / _tickSeconds));

        /// <summary>Ajoute la durée d'une image ; rend le nombre de ticks à jouer avant de dessiner.</summary>
        public int Advance(double frameSeconds)
        {
            if (frameSeconds < 0 || double.IsNaN(frameSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(frameSeconds), frameSeconds, "durée d'image négative");
            }
            _accumulated += frameSeconds;
            int ticks = 0;
            while (_accumulated + Epsilon >= _tickSeconds && ticks < _maxTicksPerFrame)
            {
                _accumulated = Math.Max(0.0, _accumulated - _tickSeconds);
                ticks++;
            }
            if (_accumulated + Epsilon >= _tickSeconds)
            {
                _accumulated %= _tickSeconds; // retard abandonné
            }
            return ticks;
        }
    }
}
