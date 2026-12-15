using System;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Résultat d'un duel de véhicules (T-S5-10). Vainqueur : 0 attaquant, 1 défenseur, −1 nul (plafond de durée atteint, ou les
    /// deux hors de combat au même tick). Coups tirés par le canon principal de chaque camp.
    /// </summary>
    public readonly struct VehicleDuelResult : IEquatable<VehicleDuelResult>
    {
        public VehicleDuelResult(int winner, int ticks, int attackerShots, int defenderShots)
        {
            Winner = winner;
            Ticks = ticks;
            AttackerShots = attackerShots;
            DefenderShots = defenderShots;
        }

        public int Winner { get; }

        /// <summary>Durée du duel, en ticks.</summary>
        public int Ticks { get; }

        public int AttackerShots { get; }

        public int DefenderShots { get; }

        public bool Equals(VehicleDuelResult other) =>
            Winner == other.Winner && Ticks == other.Ticks && AttackerShots == other.AttackerShots && DefenderShots == other.DefenderShots;

        public override bool Equals(object obj) => obj is VehicleDuelResult other && Equals(other);

        public override int GetHashCode() => unchecked((((((Winner * 397) ^ Ticks) * 397) ^ AttackerShots) * 397) ^ DefenderShots);

        public override string ToString() => $"vainqueur {Winner}, {Ticks} ticks, coups {AttackerShots}/{DefenderShots}";
    }
}
