namespace Core.Sim
{
    /// <summary>
    /// Une étape de la chaîne de migrations : convertit un snapshot de la version <see cref="FromVersion"/> en
    /// version <c>FromVersion + 1</c>, champ par champ (lire l'ancien format, écrire le nouveau). Elle doit lire
    /// tous les champs de la source, sinon <see cref="SnapshotMigrator.Open"/> lève.
    /// </summary>
    public interface ISnapshotMigration
    {
        int FromVersion { get; }

        void Migrate(SnapshotReader source, SnapshotWriter target);
    }
}
