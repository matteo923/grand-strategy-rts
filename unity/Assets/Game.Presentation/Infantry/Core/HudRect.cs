namespace Game.Presentation.Infantry
{
    /// <summary>Rectangle d'écran de l'interface (T-S6-05), en pixels, origine en haut à gauche (repère de l'IMGUI).</summary>
    public readonly struct HudRect
    {
        public HudRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }

        public float Y { get; }

        public float Width { get; }

        public float Height { get; }

        /// <summary>Vrai si le point (origine en haut à gauche) est dans le rectangle.</summary>
        public bool Contains(float x, float y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
    }
}
