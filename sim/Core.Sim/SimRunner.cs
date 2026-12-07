using System;

namespace Core.Sim
{
    /// <summary>
    /// Fait avancer une <see cref="ISimulation"/> en lui donnant, à chaque tick, les commandes de la
    /// <see cref="CommandQueue"/> horodatées à ce tick. Deux modes : à pas fixe pour Unity
    /// (<see cref="Advance"/>, temps réel écoulé fourni par l'appelant, en microsecondes entières) et le plus vite
    /// possible pour la ligne de commande (<see cref="RunUntil"/>). Peut enregistrer un <see cref="Replay"/>.
    /// Aucune horloge lue ici : le temps vient de l'appelant, la simulation reste déterministe.
    /// </summary>
    public sealed class SimRunner
    {
        private const long MicrosecondsPerSecond = 1_000_000;

        private readonly ISimulation _simulation;
        private readonly CommandQueue _queue;
        private readonly int _ticksPerSecond;

        // Temps accumulé, en microsecondes x ticks par seconde : un tick coûte exactement 1 000 000 unités,
        // quelle que soit la cadence (aucun arrondi, aucun temps perdu).
        private long _accumulated;
        private Replay _recording;

        public SimRunner(ISimulation simulation, CommandQueue queue, int ticksPerSecond)
        {
            if (ticksPerSecond < 1 || ticksPerSecond > MicrosecondsPerSecond)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            }
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _ticksPerSecond = ticksPerSecond;
        }

        public ISimulation Simulation => _simulation;

        public CommandQueue Queue => _queue;

        /// <summary>
        /// Part du prochain tick déjà écoulée par <see cref="Advance"/>, en millionièmes de tick, dans [0, 1 000 000) :
        /// la vue s'en sert pour interpoler entre les deux derniers ticks (T-S3-07). Sans effet sur la simulation.
        /// </summary>
        public long TickProgressMillionths => _accumulated;

        /// <summary>Joue un tick : les commandes de <see cref="ISimulation.CurrentTick"/>, puis la simulation.</summary>
        public void Step()
        {
            long tick = _simulation.CurrentTick;
            var due = _queue.TakeTick(tick);
            if (_recording != null)
            {
                foreach (var command in due)
                {
                    _recording.Commands.Add(command);
                }
            }
            _simulation.Tick(due);
            if (_simulation.CurrentTick != tick + 1)
            {
                throw new InvalidOperationException($"la simulation n'est pas passée du tick {tick} au tick {tick + 1}");
            }
            if (_recording != null && (tick + 1) % _recording.Header.CheckpointInterval == 0)
            {
                _recording.Checkpoints.Add(new HashCheckpoint(tick + 1, _simulation.Hash()));
            }
        }

        /// <summary>Mode le plus rapide possible : joue les ticks jusqu'à atteindre <paramref name="tick"/>.</summary>
        public void RunUntil(long tick)
        {
            while (_simulation.CurrentTick < tick)
            {
                Step();
            }
        }

        /// <summary>
        /// Pas fixe : ajoute <paramref name="elapsedMicroseconds"/> au temps accumulé et joue autant de ticks
        /// entiers qu'il en contient, <paramref name="maxTicks"/> au plus ; au-delà, le retard est abandonné
        /// (pas de spirale de rattrapage). Rend le nombre de ticks joués.
        /// </summary>
        public int Advance(long elapsedMicroseconds, int maxTicks)
        {
            if (elapsedMicroseconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedMicroseconds), "temps écoulé négatif");
            }
            _accumulated += elapsedMicroseconds * _ticksPerSecond;
            int played = 0;
            while (_accumulated >= MicrosecondsPerSecond && played < maxTicks)
            {
                Step();
                _accumulated -= MicrosecondsPerSecond;
                played++;
            }
            if (_accumulated >= MicrosecondsPerSecond)
            {
                _accumulated %= MicrosecondsPerSecond;
            }
            return played;
        }

        /// <summary>
        /// Enregistre dans <paramref name="replay"/> (vide) les commandes jouées et un point de contrôle de hash tous les
        /// <see cref="ReplayHeader.CheckpointInterval"/> ticks. La simulation doit être au tick 0.
        /// </summary>
        public void StartRecording(Replay replay)
        {
            if (replay == null)
            {
                throw new ArgumentNullException(nameof(replay));
            }
            if (_simulation.CurrentTick != 0 || replay.Commands.Count != 0 || replay.Checkpoints.Count != 0)
            {
                throw new InvalidOperationException("un replay s'enregistre depuis le tick 0, dans un replay vide");
            }
            _recording = replay;
        }

        /// <summary>Clôt l'enregistrement : fin du replay au tick courant, avec un dernier point de contrôle.</summary>
        public void StopRecording()
        {
            if (_recording == null)
            {
                throw new InvalidOperationException("aucun enregistrement en cours");
            }
            long tick = _simulation.CurrentTick;
            var checkpoints = _recording.Checkpoints;
            if (checkpoints.Count == 0 || checkpoints[checkpoints.Count - 1].Tick != tick)
            {
                checkpoints.Add(new HashCheckpoint(tick, _simulation.Hash()));
            }
            _recording.EndTick = tick;
            _recording = null;
        }

        /// <summary>
        /// Rejoue <paramref name="replay"/> sur <paramref name="simulation"/> (au tick 0, créée par l'appelant avec la
        /// graine de l'en-tête) au plus vite, et compare chaque point de contrôle. Rend le premier écart.
        /// </summary>
        public static ReplayVerdict Verify(Replay replay, ISimulation simulation, int version, ulong dataHash)
        {
            if (replay == null || simulation == null)
            {
                throw new ArgumentNullException(replay == null ? nameof(replay) : nameof(simulation));
            }
            if (replay.Header.Version != version)
            {
                return new ReplayVerdict(ReplayStatus.VersionMismatch, 0, 0, 0);
            }
            if (replay.Header.DataHash != dataHash)
            {
                return new ReplayVerdict(ReplayStatus.DataHashMismatch, 0, 0, 0);
            }
            if (simulation.CurrentTick != 0)
            {
                throw new ArgumentException("la simulation doit être au tick 0", nameof(simulation));
            }
            var queue = new CommandQueue(replay.Commands.Count + 1);
            foreach (var command in replay.Commands)
            {
                queue.Enqueue(command);
            }
            var runner = new SimRunner(simulation, queue, 1);
            foreach (var checkpoint in replay.Checkpoints)
            {
                runner.RunUntil(checkpoint.Tick);
                ulong actual = simulation.Hash();
                if (actual != checkpoint.Hash)
                {
                    return new ReplayVerdict(ReplayStatus.HashMismatch, checkpoint.Tick, checkpoint.Hash, actual);
                }
            }
            runner.RunUntil(replay.EndTick);
            return new ReplayVerdict(ReplayStatus.Ok, replay.EndTick, 0, 0);
        }
    }
}
