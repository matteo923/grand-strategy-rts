using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles du mouvement des véhicules (T-S5-05), lues dans <c>data/base/vehicles/mobility.json</c> (schéma
    /// <c>data/schemas/mobility.schema.json</c>) : sol (classe de vitesse, embourbement, multiplicateur par train de roulement),
    /// effets du rapport puissance-masse (accélération, pente franchissable), freinage, braquage et risque d'embourbement par
    /// train, pilotage, écrasement des décors, barre d'attelage, carburant par véhicule. Angles convertis en radians, durées en
    /// ticks (<see cref="SoldierMovement.TicksPerSecond"/>). Contrôles que le schéma n'exprime pas : chaque sol une fois,
    /// carburant pour chaque véhicule à moteur exactement (jamais une pièce tractée), tout terrain au moins la route. Immuable.
    /// </summary>
    public sealed class MobilityRules
    {
        private static readonly string[] RootKeys =
        {
            "grounds", "power_to_weight", "hand_acceleration_mps2", "mobilities", "driving", "bog_stuck_s", "crush", "tow_bar_m", "fuel",
            "certainty", "sources",
        };

        private static readonly string[] GroundNames = { "grass", "road", "mud", "snow", "sand", "rock", "shallow_water", "deep_water", "cobblestone" };
        private static readonly string[] MobilityNames = { "tracked", "half_tracked", "wheeled", "towed" };
        private static readonly string[] SpeedNames = { "road", "offroad" };
        private static readonly Fix Hundred = (Fix)100;

        private readonly Fix[] _multiplier = new Fix[GroundNames.Length * MobilityNames.Length];
        private readonly bool[] _offroad = new bool[GroundNames.Length];
        private readonly bool[] _bog = new bool[GroundNames.Length];
        private readonly Fix[] _braking = new Fix[MobilityNames.Length];
        private readonly Fix[] _turnRate = new Fix[MobilityNames.Length];
        private readonly Fix[] _turnRadius = new Fix[MobilityNames.Length];
        private readonly Fix[] _bogChance = new Fix[MobilityNames.Length];
        private readonly Fix[] _capacity;
        private readonly Fix[] _roadRate;
        private readonly Fix[] _offroadRate;

        private MobilityRules(JsonValue root, DataRegistry<VehicleDefinition> vehicles)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            JsonValue grounds = root.Get("grounds");
            var seenGround = new bool[GroundNames.Length];
            for (int i = 0; i < grounds.Count; i++)
            {
                JsonValue entry = grounds[i];
                VehicleJson.OnlyKeys(entry, new[] { "ground", "speed", "bog", "multipliers" });
                JsonValue name = entry.Get("ground");
                int g = VehicleJson.Enum(name, GroundNames, "sol");
                if (seenGround[g])
                {
                    throw name.Error($"sol « {GroundNames[g]} » cité deux fois");
                }
                seenGround[g] = true;
                _offroad[g] = VehicleJson.Enum(entry.Get("speed"), SpeedNames, "classe de vitesse") == 1;
                _bog[g] = entry.Get("bog").AsBool();
                JsonValue multipliers = entry.Get("multipliers");
                VehicleJson.OnlyKeys(multipliers, MobilityNames);
                for (int m = 0; m < MobilityNames.Length; m++)
                {
                    _multiplier[(g * MobilityNames.Length) + m] = VehicleJson.Number(multipliers, MobilityNames[m], Fix.Zero, Fix.One);
                }
            }
            for (int g = 0; g < GroundNames.Length; g++)
            {
                if (!seenGround[g])
                {
                    throw grounds.Error($"sol « {GroundNames[g]} » absent");
                }
            }

            JsonValue pw = root.Get("power_to_weight");
            VehicleJson.OnlyKeys(pw, new[] { "acceleration_mps2_per_hp_t", "max_acceleration_mps2", "climb_percent_per_hp_t", "max_climb_percent", "min_slope_factor" });
            AccelerationPerHpPerTonne = VehicleJson.Number(pw, "acceleration_mps2_per_hp_t", Fix.Zero, (Fix)10);
            MaxAcceleration = VehicleJson.Number(pw, "max_acceleration_mps2", Fix.FromRatio(1, 100), (Fix)20);
            ClimbPercentPerHpPerTonne = VehicleJson.Number(pw, "climb_percent_per_hp_t", Fix.Zero, Hundred);
            MaxClimbPercent = VehicleJson.Number(pw, "max_climb_percent", Fix.One, (Fix)200);
            MinSlopeFactor = VehicleJson.Number(pw, "min_slope_factor", Fix.FromRatio(1, 100), Fix.One);
            HandAcceleration = VehicleJson.Number(root, "hand_acceleration_mps2", Fix.FromRatio(1, 100), (Fix)10);

            JsonValue mobilities = root.Get("mobilities");
            VehicleJson.OnlyKeys(mobilities, MobilityNames);
            for (int m = 0; m < MobilityNames.Length; m++)
            {
                JsonValue entry = mobilities.Get(MobilityNames[m]);
                VehicleJson.OnlyKeys(entry, new[] { "braking_mps2", "turn_rate_deg_s", "turn_radius_m", "bog_chance_per_100m" });
                _braking[m] = VehicleJson.Number(entry, "braking_mps2", Fix.FromRatio(1, 100), (Fix)20);
                _turnRate[m] = Radians(VehicleJson.Number(entry, "turn_rate_deg_s", Fix.One, (Fix)360));
                _turnRadius[m] = VehicleJson.Number(entry, "turn_radius_m", Fix.Zero, Hundred);
                _bogChance[m] = VehicleJson.Number(entry, "bog_chance_per_100m", Fix.Zero, Fix.One);
            }

            JsonValue driving = root.Get("driving");
            VehicleJson.OnlyKeys(driving, new[] { "arrival_m", "pivot_above_deg", "crawl_fraction", "turn_circle_margin" });
            ArrivalMetres = VehicleJson.Number(driving, "arrival_m", Fix.FromRatio(1, 10), (Fix)50);
            PivotAbove = Radians(VehicleJson.Number(driving, "pivot_above_deg", Fix.One, (Fix)180));
            CrawlFraction = VehicleJson.Number(driving, "crawl_fraction", Fix.FromRatio(1, 100), Fix.One);
            TurnCircleMargin = VehicleJson.Number(driving, "turn_circle_margin", Fix.One, (Fix)4);
            JsonValue stuck = root.Get("bog_stuck_s");
            int stuckSeconds = stuck.AsInt();
            if (stuckSeconds < 1 || stuckSeconds > 3600)
            {
                throw stuck.Error($"« bog_stuck_s » vaut {stuckSeconds}, attendu entre 1 et 3600");
            }
            BogStuckTicks = stuckSeconds * SoldierMovement.TicksPerSecond;

            JsonValue crush = root.Get("crush");
            VehicleJson.OnlyKeys(crush, new[] { "min_mass_t", "max_hit_points", "max_height_cm" });
            CrushMinMassTonnes = VehicleJson.Number(crush, "min_mass_t", Fix.Zero, (Fix)200);
            CrushMaxHitPoints = crush.Get("max_hit_points").AsInt();
            CrushMaxHeightCm = crush.Get("max_height_cm").AsInt();
            TowBarMetres = VehicleJson.Number(root, "tow_bar_m", Fix.Zero, (Fix)20);

            _capacity = new Fix[vehicles.Count];
            _roadRate = new Fix[vehicles.Count];
            _offroadRate = new Fix[vehicles.Count];
            var seen = new bool[vehicles.Count];
            JsonValue fuel = root.Get("fuel");
            for (int i = 0; i < fuel.Count; i++)
            {
                JsonValue entry = fuel[i];
                VehicleJson.OnlyKeys(entry, new[] { "vehicle", "capacity_l", "road_l_per_km", "offroad_l_per_km" });
                JsonValue id = entry.Get("vehicle");
                if (!vehicles.TryGetIndex(id.AsString(), out int v))
                {
                    throw id.Error($"véhicule « {id.AsString()} » inconnu");
                }
                if (seen[v] || !vehicles[v].HasEngine)
                {
                    throw id.Error(seen[v] ? $"véhicule « {id.AsString()} » cité deux fois" : $"pièce tractée « {id.AsString()} » : pas de carburant");
                }
                seen[v] = true;
                _capacity[v] = VehicleJson.Number(entry, "capacity_l", Fix.One, (Fix)10000);
                _roadRate[v] = VehicleJson.Number(entry, "road_l_per_km", Fix.Zero, Hundred);
                _offroadRate[v] = VehicleJson.Number(entry, "offroad_l_per_km", _roadRate[v], Hundred);
            }
            for (int v = 0; v < vehicles.Count; v++)
            {
                if (vehicles[v].HasEngine && !seen[v])
                {
                    throw fuel.Error($"véhicule à moteur « {vehicles.IdAt(v)} » sans carburant");
                }
            }
        }

        /// <summary>Accélération par ch/t, en m/s².</summary>
        public Fix AccelerationPerHpPerTonne { get; }

        /// <summary>Plafond de l'accélération, en m/s².</summary>
        public Fix MaxAcceleration { get; }

        /// <summary>Pente franchissable par ch/t, en %.</summary>
        public Fix ClimbPercentPerHpPerTonne { get; }

        /// <summary>Plafond de la pente franchissable, en % (aussi celle d'une pièce poussée à bras).</summary>
        public Fix MaxClimbPercent { get; }

        /// <summary>Facteur de pente au plus bas.</summary>
        public Fix MinSlopeFactor { get; }

        /// <summary>Accélération d'une pièce tractée poussée à bras, en m/s².</summary>
        public Fix HandAcceleration { get; }

        /// <summary>Distance d'arrivée, en m.</summary>
        public Fix ArrivalMetres { get; }

        /// <summary>Écart de cap au-delà duquel un véhicule qui pivote s'arrête pour tourner, en radians.</summary>
        public Fix PivotAbove { get; }

        /// <summary>Part de la vitesse maximale en virage serré, et au plus bas, pour un véhicule à rayon de braquage.</summary>
        public Fix CrawlFraction { get; }

        /// <summary>Multiple du rayon de virage effectif sous lequel une destination proche du centre du cercle de braquage fait rouler droit.</summary>
        public Fix TurnCircleMargin { get; }

        /// <summary>Durée d'immobilisation d'un véhicule embourbé, en ticks.</summary>
        public int BogStuckTicks { get; }

        /// <summary>Masse au moins pour écraser un décor, en t.</summary>
        public Fix CrushMinMassTonnes { get; }

        /// <summary>Points de vie du type de décor au plus pour être écrasé.</summary>
        public int CrushMaxHitPoints { get; }

        /// <summary>Hauteur du type de décor au plus pour être écrasé, en cm.</summary>
        public int CrushMaxHeightCm { get; }

        /// <summary>Barre d'attelage, de l'arrière du tracteur à l'avant du remorqué, en m.</summary>
        public Fix TowBarMetres { get; }

        public Fix GroundMultiplier(Mobility mobility, GroundType ground) => _multiplier[((int)ground * MobilityNames.Length) + (int)mobility];

        /// <summary>Vrai si le sol prend la vitesse et la consommation tout terrain (faux : route).</summary>
        public bool IsOffroad(GroundType ground) => _offroad[(int)ground];

        public bool IsBogGround(GroundType ground) => _bog[(int)ground];

        /// <summary>Freinage, en m/s².</summary>
        public Fix Braking(Mobility mobility) => _braking[(int)mobility];

        /// <summary>Vitesse de rotation au plus, en rad/s.</summary>
        public Fix TurnRate(Mobility mobility) => _turnRate[(int)mobility];

        /// <summary>Rayon de braquage minimal, en m ; 0 : pivot sur place.</summary>
        public Fix TurnRadius(Mobility mobility) => _turnRadius[(int)mobility];

        /// <summary>Risque d'embourbement pour 100 m parcourus en sol embourbant.</summary>
        public Fix BogChancePer100M(Mobility mobility) => _bogChance[(int)mobility];

        /// <summary>Contenance des réservoirs du véhicule de rang <paramref name="vehicleType"/>, en litres (0 : pièce tractée).</summary>
        public Fix FuelCapacityLitres(int vehicleType) => _capacity[vehicleType];

        /// <summary>Consommation, en L/km, sur route ou en tout terrain.</summary>
        public Fix FuelLitresPerKm(int vehicleType, bool offroad) => offroad ? _offroadRate[vehicleType] : _roadRate[vehicleType];

        /// <summary>Lit les règles ; les véhicules cités sont cherchés dans <paramref name="vehicles"/>.</summary>
        public static MobilityRules Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles)
        {
            if (reader == null || vehicles == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(vehicles));
            }
            return new MobilityRules(reader.Parse(text, source), vehicles);
        }

        private static Fix Radians(Fix degrees) => degrees * Fix.Pi / (Fix)180;
    }
}
