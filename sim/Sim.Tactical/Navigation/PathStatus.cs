namespace Sim.Tactical.Navigation
{
    /// <summary>État de la demande de chemin d'un soldat (T-S3-03). Valeurs stables (hash) : ajouter à la fin.</summary>
    public enum PathStatus : byte
    {
        /// <summary>Aucune demande.</summary>
        None = 0,

        /// <summary>En file ou en cours de calcul.</summary>
        Pending = 1,

        /// <summary>Chemin (ou champ de flux) trouvé : le soldat le suit.</summary>
        Found = 2,

        /// <summary>But inaccessible depuis la position du soldat (autre composante, ou cellule bloquée).</summary>
        NotFound = 3,
    }
}
