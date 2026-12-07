namespace Sim.Tactical.Props
{
    /// <summary>
    /// Niveau de couverture d'un décor (T-S2-02), sur un octet : 0 aucune, 1 légère, 2 lourde. Valeurs stables
    /// (données et format de carte) ; l'effet de chaque niveau sur le tir vient de <c>data/</c>, pas d'ici.
    /// </summary>
    public enum CoverLevel : byte
    {
        None = 0,
        Light = 1,
        Heavy = 2,
    }
}
