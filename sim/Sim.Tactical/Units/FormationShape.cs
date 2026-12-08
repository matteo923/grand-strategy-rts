namespace Sim.Tactical.Units
{
    /// <summary>
    /// Forme de la formation d'une escouade (T-S3-04), sur un octet. Valeurs stables (écrites dans les commandes et les
    /// snapshots) : ajouter à la fin, ne jamais renuméroter. <see cref="None"/> : chacun suit ses propres ordres.
    /// </summary>
    public enum FormationShape : byte
    {
        None = 0,
        Line = 1,
        Column = 2,
        Wedge = 3,
        Echelon = 4,
        Dispersed = 5,
    }
}
