using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Ordres de l'infanterie sous forme de <see cref="Command"/> sérialisables (T-S3-07 partie a, version minimale de
    /// T-S3-05) : appliqués par <see cref="InfantrySimulation"/> au tick où ils sont horodatés.
    /// <c>Move</c> : A = uid du soldat, B et C = destination (<see cref="Fix.Raw"/> en m), D = allure (<see cref="Gait"/>).
    /// </summary>
    public static class InfantryCommands
    {
        /// <summary>Type de commande « aller à » (T-S3-05 : <c>Move</c> et <c>MoveFast</c> par l'allure).</summary>
        public const int MoveType = 1;

        /// <summary>Commande « aller à » du soldat <paramref name="soldierUid"/>, pour le tick <paramref name="tick"/>.</summary>
        public static Command Move(long tick, int player, int sequence, int soldierUid, FVec2 destination, Gait gait) =>
            new Command(tick, player, sequence, MoveType, soldierUid, destination.X.Raw, destination.Y.Raw, (long)gait);
    }
}
