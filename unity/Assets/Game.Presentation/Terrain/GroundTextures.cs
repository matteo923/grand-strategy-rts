using Sim.Tactical.Map;
using UnityEngine;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Textures des 9 sols (T-S2-05), une tranche de <c>Texture2DArray</c> par <see cref="GroundType"/> : la couleur
    /// franche du style, modulée texel par texel (hachage entier, même image à chaque lancement) pour que le sol ne
    /// soit pas un aplat. Le shader <c>GSR/Ground</c> les mélange selon les poids des sommets.
    /// </summary>
    public static class GroundTextures
    {
        private const int Size = 32; // texels par côté de tuile : style lisible, pas de détail fin

        public static Texture2DArray Create(TerrainStyle style)
        {
            const int grounds = 9;
            var array = new Texture2DArray(Size, Size, grounds, TextureFormat.RGBA32, true)
            {
                name = "Sols",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[Size * Size];
            for (int g = 0; g < grounds; g++)
            {
                RgbColor c = style.GroundColor((GroundType)g);
                for (int i = 0; i < pixels.Length; i++)
                {
                    uint h = unchecked((uint)(i + g * pixels.Length) * 2654435761u) >> 24; // 0 à 255
                    int shade = 100 - (int)(h * (uint)style.TextureVariationPercent / 255u);
                    pixels[i] = new Color32((byte)(c.R * shade / 100), (byte)(c.G * shade / 100), (byte)(c.B * shade / 100), 255);
                }
                array.SetPixels32(pixels, g);
            }
            array.Apply(true, true);
            return array;
        }
    }
}
