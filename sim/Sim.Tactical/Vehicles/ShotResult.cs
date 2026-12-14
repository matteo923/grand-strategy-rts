using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Résultat de <see cref="Ballistics.Penetrate"/> et de <see cref="Ballistics.ResolveShot"/> (T-S5-03) : issue, termes de
    /// la formule (pour l'infobulle <c>ExplainedValue</c> et le débogage) et nombre de composants et d'équipiers touchés,
    /// écrits par <see cref="Ballistics.ResolveShot"/> dans les tampons de l'appelant (0 sans pénétration).
    /// </summary>
    public readonly struct ShotResult
    {
        public ShotResult(ShotOutcome outcome, Fix rangeM, Fix cosAngle, Fix penetrationMm, Fix roll, Fix effectiveThicknessMm, Fix margin,
            int componentHits, int crewHits)
        {
            Outcome = outcome;
            RangeM = rangeM;
            CosAngle = cosAngle;
            PenetrationMm = penetrationMm;
            Roll = roll;
            EffectiveThicknessMm = effectiveThicknessMm;
            Margin = margin;
            ComponentHits = componentHits;
            CrewHits = crewHits;
        }

        public ShotOutcome Outcome { get; }

        /// <summary>Distance du tireur au point d'impact, en m.</summary>
        public Fix RangeM { get; }

        /// <summary>cos θ = -d·n (1 : tir normal à la face).</summary>
        public Fix CosAngle { get; }

        /// <summary>Pénétration à 0° de l'obus à cette distance, P(d), en mm (avant le tirage).</summary>
        public Fix PenetrationMm { get; }

        /// <summary>Tirage U.</summary>
        public Fix Roll { get; }

        /// <summary>T_eff = t / cos θ, en mm ; 0 pour une face ouverte, <see cref="Fix.MaxValue"/> si cos θ ≤ 0.</summary>
        public Fix EffectiveThicknessMm { get; }

        /// <summary>m = P(d) × U / (T_eff × K_mat), calculée même en cas de ricochet ; <see cref="Fix.MaxValue"/> pour une face ouverte.</summary>
        public Fix Margin { get; }

        /// <summary>Composants touchés (rangs écrits en tête du tampon de composants, dans l'ordre de la trajectoire).</summary>
        public int ComponentHits { get; }

        /// <summary>Équipiers touchés (rangs écrits en tête du tampon d'équipage, du plus proche de l'impact au plus loin).</summary>
        public int CrewHits { get; }
    }
}
