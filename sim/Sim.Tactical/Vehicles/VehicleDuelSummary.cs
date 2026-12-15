using System;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Cumul de N duels de véhicules à une distance (T-S5-10) : victoires, durées (somme, plus courte, plus longue), coups tirés,
    /// et hash des résultats dans l'ordre des graines (déterminisme). Entiers seulement : moyennes et taux à l'affichage.
    /// </summary>
    public sealed class VehicleDuelSummary
    {
        private readonly StateHasher _hasher = new StateHasher();

        public int Runs { get; private set; }

        public int AttackerWins { get; private set; }

        public int DefenderWins { get; private set; }

        public int Draws { get; private set; }

        public long TotalTicks { get; private set; }

        public int MinTicks { get; private set; }

        public int MaxTicks { get; private set; }

        public long AttackerShots { get; private set; }

        public long DefenderShots { get; private set; }

        public ulong Hash => _hasher.Digest();

        public void Add(in VehicleDuelResult r)
        {
            MinTicks = Runs == 0 ? r.Ticks : Math.Min(MinTicks, r.Ticks);
            MaxTicks = Math.Max(MaxTicks, r.Ticks);
            Runs++;
            AttackerWins += r.Winner == 0 ? 1 : 0;
            DefenderWins += r.Winner == 1 ? 1 : 0;
            Draws += r.Winner < 0 ? 1 : 0;
            TotalTicks += r.Ticks;
            AttackerShots += r.AttackerShots;
            DefenderShots += r.DefenderShots;
            _hasher.Write(r.Winner);
            _hasher.Write(r.Ticks);
            _hasher.Write(r.AttackerShots);
            _hasher.Write(r.DefenderShots);
        }
    }
}
