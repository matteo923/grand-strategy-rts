using Core.Data;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Scénario du banc de duel de véhicules (T-S5-10), lu dans <c>data/base/vehicles/vehicle_duels.json</c> (schéma
    /// <c>data/schemas/vehicle_duels.schema.json</c>) : un véhicule armé d'un canon par camp, son entraînement, et les distances
    /// de la matrice (strictement croissantes, chacune avec ses deux marges dans <see cref="TacticalMap.MaxSize"/>). Immuable.
    /// </summary>
    public sealed class VehicleDuelScenario
    {
        /// <summary>Distances au plus par scénario (borne du schéma).</summary>
        public const int MaxDistances = 8;

        private static readonly string[] Keys = { "id", "attacker", "defender", "distances_m", "margin_m", "max_duration_s", "certainty", "sources" };
        private static readonly string[] SideKeys = { "vehicle", "training" };

        private readonly int[] _distances;

        private VehicleDuelScenario(JsonValue entry, DataRegistry<VehicleDefinition> vehicles)
        {
            VehicleJson.OnlyKeys(entry, Keys);
            Id = entry.Get("id").AsString();
            Attacker = Side(entry.Get("attacker"), vehicles, out int attackerTraining);
            AttackerTraining = attackerTraining;
            Defender = Side(entry.Get("defender"), vehicles, out int defenderTraining);
            DefenderTraining = defenderTraining;
            MarginM = VehicleJson.Number(entry, "margin_m", (Fix)5, (Fix)200);
            Fix duration = VehicleJson.Number(entry, "max_duration_s", Fix.One, (Fix)3600);
            MaxTicks = (int)((duration * (Fix)SoldierMovement.TicksPerSecond) + Fix.FromRatio(1, 2));
            JsonValue list = entry.Get("distances_m");
            if (list.Count < 1 || list.Count > MaxDistances)
            {
                throw list.Error($"{list.Count} distances, attendu de 1 à {MaxDistances}");
            }
            _distances = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                int d = list[i].AsInt();
                if (d < 10 || d > 1000 || (i > 0 && d <= _distances[i - 1]))
                {
                    throw list[i].Error($"distance {d} m : attendu de 10 à 1 000 m, strictement croissantes");
                }
                if ((Fix)d + (MarginM * (Fix)2) > (Fix)TacticalMap.MaxSize)
                {
                    throw list[i].Error($"distance {d} m et marges de {MarginM} m : carte de plus de {TacticalMap.MaxSize} m");
                }
                _distances[i] = d;
            }
        }

        public string Id { get; }

        /// <summary>Véhicule du camp 0, à l'ouest.</summary>
        public string Attacker { get; }

        public int AttackerTraining { get; }

        /// <summary>Véhicule du camp 1, à l'est.</summary>
        public string Defender { get; }

        public int DefenderTraining { get; }

        /// <summary>Bord de carte de chaque côté, en m.</summary>
        public Fix MarginM { get; }

        /// <summary>Durée maximale d'un duel, en ticks : au-delà, duel nul.</summary>
        public int MaxTicks { get; }

        public int DistanceCount => _distances.Length;

        /// <summary>Distance n° <paramref name="index"/> de la matrice, en m.</summary>
        public int DistanceAt(int index) => _distances[index];

        /// <summary>Vrai si <paramref name="distanceM"/> fait partie de la matrice.</summary>
        public bool HasDistance(int distanceM) => System.Array.IndexOf(_distances, distanceM) >= 0;

        /// <summary>Lit un document <c>{"entries": [...]}</c> ; une valeur invalide lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<VehicleDuelScenario> Load(IJsonReader reader, string text, string source, DataRegistry<VehicleDefinition> vehicles) =>
            DataRegistry<VehicleDuelScenario>.Load(reader, text, source, entry => new VehicleDuelScenario(entry, vehicles));

        private static string Side(JsonValue node, DataRegistry<VehicleDefinition> vehicles, out int training)
        {
            VehicleJson.OnlyKeys(node, SideKeys);
            JsonValue id = node.Get("vehicle");
            if (!vehicles.TryGetIndex(id.AsString(), out int type))
            {
                throw id.Error($"véhicule « {id.AsString()} » inconnu");
            }
            if (GunneryRules.MainGun(vehicles[type]) == null)
            {
                throw id.Error($"« {id.AsString()} » n'a pas de canon");
            }
            JsonValue t = node.Get("training");
            training = t.AsInt();
            if (training < 0 || training > 100)
            {
                throw t.Error($"« training » vaut {training}, attendu de 0 à 100");
            }
            return id.AsString();
        }
    }
}
