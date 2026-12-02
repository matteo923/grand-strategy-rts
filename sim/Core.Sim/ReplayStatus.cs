namespace Core.Sim
{
    /// <summary>Résultat de la vérification d'un replay (<see cref="SimRunner.Verify"/>).</summary>
    public enum ReplayStatus
    {
        /// <summary>Tous les points de contrôle concordent.</summary>
        Ok,

        /// <summary>Replay produit par une autre version du jeu.</summary>
        VersionMismatch,

        /// <summary>Replay produit avec d'autres données (registre ou mods).</summary>
        DataHashMismatch,

        /// <summary>Désynchronisation : un hash diffère au point de contrôle <see cref="ReplayVerdict.Tick"/>.</summary>
        HashMismatch,
    }
}
