namespace Sim.Tactical.Units
{
    /// <summary>Formation d'escouade (T-S3-04). Valeurs stables (snapshots) : ajouter à la fin.</summary>
    public enum FormationKind : byte
    {
        /// <summary>Ligne : de front, de part et d'autre du chef.</summary>
        Line = 0,

        /// <summary>Colonne : en file derrière le chef ; imposée dans un passage étroit (pont, route étroite).</summary>
        Column = 1,

        /// <summary>Coin : en V derrière le chef, qui en est la pointe.</summary>
        Wedge = 2,

        /// <summary>Échelon (vers la droite) : en diagonale, en arrière et à droite du chef.</summary>
        Echelon = 3,

        /// <summary>Dispersion : de front sur deux rangs décalés, à grand espacement.</summary>
        Dispersed = 4,
    }
}
