#nullable enable
namespace Game.Presentation.Terrain
{
    /// <summary>Couleur RVB sur trois octets, lue dans <c>data/base/render/terrain_style.json</c> (T-S2-05).</summary>
    public readonly struct RgbColor
    {
        public RgbColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public byte R { get; }

        public byte G { get; }

        public byte B { get; }

        public override string ToString() => $"({R}, {G}, {B})";
    }
}
