#nullable enable
namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Tampon de sommets d'un bloc de terrain ou d'eau (T-S2-05), rempli hors du thread principal par
    /// <see cref="TerrainMesher"/> puis copié dans un <c>Mesh</c> Unity. Capacité fixe, réutilisable sans allocation :
    /// seuls les <see cref="VertexCount"/> premiers sommets et <see cref="IndexCount"/> premiers indices comptent.
    /// Repère d'Unity : x = x de la carte, y = hauteur, z = y de la carte, en mètres.
    /// </summary>
    public sealed class ChunkMesh
    {
        public ChunkMesh(int vertexCapacity, int indexCapacity, bool weights, bool colors)
        {
            Positions = new float[vertexCapacity * 3];
            Normals = new float[vertexCapacity * 3];
            Weights = new float[weights ? vertexCapacity * TerrainMesher.WeightStride : 0];
            Colors = new float[colors ? vertexCapacity * 3 : 0];
            Indices = new int[indexCapacity];
        }

        public int VertexCount { get; internal set; }

        public int IndexCount { get; internal set; }

        /// <summary>x, y, z par sommet.</summary>
        public float[] Positions { get; }

        /// <summary>Normale unitaire par sommet.</summary>
        public float[] Normals { get; }

        /// <summary>
        /// Poids de mélange par sommet, <see cref="TerrainMesher.WeightStride"/> valeurs : une par <c>GroundType</c>
        /// (somme 1), complétées de zéros ; envoyées au shader en trois <c>Vector4</c> (TEXCOORD0 à 2).
        /// </summary>
        public float[] Weights { get; }

        /// <summary>Couleur RVB par sommet, dans [0, 1] (eau).</summary>
        public float[] Colors { get; }

        public int[] Indices { get; }
    }
}
