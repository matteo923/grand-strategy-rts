using Core.Math;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Lecture de la jauge de survol (T-S6-07) : nombre de sélectionnés capables d'atteindre la cible (P_touche non nulle), moyenne
    /// et meilleure de leurs P_touche par coup (0 sans tireur).
    /// </summary>
    public readonly struct HitGaugeReading
    {
        public HitGaugeReading(int shooters, Fix meanChance, Fix bestChance)
        {
            Shooters = shooters;
            MeanChance = meanChance;
            BestChance = bestChance;
        }

        public int Shooters { get; }

        public Fix MeanChance { get; }

        public Fix BestChance { get; }
    }
}
