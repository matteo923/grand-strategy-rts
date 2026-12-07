using Core.Data;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Profil de région du générateur de carte (T-S2-03), lu dans <c>data/base/map/region_profiles.json</c> (schéma
    /// <c>data/schemas/region_profiles.schema.json</c>) : relief, climat, saison, sols, rivières, bois, villages, routes,
    /// fortifications. Climat et saison sont des étiquettes : leurs effets sont portés par les seuils de sol et
    /// l'humidité du profil. Immuable ; les unités sont dans le nom (cm, m, cellules, pour cent).
    /// </summary>
    public sealed class RegionProfile
    {
        private RegionProfile(JsonValue e)
        {
            Id = e.Get("id").AsString();
            NameKey = e.Get("name").AsString();
            SizeM = Int(e, "size_m", 512, 1024);
            Climate = e.Get("climate").AsString();
            Season = e.Get("season").AsString();
            JsonValue relief = e.Get("relief");
            ReliefBaseCm = Int(relief, "base_cm", -1000000, 1000000);
            ReliefAmplitudeCm = Int(relief, "amplitude_cm", 0, 1000000);
            ReliefWavelengthM = Int(relief, "wavelength_m", 2, 1024);
            ReliefOctaves = Int(relief, "octaves", 1, 8);
            JsonValue ground = e.Get("ground");
            Wetness = Int(ground, "wetness", 0, 255);
            MudWetness = Int(ground, "mud_wetness", 0, 256);
            RockLineCm = Int(ground, "rock_line_cm", int.MinValue, int.MaxValue);
            SnowLineCm = Int(ground, "snow_line_cm", int.MinValue, int.MaxValue);
            JsonValue rivers = e.Get("rivers");
            RiverThresholdCells = Int(rivers, "threshold_cells", 0, int.MaxValue);
            RiverDeepFactor = Int(rivers, "deep_factor", 1, 1 << 16);
            RiverWidthM = Int(rivers, "width_m", 1, 32);
            RiverBankM = Int(rivers, "bank_m", 0, 32);
            RiverBankWetness = Int(rivers, "bank_wetness", 0, 255);
            JsonValue woods = e.Get("woods");
            WoodsPercent = Int(woods, "percent", 0, 100);
            TreeSpacingM = Int(woods, "tree_spacing_m", 1, 64);
            JsonValue towns = e.Get("towns");
            TownCount = Int(towns, "count", 0, 16);
            TownRadiusM = Int(towns, "radius_m", 8, 256);
            LotSizeM = Int(towns, "lot_size_m", 4, 128);
            StreetWidthM = Int(towns, "street_width_m", 1, 16);
            HouseMarginM = Int(towns, "house_margin_m", 0, 16);
            JsonValue roads = e.Get("roads");
            RoadEntries = Int(roads, "entries", 0, 16);
            RoadWidthM = Int(roads, "width_m", 1, 16);
            RoadStepCost = Int(roads, "step_cost", 1, 1000);
            RoadSlopeCost = Int(roads, "slope_cost", 0, 1000);
            RoadWaterCost = Int(roads, "water_cost", 0, 1000000);
            RoadReusePercent = Int(roads, "reuse_percent", 1, 100);
            FortificationCount = Int(e, "fortifications", 0, 64);
        }

        public string Id { get; }

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameKey { get; }

        /// <summary>Côté de la carte carrée, en mètres (une cellule par mètre).</summary>
        public int SizeM { get; }

        /// <summary>Climat (<c>temperate</c>, <c>continental</c>, <c>mediterranean</c>, <c>alpine</c>).</summary>
        public string Climate { get; }

        /// <summary>Saison (<c>spring</c>, <c>summer</c>, <c>autumn</c>, <c>winter</c>).</summary>
        public string Season { get; }

        public int ReliefBaseCm { get; }
        public int ReliefAmplitudeCm { get; }
        public int ReliefWavelengthM { get; }
        public int ReliefOctaves { get; }

        public int Wetness { get; }

        /// <summary>Humidité à partir de laquelle l'herbe devient boue (256 : jamais).</summary>
        public int MudWetness { get; }

        public int RockLineCm { get; }
        public int SnowLineCm { get; }

        /// <summary>Surface drainée, en cellules, à partir de laquelle une cellule est une rivière ; 0 : aucune.</summary>
        public int RiverThresholdCells { get; }
        public int RiverDeepFactor { get; }
        public int RiverWidthM { get; }
        public int RiverBankM { get; }
        public int RiverBankWetness { get; }

        /// <summary>Part de la carte couverte de bois, en pour cent.</summary>
        public int WoodsPercent { get; }
        public int TreeSpacingM { get; }

        public int TownCount { get; }

        /// <summary>Demi-côté de l'emprise carrée d'un village, en mètres.</summary>
        public int TownRadiusM { get; }
        public int LotSizeM { get; }
        public int StreetWidthM { get; }
        public int HouseMarginM { get; }

        /// <summary>Nombre d'entrées de route sur les bords (points d'intérêt, en plus des villages).</summary>
        public int RoadEntries { get; }
        public int RoadWidthM { get; }
        public int RoadStepCost { get; }
        public int RoadSlopeCost { get; }
        public int RoadWaterCost { get; }
        public int RoadReusePercent { get; }

        public int FortificationCount { get; }

        /// <summary>Lit un document <c>{"entries": [...]}</c> de profils ; une valeur hors bornes lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<RegionProfile> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<RegionProfile>.Load(reader, text, source, Parse);

        /// <summary>Construit un profil depuis une entrée JSON (identifiant compris).</summary>
        public static RegionProfile Parse(JsonValue entry) => new RegionProfile(entry);

        private static int Int(JsonValue obj, string key, int min, int max)
        {
            JsonValue node = obj.Get(key);
            int value = node.AsInt();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
