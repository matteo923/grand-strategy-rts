namespace Sim.Tactical.Combat
{
    /// <summary>Origine d'un point de couverture (T-S4-04) : décor, fenêtre de bâtiment ou pli de terrain.</summary>
    public enum CoverKind : byte
    {
        Prop = 0,
        Window = 1,
        Terrain = 2,
    }
}
