namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Blessure d'un soldat (T-S4-06). Valeurs stables (hash, snapshots) : ajouter à la fin. Légère : il combat encore, moins
    /// précis. Grave : au sol, il saigne. Stabilisé : soigné par un médecin, ne saigne plus, hors de combat, peut ramper.
    /// Évacué : arrivé au point d'évacuation de son camp, hors de la bataille, récupérable (rapport de bataille, S15).
    /// </summary>
    public enum WoundStatus : byte
    {
        None = 0,
        Light = 1,
        Severe = 2,
        Stabilized = 3,
        Evacuated = 4,
    }
}
