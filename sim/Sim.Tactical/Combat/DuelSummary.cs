using System;
using Core.Math;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Cumul de N duels du banc (T-S4-09) : victoires, durées (somme, plus courte, plus longue), pertes cumulées, clouage du
    /// défenseur, plus long gel, et hash des résultats dans l'ordre des tirages (déterminisme). Entiers seulement : les
    /// moyennes se calculent à l'affichage.
    /// </summary>
    public sealed class DuelSummary
    {
        private readonly StateHasher _hasher = new StateHasher();

        public int Runs { get; private set; }

        public int AttackerWins { get; private set; }

        public int DefenderWins { get; private set; }

        public int Draws { get; private set; }

        public long TotalTicks { get; private set; }

        public int MinTicks { get; private set; }

        public int MaxTicks { get; private set; }

        public long AttackerDead { get; private set; }

        public long AttackerWounded { get; private set; }

        public long DefenderDead { get; private set; }

        public long DefenderWounded { get; private set; }

        /// <summary>Duels où l'escouade du défenseur a été clouée.</summary>
        public int PinnedRuns { get; private set; }

        /// <summary>Somme des délais de clouage de ces duels, en ticks.</summary>
        public long PinnedTicks { get; private set; }

        public int FrozenMaxTicks { get; private set; }

        public ulong Hash => _hasher.Digest();

        public void Add(in DuelResult r)
        {
            MinTicks = Runs == 0 ? r.Ticks : Math.Min(MinTicks, r.Ticks);
            MaxTicks = Math.Max(MaxTicks, r.Ticks);
            Runs++;
            AttackerWins += r.Winner == 0 ? 1 : 0;
            DefenderWins += r.Winner == 1 ? 1 : 0;
            Draws += r.Winner < 0 ? 1 : 0;
            TotalTicks += r.Ticks;
            AttackerDead += r.AttackerDead;
            AttackerWounded += r.AttackerWounded;
            DefenderDead += r.DefenderDead;
            DefenderWounded += r.DefenderWounded;
            if (r.DefenderPinnedTicks >= 0)
            {
                PinnedRuns++;
                PinnedTicks += r.DefenderPinnedTicks;
            }
            FrozenMaxTicks = Math.Max(FrozenMaxTicks, r.FrozenMaxTicks);
            _hasher.Write(r.Winner);
            _hasher.Write(r.Ticks);
            _hasher.Write(r.AttackerDead);
            _hasher.Write(r.AttackerWounded);
            _hasher.Write(r.DefenderDead);
            _hasher.Write(r.DefenderWounded);
            _hasher.Write(r.DefenderPinnedTicks);
            _hasher.Write(r.FrozenMaxTicks);
        }
    }
}
