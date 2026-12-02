using System;
using System.IO;

namespace Core.Sim
{
    /// <summary>
    /// Chaîne de migrations d'un format de snapshot : ouvre un snapshot de toute version de 1 à
    /// <see cref="CurrentVersion"/> et rend un lecteur à la version courante, en appliquant dans l'ordre les étapes
    /// v → v + 1 (chacune en mémoire, somme vérifiée). Version future ou étape manquante : <see cref="InvalidDataException"/>.
    /// </summary>
    public sealed class SnapshotMigrator
    {
        private readonly ISnapshotMigration[] _steps;

        public SnapshotMigrator(int currentVersion, params ISnapshotMigration[] migrations)
        {
            if (currentVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(currentVersion), currentVersion, "La version d'un snapshot commence à 1.");
            }
            CurrentVersion = currentVersion;
            _steps = new ISnapshotMigration[currentVersion];
            foreach (var m in migrations ?? Array.Empty<ISnapshotMigration>())
            {
                if (m == null)
                {
                    throw new ArgumentNullException(nameof(migrations));
                }
                if (m.FromVersion < 1 || m.FromVersion >= currentVersion)
                {
                    throw new ArgumentException($"migration depuis la version {m.FromVersion} hors de [1, {currentVersion - 1}]", nameof(migrations));
                }
                if (_steps[m.FromVersion] != null)
                {
                    throw new ArgumentException($"deux migrations depuis la version {m.FromVersion}", nameof(migrations));
                }
                _steps[m.FromVersion] = m;
            }
        }

        public int CurrentVersion { get; }

        /// <summary>Lecteur positionné sur le premier champ, à la version <see cref="CurrentVersion"/>.</summary>
        public SnapshotReader Open(Stream input)
        {
            var reader = new SnapshotReader(input);
            if (reader.Version > CurrentVersion)
            {
                throw new InvalidDataException($"snapshot en version {reader.Version}, plus récente que {CurrentVersion}");
            }
            while (reader.Version < CurrentVersion)
            {
                var step = _steps[reader.Version]
                    ?? throw new InvalidDataException($"aucune migration depuis la version {reader.Version}");
                var buffer = new MemoryStream();
                var writer = new SnapshotWriter(buffer, reader.Version + 1);
                step.Migrate(reader, writer);
                reader.ReadEnd();
                writer.Complete();
                buffer.Position = 0;
                reader = new SnapshotReader(buffer);
            }
            return reader;
        }
    }
}
