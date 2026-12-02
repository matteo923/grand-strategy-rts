using System;
using System.IO;

namespace Core.Sim
{
    /// <summary>
    /// Contrat d'une simulation déterministe (tactique, stratégique, jouet) pilotée par <see cref="SimRunner"/>.
    /// Même état initial et mêmes commandes => même <see cref="Hash"/> à chaque tick, sur toute machine.
    /// <see cref="Save"/> puis <see cref="Load"/> à n'importe quel tick => même hash à tous les ticks suivants.
    /// </summary>
    public interface ISimulation
    {
        /// <summary>Tick à jouer au prochain appel de <see cref="Tick"/> (nombre de ticks déjà joués).</summary>
        long CurrentTick { get; }

        /// <summary>Joue le tick <see cref="CurrentTick"/> avec ses commandes (déjà triées), puis l'incrémente de 1.</summary>
        void Tick(ReadOnlySpan<Command> commands);

        /// <summary>Hash 64 bits de l'état complet (RNG compris), écrit dans un ordre canonique.</summary>
        ulong Hash();

        /// <summary>Écrit l'état complet (snapshot) ; format binaire propre à la simulation.</summary>
        void Save(Stream output);

        /// <summary>Remplace l'état par celui écrit par <see cref="Save"/>.</summary>
        void Load(Stream input);
    }
}
