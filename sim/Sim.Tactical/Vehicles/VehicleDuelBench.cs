using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Banc de duel de véhicules (T-S5-10) : joue un <see cref="VehicleDuelScenario"/> à une distance de sa matrice
    /// (<see cref="VehicleDuel"/>), sur herbe plate de <see cref="TacticalMap.MinSize"/> m de côté au moins (distance et deux
    /// marges), sans aucune commande. Le duel de graine g à la distance d est le même quel que soit l'ordre des appels.
    /// </summary>
    public sealed class VehicleDuelBench
    {
        public VehicleDuelBench(DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries,
            DataRegistry<ShellDefinition> shells, BallisticsRules ballistics, DamageRules damage, MobilityRules mobility, GunneryRules gunnery,
            VehicleAIRules ai)
        {
            Vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            Geometries = geometries ?? throw new ArgumentNullException(nameof(geometries));
            Shells = shells ?? throw new ArgumentNullException(nameof(shells));
            Ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
            DamageRules = damage ?? throw new ArgumentNullException(nameof(damage));
            Mobility = mobility ?? throw new ArgumentNullException(nameof(mobility));
            Gunnery = gunnery ?? throw new ArgumentNullException(nameof(gunnery));
            AIRules = ai ?? throw new ArgumentNullException(nameof(ai));
            for (int g = 0; g < geometries.Count; g++)
            {
                MaxRadius = Fix.Max(MaxRadius, geometries[g].BoundingRadius);
            }
        }

        internal DataRegistry<VehicleDefinition> Vehicles { get; }

        internal DataRegistry<VehicleGeometry> Geometries { get; }

        internal DataRegistry<ShellDefinition> Shells { get; }

        internal BallisticsRules Ballistics { get; }

        internal DamageRules DamageRules { get; }

        internal MobilityRules Mobility { get; }

        internal GunneryRules Gunnery { get; }

        internal VehicleAIRules AIRules { get; }

        /// <summary>Plus grand rayon englobant des géométries (grille de présélection).</summary>
        internal Fix MaxRadius { get; }

        /// <summary>Duel prêt à jouer (tick 0). Distance hors de la matrice du scénario : <see cref="ArgumentException"/>.</summary>
        public VehicleDuel Start(VehicleDuelScenario scenario, int distanceM, ulong seed)
        {
            TacticalMap map = MapFor(scenario, distanceM);
            return new VehicleDuel(this, scenario, distanceM, seed, map, new DerivedLayers(map, null, null));
        }

        /// <summary>Joue jusqu'au bout le duel de graine <paramref name="seed"/> à <paramref name="distanceM"/>.</summary>
        public VehicleDuelResult Run(VehicleDuelScenario scenario, int distanceM, ulong seed)
        {
            TacticalMap map = MapFor(scenario, distanceM);
            return Play(new VehicleDuel(this, scenario, distanceM, seed, map, new DerivedLayers(map, null, null)));
        }

        /// <summary>Joue <paramref name="runs"/> duels de graines <paramref name="seed"/>, <paramref name="seed"/> + 1, … (même carte).</summary>
        public VehicleDuelSummary RunMany(VehicleDuelScenario scenario, int distanceM, ulong seed, int runs)
        {
            if (runs < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(runs), runs, "au moins un duel");
            }
            TacticalMap map = MapFor(scenario, distanceM);
            var layers = new DerivedLayers(map, null, null);
            var summary = new VehicleDuelSummary();
            for (int i = 0; i < runs; i++)
            {
                summary.Add(Play(new VehicleDuel(this, scenario, distanceM, unchecked(seed + (ulong)i), map, layers)));
            }
            return summary;
        }

        private static VehicleDuelResult Play(VehicleDuel duel)
        {
            while (!duel.IsOver)
            {
                duel.Step();
            }
            return duel.Result;
        }

        /// <summary>Herbe plate : distance et deux marges en largeur (au moins <see cref="TacticalMap.MinSize"/>), carré minimal en hauteur.</summary>
        private static TacticalMap MapFor(VehicleDuelScenario scenario, int distanceM)
        {
            if (scenario == null)
            {
                throw new ArgumentNullException(nameof(scenario));
            }
            if (!scenario.HasDistance(distanceM))
            {
                throw new ArgumentException($"{scenario.Id} : {distanceM} m hors de la matrice", nameof(distanceM));
            }
            int width = Math.Max(TacticalMap.MinSize, (int)Fix.Ceiling((Fix)distanceM + (scenario.MarginM * (Fix)2)));
            var map = new TacticalMap(width, TacticalMap.MinSize);
            map.Grounds.Fill(GroundType.Grass);
            return map;
        }
    }
}
