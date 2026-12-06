namespace Sim.Tactical.Map
{
    /// <summary>
    /// Type de sol d'une cellule de <see cref="TacticalMap"/>, sur un octet (T-S2-01). Les valeurs sont stables :
    /// elles seront écrites dans le format de carte (T-S2-08) ; ajouter un type à la fin, ne jamais renuméroter.
    /// Les effets de jeu de chaque sol (vitesse, bruit, traces) viennent de <c>data/</c>, pas d'ici.
    /// </summary>
    public enum GroundType : byte
    {
        Grass = 0,
        Road = 1,
        Mud = 2,
        Snow = 3,
        Sand = 4,
        Rock = 5,
        ShallowWater = 6,
        DeepWater = 7,
        Cobblestone = 8,
    }
}
