using System;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Résultat d'un duel du banc (T-S4-09). Vainqueur : 0 attaquant, 1 défenseur, −1 nul (plafond de durée atteint, ou
    /// les deux camps hors de combat au même tick). Pertes : morts et blessés graves (hors de combat) de chaque camp à la fin.
    /// </summary>
    public readonly struct DuelResult : IEquatable<DuelResult>
    {
        public DuelResult(int winner, int ticks, int attackerDead, int attackerWounded, int defenderDead, int defenderWounded,
            int defenderPinnedTicks, int frozenMaxTicks)
        {
            Winner = winner;
            Ticks = ticks;
            AttackerDead = attackerDead;
            AttackerWounded = attackerWounded;
            DefenderDead = defenderDead;
            DefenderWounded = defenderWounded;
            DefenderPinnedTicks = defenderPinnedTicks;
            FrozenMaxTicks = frozenMaxTicks;
        }

        public int Winner { get; }

        /// <summary>Durée du duel, en ticks.</summary>
        public int Ticks { get; }

        public int AttackerDead { get; }

        public int AttackerWounded { get; }

        public int DefenderDead { get; }

        public int DefenderWounded { get; }

        /// <summary>
        /// Ticks entre le premier coup de l'attaquant et le premier tick où l'escouade du défenseur est clouée
        /// (<see cref="Morale.IsSquadPinned"/>) ; −1 si elle ne l'a jamais été.
        /// </summary>
        public int DefenderPinnedTicks { get; }

        /// <summary>Plus long gel d'un soldat vivant (cloué ou en panique sans interruption), en ticks.</summary>
        public int FrozenMaxTicks { get; }

        public bool Equals(DuelResult other) =>
            Winner == other.Winner && Ticks == other.Ticks && AttackerDead == other.AttackerDead
            && AttackerWounded == other.AttackerWounded && DefenderDead == other.DefenderDead
            && DefenderWounded == other.DefenderWounded && DefenderPinnedTicks == other.DefenderPinnedTicks
            && FrozenMaxTicks == other.FrozenMaxTicks;

        public override bool Equals(object obj) => obj is DuelResult other && Equals(other);

        public override int GetHashCode() => unchecked((((Winner * 31) + Ticks) * 31) + (AttackerDead * 7) + DefenderDead);

        public override string ToString() =>
            $"vainqueur {Winner}, {Ticks} ticks, attaquant {AttackerDead} morts {AttackerWounded} blessés, défenseur {DefenderDead} morts {DefenderWounded} blessés";
    }
}
