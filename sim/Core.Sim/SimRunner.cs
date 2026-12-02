using System;

namespace Core.Sim
{
    /// <summary>
    /// Fait avancer une <see cref="ISimulation"/> en lui donnant, à chaque tick, les commandes de la
    /// <see cref="CommandQueue"/> horodatées à ce tick. Deux modes : à pas fixe pour Unity
    /// (<see cref="Advance"/>, temps réel écoulé fourni par l'appelant, en microsecondes entières) et le plus vite
    /// possible pour la ligne de commande (<see cref="RunUntil"/>).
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

        /// <summary>Joue un tick : les commandes de <see cref="ISimulation.CurrentTick"/>, puis la simulation.</summary>
        public void Step()
        {
            long tick = _simulation.CurrentTick;
            var due = _queue.TakeTick(tick);
            _simulation.Tick(due);
            if (_simulation.CurrentTick != tick + 1)
            {
                throw new InvalidOperationException($"la simulation n'est pas passée du tick {tick} au tick {tick + 1}");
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
    }
}
