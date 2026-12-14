using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Arme antichar de l'infanterie ou mine (T-S5-07), lue dans <c>data/base/weapons/anti_tank.json</c> (schéma
    /// <c>data/schemas/anti_tank.schema.json</c>). Chaque entrée renvoie à un obus de <c>shells.json</c>, résolu par
    /// <see cref="Ballistics.ResolveShot"/> comme un coup de canon. Arme (fusil antichar, lance-roquettes) : portée, visée,
    /// rechargement (en ticks, <see cref="SoldierMovement.TicksPerSecond"/>), coups, dispersion (radians), hauteur de bouche.
    /// Mine : profondeur. Les champs d'arme sont interdits pour une mine et inversement. Immuable.
    /// </summary>
    public sealed class AntiTankDefinition
    {
        private static readonly string[] KindNames = { "anti_tank_rifle", "rocket_launcher", "mine" };
        private static readonly string[] Keys =
        {
            "id", "designation", "kind", "shell", "range_m", "aim_s", "reload_s", "rounds", "dispersion_mrad", "muzzle_height_m",
            "depth_m", "certainty", "sources",
        };

        private static readonly string[] WeaponKeys = { "range_m", "aim_s", "reload_s", "rounds", "dispersion_mrad", "muzzle_height_m" };
        private static readonly Fix Tps = (Fix)SoldierMovement.TicksPerSecond;

        private AntiTankDefinition(JsonValue entry)
        {
            VehicleJson.OnlyKeys(entry, Keys);
            Id = entry.Get("id").AsString();
            Designation = entry.Get("designation").AsString();
            Kind = (AntiTankKind)VehicleJson.Enum(entry.Get("kind"), KindNames, "type d'antichar");
            Shell = entry.Get("shell").AsString();
            bool mine = Kind == AntiTankKind.Mine;
            foreach (string key in WeaponKeys)
            {
                if (mine && entry.TryGet(key, out JsonValue extra))
                {
                    throw extra.Error($"mine : « {key} » interdit (champ d'arme)");
                }
            }
            if (mine)
            {
                DepthM = VehicleJson.Number(entry, "depth_m", Fix.FromRatio(1, 100), (Fix)2);
                return;
            }
            if (entry.TryGet("depth_m", out JsonValue depth))
            {
                throw depth.Error("arme : « depth_m » interdit (champ de mine)");
            }
            RangeM = VehicleJson.Number(entry, "range_m", Fix.One, (Fix)2000);
            AimTicks = Ticks(VehicleJson.Number(entry, "aim_s", Fix.Zero, (Fix)60));
            ReloadTicks = System.Math.Max(1, Ticks(VehicleJson.Number(entry, "reload_s", Fix.FromRatio(1, 20), (Fix)120)));
            Rounds = VehicleJson.Positive(entry, "rounds");
            DispersionRadians = VehicleJson.Number(entry, "dispersion_mrad", Fix.Zero, (Fix)100) / (Fix)1000;
            MuzzleHeightM = VehicleJson.Number(entry, "muzzle_height_m", Fix.Zero, (Fix)5);
        }

        public string Id { get; }

        /// <summary>Désignation d'époque (texte, sans effet de jeu).</summary>
        public string Designation { get; }

        public AntiTankKind Kind { get; }

        /// <summary>Identifiant de l'obus (<see cref="ShellDefinition"/>).</summary>
        public string Shell { get; }

        /// <summary>Arme : portée, en m (distance horizontale au centre de la cible).</summary>
        public Fix RangeM { get; }

        /// <summary>Arme : visée avant le premier coup sur une cible, en ticks.</summary>
        public int AimTicks { get; }

        /// <summary>Arme : rechargement entre deux coups, en ticks (au moins 1).</summary>
        public int ReloadTicks { get; }

        /// <summary>Arme : coups portés.</summary>
        public int Rounds { get; }

        /// <summary>Arme : demi-largeur de l'écart angulaire, en radians.</summary>
        public Fix DispersionRadians { get; }

        /// <summary>Arme : hauteur de la bouche au-dessus du sol, en m.</summary>
        public Fix MuzzleHeightM { get; }

        /// <summary>Mine : profondeur de la charge sous le sol, en m.</summary>
        public Fix DepthM { get; }

        /// <summary>Lit un document <c>{"entries": [...]}</c> ; une valeur incohérente lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<AntiTankDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<AntiTankDefinition>.Load(reader, text, source, entry => new AntiTankDefinition(entry));

        private static int Ticks(Fix seconds) => (int)Fix.Floor((seconds * Tps) + Fix.FromRatio(1, 2));
    }
}
