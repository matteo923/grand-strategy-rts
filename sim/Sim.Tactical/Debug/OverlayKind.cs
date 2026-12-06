namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Calques de debug de la carte tactique (T-S2-07), dans l'ordre des touches F1 à F8 de Unity. Noms en ligne de
    /// commande : <see cref="OverlayRasterizer.Name"/>.
    /// </summary>
    public enum OverlayKind
    {
        Grid = 0,
        Height = 1,
        Slope = 2,
        Navigation = 3,
        Cover = 4,
        Blockers = 5,
        View = 6,
        Dirty = 7,
    }
}
