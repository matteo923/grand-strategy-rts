using System.Collections.Generic;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Véhicule (schéma <c>vehicle</c>, T-S5-01), lu dans <c>data/base/vehicles/vehicles.json</c> (schéma
    /// <c>data/schemas/vehicles.schema.json</c>) : classe, mobilité, masse, moteur, vitesses, blindage par face de coque et de
    /// tourelle, composants, postes d'équipage, armes et munitions. Contrôles que le schéma n'exprime pas : toutes les faces
    /// de chaque partie présentes (plancher réservé à la coque), moteur absent si et seulement si le véhicule est tracté,
    /// vitesse tout terrain au plus la vitesse sur route, aucun composant ni poste en tourelle sans tourelle. Immuable.
    /// </summary>
    public sealed class VehicleDefinition
    {
        private static readonly string[] ClassNames =
        {
            "light_tank", "medium_tank", "heavy_tank", "tank_destroyer", "assault_gun", "anti_tank_gun", "truck", "half_track",
            "armored_car",
        };

        private static readonly string[] MobilityNames = { "tracked", "half_tracked", "wheeled", "towed" };
        private static readonly string[] PartNames = { "hull", "turret" };
        private static readonly string[] SideNames = { "front", "side", "rear", "top", "bottom" };
        private static readonly string[] TurretSides = { "front", "side", "rear", "top" };
        private static readonly string[] MaterialNames = { "rolled", "cast", "face_hardened" };
        private static readonly string[] ComponentNames = { "engine", "transmission", "fuel_tank", "ammo_rack", "main_gun", "tracks", "wheels", "radio" };
        private static readonly string[] RoleNames = { "commander", "gunner", "loader", "driver", "radio_operator", "crewman" };

        private readonly ArmorFace[] _armor = new ArmorFace[PartNames.Length * SideNames.Length];

        private VehicleDefinition(JsonValue entry)
        {
            Id = entry.Get("id").AsString();
            NameKey = entry.Get("name").AsString();
            Class = (VehicleClass)VehicleJson.Enum(entry.Get("class"), ClassNames, "classe de véhicule");
            JsonValue mobility = entry.Get("mobility");
            Mobility = (Mobility)VehicleJson.Enum(mobility, MobilityNames, "mobilité");
            MassTonnes = VehicleJson.Number(entry, "mass_t", Fix.FromRatio(1, 100), (Fix)200);
            HasEngine = entry.TryGet("engine", out JsonValue engine);
            if (HasEngine == (Mobility == Mobility.Towed))
            {
                throw (engine ?? mobility).Error(HasEngine ? "pièce tractée : pas de moteur" : "« engine » obligatoire sauf pour une pièce tractée");
            }
            if (HasEngine)
            {
                EngineDesignation = engine.Get("designation").AsString();
                EnginePowerHp = VehicleJson.Number(engine, "power_hp", Fix.One, (Fix)5000);
            }
            JsonValue speed = entry.Get("speed_kmh");
            RoadSpeedKmh = VehicleJson.Number(speed, "road", Fix.FromRatio(1, 10), (Fix)200);
            OffroadSpeedKmh = VehicleJson.Number(speed, "offroad", Fix.FromRatio(1, 10), RoadSpeedKmh);

            JsonValue armor = entry.Get("armor");
            VehicleJson.OnlyKeys(armor, PartNames);
            ReadPart(armor.Get("hull"), VehiclePart.Hull, SideNames);
            HasTurret = armor.TryGet("turret", out JsonValue turret);
            if (HasTurret)
            {
                ReadPart(turret, VehiclePart.Turret, TurretSides);
            }

            JsonValue components = entry.Get("components");
            var parts = new VehicleComponent[components.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = new VehicleComponent((ComponentKind)VehicleJson.Enum(components[i].Get("kind"), ComponentNames, "composant"), Part(components[i]));
            }
            Components = parts;

            JsonValue crew = entry.Get("crew");
            if (crew.Count == 0)
            {
                throw crew.Error("au moins un poste d'équipage");
            }
            var stations = new CrewStation[crew.Count];
            for (int i = 0; i < stations.Length; i++)
            {
                JsonValue roles = crew[i].Get("roles");
                if (roles.Count == 0)
                {
                    throw roles.Error("poste sans fonction");
                }
                CrewRole set = 0;
                for (int r = 0; r < roles.Count; r++)
                {
                    set |= (CrewRole)(1 << VehicleJson.Enum(roles[r], RoleNames, "fonction"));
                }
                stations[i] = new CrewStation(set, Part(crew[i]));
            }
            Crew = stations;

            JsonValue weapons = entry.Get("weapons");
            var list = new VehicleWeapon[weapons.Count];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = VehicleWeapon.Parse(weapons[i]);
            }
            Weapons = list;
        }

        public string Id { get; }

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameKey { get; }

        public VehicleClass Class { get; }

        public Mobility Mobility { get; }

        /// <summary>Masse en ordre de combat, en tonnes.</summary>
        public Fix MassTonnes { get; }

        /// <summary>Faux seulement pour une pièce tractée.</summary>
        public bool HasEngine { get; }

        /// <summary>Désignation du moteur (texte, sans effet de jeu) ; <c>null</c> sans moteur.</summary>
        public string EngineDesignation { get; }

        /// <summary>Puissance totale, en chevaux-vapeur métriques ; 0 sans moteur.</summary>
        public Fix EnginePowerHp { get; }

        /// <summary>Vitesse maximale sur route, en km/h.</summary>
        public Fix RoadSpeedKmh { get; }

        /// <summary>Vitesse maximale en tout terrain, en km/h, au plus <see cref="RoadSpeedKmh"/>.</summary>
        public Fix OffroadSpeedKmh { get; }

        public bool HasTurret { get; }

        public IReadOnlyList<VehicleComponent> Components { get; }

        public IReadOnlyList<CrewStation> Crew { get; }

        public IReadOnlyList<VehicleWeapon> Weapons { get; }

        /// <summary>Face <paramref name="side"/> de la partie <paramref name="part"/> (défaut : tourelle absente ou plancher de tourelle).</summary>
        public ArmorFace Armor(VehiclePart part, ArmorSide side) => _armor[((int)part * SideNames.Length) + (int)side];

        /// <summary>Lit un document <c>{"entries": [...]}</c> de véhicules ; une valeur incohérente lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<VehicleDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<VehicleDefinition>.Load(reader, text, source, Parse);

        /// <summary>Construit un véhicule depuis une entrée JSON (identifiant compris).</summary>
        public static VehicleDefinition Parse(JsonValue entry) => new VehicleDefinition(entry);

        private void ReadPart(JsonValue node, VehiclePart part, string[] sides)
        {
            VehicleJson.OnlyKeys(node, sides);
            for (int s = 0; s < sides.Length; s++)
            {
                JsonValue face = node.Get(sides[s]);
                _armor[((int)part * SideNames.Length) + s] = new ArmorFace(
                    VehicleJson.Number(face, "thickness_mm", Fix.Zero, (Fix)500),
                    VehicleJson.Number(face, "slope_deg", Fix.Zero, (Fix)89),
                    (ArmorMaterial)VehicleJson.Enum(face.Get("material"), MaterialNames, "acier"));
            }
        }

        private VehiclePart Part(JsonValue node)
        {
            JsonValue part = node.Get("part");
            var p = (VehiclePart)VehicleJson.Enum(part, PartNames, "partie");
            if (p == VehiclePart.Turret && !HasTurret)
            {
                throw part.Error("tourelle absente : rien ne peut y être placé");
            }
            return p;
        }
    }
}
