using System;
using Core.Sim;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Entrée de l'équipage d'un véhicule contrôlé par un joueur (T-S6-03), une par tick (20 Hz), tout en entiers : la caméra
    /// quantifie avant d'envoyer. Tireur : gisement du canon voulu dans le repère de la carte (1/<see cref="DirectInput.AngleUnitsPerTurn"/>
    /// de tour depuis l'est, 0 à 65 535), élévation voulue (−16 384 à 16 384, ±90°), gâchette (<see cref="Fire"/>), ligne de
    /// dotation voulue (sélecteur d'obus, 0 à 3). Pilote : gaz et direction en 1/<see cref="DirectInput.AxisScale"/> (−1 024 à 1 024 ;
    /// gaz négatif = marche arrière, direction positive = à gauche).
    /// Commande (<see cref="CommandType"/>) : A = véhicule (16 bits bas) | obus &lt;&lt; 16 | gâchette &lt;&lt; 20 ; B = gisement ;
    /// C = élévation ; D = gaz (32 bits bas, signé) | direction &lt;&lt; 32.
    /// </summary>
    public readonly struct VehicleInput : IEquatable<VehicleInput>
    {
        /// <summary>Type de la commande d'entrée (prendre : 16, relâcher : 17, voir <see cref="VehicleControl"/>).</summary>
        public const int CommandType = 18;

        private const int MaxElevation = DirectInput.AngleUnitsPerTurn / 4;

        public VehicleInput(int vehicle, int bearing, int elevation, bool fire, int shell, int throttle, int steer)
        {
            Vehicle = vehicle;
            Bearing = bearing;
            Elevation = elevation;
            Fire = fire;
            Shell = shell;
            Throttle = throttle;
            Steer = steer;
        }

        public int Vehicle { get; }

        public int Bearing { get; }

        public int Elevation { get; }

        public bool Fire { get; }

        public int Shell { get; }

        public int Throttle { get; }

        public int Steer { get; }

        public Command ToCommand(long tick, int player, int sequence) =>
            new Command(tick, player, sequence, CommandType, (uint)Vehicle | ((long)Shell << 16) | ((Fire ? 1L : 0L) << 20),
                Bearing, Elevation, (uint)Throttle | ((long)Steer << 32));

        /// <summary>Lit une commande d'entrée de véhicule ; faux pour un autre type ou une valeur hors bornes.</summary>
        public static bool TryParse(in Command command, out VehicleInput input)
        {
            input = default;
            long a = command.A;
            int vehicle = (int)(a & 0xFFFF), shell = (int)((a >> 16) & 0xF);
            long fire = a >> 20;
            int throttle = unchecked((int)(command.D & 0xFFFFFFFFL)), steer = (int)(command.D >> 32);
            if (command.Type != CommandType || a < 0 || fire > 1 || shell >= VehicleGunnery.MaxAmmoLines
                || command.B < 0 || command.B >= DirectInput.AngleUnitsPerTurn || command.C < -MaxElevation || command.C > MaxElevation
                || Math.Abs(throttle) > DirectInput.AxisScale || Math.Abs(steer) > DirectInput.AxisScale)
            {
                return false;
            }
            input = new VehicleInput(vehicle, (int)command.B, (int)command.C, fire == 1, shell, throttle, steer);
            return true;
        }

        public bool Equals(VehicleInput other) =>
            Vehicle == other.Vehicle && Bearing == other.Bearing && Elevation == other.Elevation && Fire == other.Fire && Shell == other.Shell
            && Throttle == other.Throttle && Steer == other.Steer;

        public override bool Equals(object obj) => obj is VehicleInput other && Equals(other);

        public override int GetHashCode() => unchecked((((Vehicle * 31) + Bearing) * 31 + Elevation) * 31 + Throttle);

        public override string ToString() =>
            $"VehicleInput(v={Vehicle}, gisement={Bearing}, élévation={Elevation}, feu={Fire}, obus={Shell}, gaz={Throttle}, direction={Steer})";
    }
}
