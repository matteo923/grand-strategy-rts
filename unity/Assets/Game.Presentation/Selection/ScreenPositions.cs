// T-S3-06 : position à l'écran de chaque soldat, remplie à chaque image par la vue (projection de la caméra). La
// sélection ne raisonne qu'en pixels : elle ne connaît ni la caméra ni Unity, d'où ses tests hors éditeur.
using System;

namespace Game.Presentation.Selection
{
    public sealed class ScreenPositions
    {
        private readonly float[] _x;
        private readonly float[] _y;
        private readonly bool[] _visible;

        public ScreenPositions(int capacity)
        {
            _x = new float[capacity];
            _y = new float[capacity];
            _visible = new bool[capacity];
        }

        public int Capacity => _x.Length;

        /// <summary>Pose le soldat à l'écran (pixels, origine en bas à gauche) ; invisible = hors écran ou derrière la caméra.</summary>
        public void Set(int soldier, float x, float y, bool visible)
        {
            if ((uint)soldier >= (uint)_x.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"capacité {_x.Length}");
            }
            _x[soldier] = x;
            _y[soldier] = y;
            _visible[soldier] = visible;
        }

        public float X(int soldier) => _x[soldier];

        public float Y(int soldier) => _y[soldier];

        public bool IsVisible(int soldier) => (uint)soldier < (uint)_visible.Length && _visible[soldier];
    }
}
