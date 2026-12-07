namespace Sim.Tactical.Units
{
    /// <summary>
    /// Allure demandée à un soldat qui se déplace (T-S3-02) : marche ou course. Seule la posture debout distingue les
    /// deux ; accroupi et couché ont chacun une seule vitesse. Valeurs stables (hash, snapshots) : ajouter à la fin.
    /// </summary>
    public enum Gait : byte
    {
        Walk = 0,
        Run = 1,
    }
}
