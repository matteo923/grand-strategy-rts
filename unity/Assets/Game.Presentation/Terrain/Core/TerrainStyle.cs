#nullable enable
using System;
using Core.Data;
using Sim.Tactical.Map;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Style du rendu de la carte tactique (T-S2-05), lu dans <c>data/base/render/terrain_style.json</c> (schéma
    /// <c>data/schemas/terrain_style.schema.json</c>) : distances de LOD, couleurs franches des sols, de l'eau et des
    /// silhouettes, éclairage. Présentation seulement : rien ici n'est lu par la simulation. Immuable.
    /// </summary>
    public sealed class TerrainStyle
    {
        /// <summary>Noms des sols dans les données, rangés comme les valeurs de <see cref="GroundType"/>.</summary>
        private static readonly string[] GroundNames =
            { "grass", "road", "mud", "snow", "sand", "rock", "shallow_water", "deep_water", "cobblestone" };

        private readonly RgbColor[] _groundColors;

        private TerrainStyle(JsonValue root)
        {
            JsonValue lods = root.Get("lod_distances_m");
            if (lods.Count > TerrainMesher.MaxLod)
            {
                throw lods.Error($"{lods.Count} distances de LOD, {TerrainMesher.MaxLod} au plus");
            }
            LodDistancesM = new int[lods.Count];
            for (int i = 0; i < lods.Count; i++)
            {
                LodDistancesM[i] = lods[i].AsInt();
                if (i > 0 && LodDistancesM[i] <= LodDistancesM[i - 1])
                {
                    throw lods[i].Error("distances de LOD strictement croissantes attendues");
                }
            }
            TextureTileM = root.Get("texture_tile_m").AsInt();
            TextureVariationPercent = root.Get("texture_variation_percent").AsInt();
            SkirtM = root.Get("skirt_cm").AsInt() / 100f;
            WaterSurfaceM = root.Get("water_surface_cm").AsInt() / 100f;
            JsonValue sun = root.Get("sun_direction");
            float sx = sun[0].AsInt(), sy = sun[1].AsInt(), sz = sun[2].AsInt();
            float len = MathF.Sqrt(sx * sx + sy * sy + sz * sz);
            if (sun.Count != 3 || len == 0)
            {
                throw sun.Error("direction du soleil : trois entiers non tous nuls");
            }
            SunDirection = new[] { sx / len, sy / len, sz / len };
            Ambient = root.Get("ambient_percent").AsInt() / 100f;

            JsonValue grounds = root.Get("grounds");
            _groundColors = new RgbColor[GroundNames.Length];
            var seen = new bool[GroundNames.Length];
            for (int i = 0; i < grounds.Count; i++)
            {
                JsonValue node = grounds[i].Get("ground");
                int g = Array.IndexOf(GroundNames, node.AsString());
                if (g < 0 || seen[g])
                {
                    throw node.Error($"sol « {node.AsString()} » inconnu ou en double");
                }
                seen[g] = true;
                _groundColors[g] = Color(grounds[i].Get("color"));
            }
            int missing = Array.IndexOf(seen, false);
            if (missing >= 0)
            {
                throw grounds.Error($"couleur du sol « {GroundNames[missing]} » absente");
            }
            JsonValue water = root.Get("water");
            ShallowWater = Color(water.Get("shallow_color"));
            DeepWater = Color(water.Get("deep_color"));
            JsonValue tree = root.Get("tree");
            TreePropId = tree.Get("prop").AsString();
            TreeWidthM = tree.Get("width_cm").AsInt() / 100f;
            TreeColor = Color(tree.Get("color"));
            JsonValue house = root.Get("house");
            HouseHeightM = house.Get("height_cm").AsInt() / 100f;
            HouseColor = Color(house.Get("color"));
        }

        /// <summary>Distances (m) caméra–bloc à partir desquelles on passe au niveau suivant, croissantes.</summary>
        public int[] LodDistancesM { get; }

        /// <summary>Nombre de niveaux de détail : niveau <c>k</c> = un sommet tous les <c>2^k</c> m.</summary>
        public int LodCount => LodDistancesM.Length + 1;

        public int TextureTileM { get; }

        public int TextureVariationPercent { get; }

        public float SkirtM { get; }

        public float WaterSurfaceM { get; }

        /// <summary>Vecteur unitaire vers le soleil (x, y vers le haut, z).</summary>
        public float[] SunDirection { get; }

        /// <summary>Part de lumière ambiante, dans [0, 1].</summary>
        public float Ambient { get; }

        public RgbColor ShallowWater { get; }

        public RgbColor DeepWater { get; }

        /// <summary>Type de décor (<c>prop.*</c>) dont les arbres du générateur reprennent la hauteur.</summary>
        public string TreePropId { get; }

        public float TreeWidthM { get; }

        public RgbColor TreeColor { get; }

        public float HouseHeightM { get; }

        public RgbColor HouseColor { get; }

        public RgbColor GroundColor(GroundType ground) => _groundColors[(int)ground];

        public static TerrainStyle Load(IJsonReader reader, string text, string source) =>
            new TerrainStyle(reader.Parse(text, source));

        private static RgbColor Color(JsonValue node)
        {
            if (node.Count != 3)
            {
                throw node.Error("couleur : trois entiers [r, v, b] attendus");
            }
            var c = new byte[3];
            for (int i = 0; i < 3; i++)
            {
                int v = node[i].AsInt();
                if (v < 0 || v > 255)
                {
                    throw node[i].Error($"composante {v} hors de [0, 255]");
                }
                c[i] = (byte)v;
            }
            return new RgbColor(c[0], c[1], c[2]);
        }
    }
}
