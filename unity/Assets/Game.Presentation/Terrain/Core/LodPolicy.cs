#nullable enable
namespace Game.Presentation.Terrain
{
    /// <summary>Choix du niveau de détail d'un bloc selon sa distance à la caméra (T-S2-05). Présentation seulement.</summary>
    public static class LodPolicy
    {
        /// <summary>Niveau 0 sous la première distance, puis un niveau de plus à chaque distance franchie.</summary>
        public static int Select(int[] distancesM, float distanceM)
        {
            int lod = 0;
            while (lod < distancesM.Length && distanceM >= distancesM[lod])
            {
                lod++;
            }
            return lod;
        }
    }
}
