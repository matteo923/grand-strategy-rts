namespace Sim.Tactical.Combat
{
    /// <summary>
    /// État d'un soldat selon sa suppression (T-S4-05) : calme, tendu (précision réduite), cloué (couché, rampe seulement),
    /// panique (ne tire plus, se replie). Valeurs ordonnées et stables (hash, snapshots) : ajouter à la fin.
    /// </summary>
    public enum SuppressionLevel : byte
    {
        Calm = 0,
        Tense = 1,
        Pinned = 2,
        Panicked = 3,
    }
}
