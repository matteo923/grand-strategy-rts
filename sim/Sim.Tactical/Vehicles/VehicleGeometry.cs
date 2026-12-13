using System.Collections.Generic;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Géométrie d'un véhicule (T-S5-02), lue dans <c>data/base/vehicles/vehicle_geometry.json</c> (schéma
    /// <c>vehicle_geometry.schema.json</c>) et rattachée à sa <see cref="VehicleDefinition"/> par identifiant. Coque : boîte
    /// posée au sol, centrée sur la position du véhicule ; tourelle : boîte posée sur le toit de la coque, centre décalé de
    /// <see cref="TurretOffset"/> dans le repère de la coque ; une boîte interne par composant et par poste d'équipage, dans
    /// l'ordre de la définition, contenue dans la boîte de sa partie. Dimensions en m. Immuable.
    /// </summary>
    public sealed class VehicleGeometry
    {
        private static readonly Fix MaxSize = (Fix)30;

        private VehicleGeometry(JsonValue entry, DataRegistry<VehicleDefinition> vehicles)
        {
            Id = entry.Get("id").AsString();
            JsonValue vehicle = entry.Get("vehicle");
            VehicleId = vehicle.AsString();
            if (!vehicles.TryGetIndex(VehicleId, out int index))
            {
                throw vehicle.Error($"véhicule « {VehicleId} » inconnu");
            }
            VehicleDefinition v = vehicles[index];
            HullSize = Size(entry.Get("hull"));
            HasTurret = entry.TryGet("turret", out JsonValue turret);
            if (HasTurret != v.HasTurret)
            {
                throw (turret ?? entry).Error(v.HasTurret ? "« turret » obligatoire : le véhicule a une tourelle" : "« turret » interdit : le véhicule n'a pas de tourelle");
            }
            Fix radius = Diagonal(HullSize);
            if (HasTurret)
            {
                TurretSize = Size(turret);
                JsonValue offset = turret.Get("offset_m");
                FVec3 o = Vector(offset, 2, -MaxSize, MaxSize);
                TurretOffset = new FVec2(o.X, o.Y);
                radius = Fix.Max(radius, TurretOffset.Length + Diagonal(TurretSize));
            }
            BoundingRadius = radius;

            var components = new VehiclePart[v.Components.Count];
            for (int i = 0; i < components.Length; i++)
            {
                components[i] = v.Components[i].Part;
            }
            Components = Boxes(entry.Get("components"), components, "composant");
            var crew = new VehiclePart[v.Crew.Count];
            for (int i = 0; i < crew.Length; i++)
            {
                crew[i] = v.Crew[i].Part;
            }
            Crew = Boxes(entry.Get("crew"), crew, "poste d'équipage");
        }

        public string Id { get; }

        /// <summary>Identifiant de la <see cref="VehicleDefinition"/> décrite.</summary>
        public string VehicleId { get; }

        /// <summary>Longueur (X), largeur (Y) et hauteur (Z) de la coque, en m.</summary>
        public FVec3 HullSize { get; }

        public bool HasTurret { get; }

        /// <summary>Dimensions de la tourelle (nulles sans tourelle).</summary>
        public FVec3 TurretSize { get; }

        /// <summary>Décalage horizontal du centre de la tourelle depuis celui de la coque, repère de la coque.</summary>
        public FVec2 TurretOffset { get; }

        /// <summary>Rayon horizontal du disque centré sur la position qui contient la coque et la tourelle quel que soit son cap.</summary>
        public Fix BoundingRadius { get; }

        /// <summary>Une boîte par composant, au même rang que <see cref="VehicleDefinition.Components"/>.</summary>
        public IReadOnlyList<InternalBox> Components { get; }

        /// <summary>Une boîte par poste, au même rang que <see cref="VehicleDefinition.Crew"/>.</summary>
        public IReadOnlyList<InternalBox> Crew { get; }

        /// <summary>
        /// Lit un document <c>{"entries": [...]}</c> de géométries rattachées aux véhicules de <paramref name="vehicles"/> ;
        /// une valeur incohérente lève une <see cref="JsonDataException"/>.
        /// </summary>
        public static DataRegistry<VehicleGeometry> Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles) =>
            DataRegistry<VehicleGeometry>.Load(reader, text, source, entry => new VehicleGeometry(entry, vehicles));

        private InternalBox[] Boxes(JsonValue list, VehiclePart[] parts, string what)
        {
            if (list.Count != parts.Length)
            {
                throw list.Error($"{list.Count} boîtes de {what}, attendu {parts.Length} (une par ligne de la définition du véhicule)");
            }
            var boxes = new InternalBox[parts.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                JsonValue at = list[i].Get("at_m");
                FVec3 center = Vector(at, 3, -MaxSize, MaxSize);
                FVec3 size = Size(list[i]);
                FVec3 half = (parts[i] == VehiclePart.Hull ? HullSize : TurretSize) / (Fix)2;
                if (Fix.Abs(center.X) + (size.X / (Fix)2) > half.X || Fix.Abs(center.Y) + (size.Y / (Fix)2) > half.Y
                    || Fix.Abs(center.Z) + (size.Z / (Fix)2) > half.Z)
                {
                    throw at.Error($"boîte de {what} {i} hors de sa partie ({(parts[i] == VehiclePart.Hull ? "coque" : "tourelle")})");
                }
                boxes[i] = new InternalBox(parts[i], center, size);
            }
            return boxes;
        }

        private static FVec3 Size(JsonValue node) => Vector(node.Get("size_m"), 3, Fix.FromRatio(1, 100), MaxSize);

        private static Fix Diagonal(FVec3 size) => new FVec2(size.X, size.Y).Length / (Fix)2;

        // Tableau d'exactement `count` nombres dans [min, max] ; z nul pour count = 2.
        private static FVec3 Vector(JsonValue node, int count, Fix min, Fix max)
        {
            if (node.Count != count)
            {
                throw node.Error($"{node.Count} composantes, attendu {count}");
            }
            var c = new Fix[3];
            for (int i = 0; i < count; i++)
            {
                c[i] = node[i].AsFix();
                if (c[i] < min || c[i] > max)
                {
                    throw node[i].Error($"composante {i} vaut {c[i]}, attendu entre {min} et {max}");
                }
            }
            return new FVec3(c[0], c[1], c[2]);
        }
    }
}
