#nullable enable
using Sim.Tactical.MapGen;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Décors du générateur (T-S2-05) convertis en instances : un cône par arbre au centre de sa cellule (hauteur du
    /// type de décor <see cref="TerrainStyle.TreePropId"/>), une boîte par maison sur son rectangle. Le lacet des arbres
    /// est un hachage de la cellule : décoratif, sans tirage aléatoire ni effet sur la simulation.
    /// </summary>
    public static class SceneryInstances
    {
        public static void Build(GeneratedMap map, TerrainStyle style, int treeHeightCm, InstanceSet trees, InstanceSet houses)
        {
            int w = map.Map.Width;
            System.ReadOnlySpan<int> heights = map.Map.Heights;
            trees.Clear();
            foreach (int cell in map.Trees)
            {
                float yaw = (unchecked((uint)cell * 2654435761u) >> 16) % 360;
                trees.Add(cell % w + 0.5f, heights[cell] / 100f, cell / w + 0.5f, yaw,
                    style.TreeWidthM, treeHeightCm / 100f, style.TreeWidthM);
            }
            houses.Clear();
            System.ReadOnlySpan<int> h = map.Houses;
            for (int i = 0; i + 3 < h.Length; i += 4)
            {
                int centre = (h[i + 1] + h[i + 3] / 2) * w + h[i] + h[i + 2] / 2;
                houses.Add(h[i] + h[i + 2] / 2f, heights[centre] / 100f, h[i + 1] + h[i + 3] / 2f, 0f,
                    h[i + 2], style.HouseHeightM, h[i + 3]);
            }
        }
    }
}
