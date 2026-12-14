using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Règles de l'IA subordonnée des véhicules (T-S5-08), lues dans <c>data/base/vehicles/vehicle_ai.json</c> (schéma
    /// <c>data/schemas/vehicle_ai.schema.json</c>). Angles en radians, durées en ticks
    /// (<see cref="SoldierMovement.TicksPerSecond"/>), hauteurs de crête en centimètres (unité de la carte). Contrôles que le
    /// schéma n'exprime pas : seuil du perforant sous celui de l'explosif (bande d'hystérésis non vide), bornes minimales au
    /// plus les maximales. Immuable.
    /// </summary>
    public sealed class VehicleAIRules
    {
        private static readonly string[] RootKeys =
        {
            "threat_range_m", "shell_choice", "facing", "back_limit_deg", "reverse_speed_fraction", "recoil_m", "retreat", "defilade",
            "unstick", "certainty", "sources",
        };

        private static readonly string[] MinMax = { "min", "max" };
        private static readonly Fix Tps = (Fix)SoldierMovement.TicksPerSecond;

        private VehicleAIRules(JsonValue root)
        {
            VehicleJson.OnlyKeys(root, RootKeys);
            ThreatRange = VehicleJson.Number(root, "threat_range_m", (Fix)10, (Fix)5000);

            JsonValue shell = root.Get("shell_choice");
            VehicleJson.OnlyKeys(shell, new[] { "high_explosive_above", "armor_piercing_below", "min_hold_s" });
            HighExplosiveAbove = VehicleJson.Number(shell, "high_explosive_above", Fix.FromRatio(1, 10), (Fix)10);
            ArmorPiercingBelow = VehicleJson.Number(shell, "armor_piercing_below", Fix.FromRatio(1, 10), (Fix)10);
            if (ArmorPiercingBelow >= HighExplosiveAbove)
            {
                throw shell.Get("armor_piercing_below").Error("« armor_piercing_below » doit rester sous « high_explosive_above » (hystérésis)");
            }
            MinHoldTicks = Ticks(VehicleJson.Number(shell, "min_hold_s", Fix.Zero, (Fix)60));

            JsonValue facing = root.Get("facing");
            VehicleJson.OnlyKeys(facing, new[] { "angle_deg", "tolerance_deg" });
            FacingAngle = Radians(VehicleJson.Number(facing, "angle_deg", (Fix)20, (Fix)30));
            FacingTolerance = Radians(VehicleJson.Number(facing, "tolerance_deg", Fix.FromRatio(1, 2), (Fix)20));
            BackLimit = Radians(VehicleJson.Number(root, "back_limit_deg", (Fix)90, (Fix)180));
            ReverseSpeedFraction = VehicleJson.Number(root, "reverse_speed_fraction", Fix.FromRatio(1, 20), Fix.One);
            RecoilMetres = VehicleJson.Number(root, "recoil_m", Fix.One, (Fix)200);

            JsonValue retreat = root.Get("retreat");
            VehicleJson.OnlyKeys(retreat, new[] { "distance_m", "crew_out", "components_destroyed" });
            RetreatMetres = VehicleJson.Number(retreat, "distance_m", (Fix)10, (Fix)2000);
            RetreatCrewOut = VehicleJson.Positive(retreat, "crew_out");
            RetreatComponentsDestroyed = VehicleJson.Positive(retreat, "components_destroyed");

            JsonValue defilade = root.Get("defilade");
            VehicleJson.OnlyKeys(defilade, new[] { "search_m", "step_m", "crest_m", "rise_m" });
            DefiladeSearchMetres = (int)VehicleJson.Number(defilade, "search_m", Fix.One, (Fix)100);
            DefiladeStepMetres = (int)VehicleJson.Number(defilade, "step_m", Fix.One, (Fix)20);
            JsonValue crest = defilade.Get("crest_m");
            VehicleJson.OnlyKeys(crest, MinMax);
            CrestMinMetres = (int)VehicleJson.Number(crest, "min", Fix.Zero, (Fix)50);
            CrestMaxMetres = (int)VehicleJson.Number(crest, "max", (Fix)CrestMinMetres, (Fix)50);
            JsonValue rise = defilade.Get("rise_m");
            VehicleJson.OnlyKeys(rise, MinMax);
            Fix riseMin = VehicleJson.Number(rise, "min", Fix.Zero, (Fix)10);
            RiseMinCm = (int)(riseMin * (Fix)100);
            RiseMaxCm = (int)(VehicleJson.Number(rise, "max", riseMin, (Fix)10) * (Fix)100);

            JsonValue unstick = root.Get("unstick");
            VehicleJson.OnlyKeys(unstick, new[] { "blocked_s", "reverse_m", "offset_m" });
            UnstickTicks = Math.Max(1, Ticks(VehicleJson.Number(unstick, "blocked_s", Fix.FromRatio(1, 20), (Fix)30)));
            UnstickReverseMetres = VehicleJson.Number(unstick, "reverse_m", Fix.One, (Fix)50);
            UnstickOffsetMetres = VehicleJson.Number(unstick, "offset_m", Fix.One, (Fix)50);
        }

        /// <summary>Portée de recherche de la menace, en m.</summary>
        public Fix ThreatRange { get; }

        /// <summary>Rapport (pénétration de l'explosif / épaisseur effective) au-dessus duquel l'explosif est choisi.</summary>
        public Fix HighExplosiveAbove { get; }

        /// <summary>Rapport au-dessous duquel le perforant est choisi.</summary>
        public Fix ArmorPiercingBelow { get; }

        /// <summary>Ticks minimaux entre deux changements d'obus.</summary>
        public int MinHoldTicks { get; }

        /// <summary>Inclinaison de la coque par rapport à la menace, en rad.</summary>
        public Fix FacingAngle { get; }

        /// <summary>Écart toléré avant de réorienter, en rad.</summary>
        public Fix FacingTolerance { get; }

        /// <summary>Écart trajet-menace au-delà duquel le trajet se fait en marche arrière, en rad.</summary>
        public Fix BackLimit { get; }

        /// <summary>Vitesse en marche arrière, fraction de la vitesse tout terrain.</summary>
        public Fix ReverseSpeedFraction { get; }

        public Fix RecoilMetres { get; }

        public Fix RetreatMetres { get; }

        public int RetreatCrewOut { get; }

        public int RetreatComponentsDestroyed { get; }

        public int DefiladeSearchMetres { get; }

        public int DefiladeStepMetres { get; }

        public int CrestMinMetres { get; }

        public int CrestMaxMetres { get; }

        public int RiseMinCm { get; }

        public int RiseMaxCm { get; }

        public int UnstickTicks { get; }

        public Fix UnstickReverseMetres { get; }

        public Fix UnstickOffsetMetres { get; }

        public static VehicleAIRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new VehicleAIRules(reader.Parse(text, source));
        }

        private static int Ticks(Fix seconds) => (int)Fix.Floor((seconds * Tps) + Fix.FromRatio(1, 2));

        private static Fix Radians(Fix degrees) => degrees * Fix.Pi / (Fix)180;
    }
}
