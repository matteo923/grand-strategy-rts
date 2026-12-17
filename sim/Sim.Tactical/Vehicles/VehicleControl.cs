using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Contrôle direct d'un véhicule par son équipage (T-S6-03), comme <see cref="DirectControl"/> pour un soldat. Par véhicule :
    /// joueur qui le tient (−1 : personne) et dernière entrée (<see cref="VehicleInput"/>, collante jusqu'à la suivante).
    /// Commandes : <see cref="TakeType"/> (A = véhicule), <see cref="ReleaseType"/> (rien), <see cref="VehicleInput.CommandType"/>.
    /// Un joueur tient au plus un véhicule : en prendre un autre relâche le premier ; un véhicule tenu par un autre joueur, absent,
    /// non posé, sans canon ou qui n'est plus servi (<see cref="VehicleCondition.Crewed"/>) est refusé ; une entrée pour un véhicule
    /// que le joueur ne tient pas est ignorée. Un véhicule qui n'est plus servi est relâché au début du tick suivant.
    /// <para>
    /// <see cref="Push"/>, avant les systèmes du tick : l'IA subordonnée se retire (<see cref="VehicleAI.SetDirect"/>), le canon est
    /// pointé à la main (<see cref="VehicleGunnery.SetManual"/> : gisement, élévation, gâchette ; coup en parabole), l'obus voulu est
    /// sélectionné (<see cref="VehicleGunnery.SelectShell"/>), le pilote mène le véhicule vers un point à
    /// <see cref="GunSightRules.DriveLookahead"/> devant, tourné de direction × <see cref="GunSightRules.DriveSteer"/> (gaz négatif :
    /// marche arrière à une fraction de la vitesse tout terrain ; gaz nul : arrêt). Au relâchement, le véhicule s'arrête et son IA
    /// reprend la main. Hash et snapshot : véhicules tenus seulement. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class VehicleControl
    {
        public const int TakeType = 16;

        public const int ReleaseType = 17;

        private const int RecordSize = 4 + 4 + 4 + 4 + 1 + 4 + 4 + 4;

        private static readonly Fix KmhToMps = Fix.FromRatio(10, 36);
        private static readonly Fix Axis = (Fix)DirectInput.AxisScale;

        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly VehicleDamage _damage;
        private readonly VehicleMovement _movement;
        private readonly VehicleGunnery _gunnery;
        private readonly VehicleAI _ai;
        private readonly int[] _controller;
        private readonly int[] _bearing;
        private readonly int[] _elevation;
        private readonly bool[] _fire;
        private readonly int[] _shell;
        private readonly int[] _throttle;
        private readonly int[] _steer;

        public VehicleControl(DataRegistry<VehicleDefinition> vehicles, GunSightRules rules, VehicleDamage damage, VehicleMovement movement,
            VehicleGunnery gunnery, VehicleAI ai)
        {
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _gunnery = gunnery ?? throw new ArgumentNullException(nameof(gunnery));
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            int capacity = damage.Capacity;
            _controller = new int[capacity];
            _controller.AsSpan().Fill(-1);
            _bearing = new int[capacity];
            _elevation = new int[capacity];
            _fire = new bool[capacity];
            _shell = new int[capacity];
            _throttle = new int[capacity];
            _steer = new int[capacity];
            gunnery.UseSight(rules);
        }

        public GunSightRules Rules { get; }

        public static Command Take(long tick, int player, int sequence, int vehicle) =>
            new Command(tick, player, sequence, TakeType, vehicle, 0, 0, 0);

        public static Command Release(long tick, int player, int sequence) =>
            new Command(tick, player, sequence, ReleaseType, 0, 0, 0, 0);

        /// <summary>Véhicule tenu par <paramref name="player"/>, ou −1.</summary>
        public int ControlledBy(int player)
        {
            for (int v = 0; v < _damage.Count; v++)
            {
                if (_controller[v] == player)
                {
                    return v;
                }
            }
            return -1;
        }

        public bool IsControlled(int vehicle) => _controller[Check(vehicle)] >= 0;

        /// <summary>Relâche les véhicules qui ne sont plus servis, puis applique les commandes 16 à 18, puis <see cref="Push"/>.</summary>
        public void Apply(ReadOnlySpan<Command> commands)
        {
            for (int v = 0; v < _damage.Count; v++)
            {
                if (_controller[v] >= 0 && _damage.ConditionOf(v) != VehicleCondition.Crewed)
                {
                    Free(v);
                }
            }
            for (int i = 0; i < commands.Length; i++)
            {
                ref readonly Command c = ref commands[i];
                if (c.Type == TakeType)
                {
                    TakeVehicle(c.Player, c.A);
                }
                else if (c.Type == ReleaseType)
                {
                    int held = ControlledBy(c.Player);
                    if (held >= 0)
                    {
                        Free(held);
                    }
                }
                else if (VehicleInput.TryParse(c, out VehicleInput input) && input.Vehicle < _damage.Count && _controller[input.Vehicle] == c.Player)
                {
                    int v = input.Vehicle;
                    _bearing[v] = input.Bearing;
                    _elevation[v] = input.Elevation;
                    _fire[v] = input.Fire;
                    _shell[v] = input.Shell;
                    _throttle[v] = input.Throttle;
                    _steer[v] = input.Steer;
                }
            }
            Push();
        }

        /// <summary>Pose l'état dérivé du contrôle (IA retirée, canon à la main, pilote) ; rejoué à chaque tick et après un chargement.</summary>
        public void Push()
        {
            for (int v = 0; v < _damage.Count; v++)
            {
                bool held = _controller[v] >= 0;
                _ai.SetDirect(v, held);
                if (!_gunnery.IsArmed(v))
                {
                    continue;
                }
                _gunnery.SetManual(v, held, DirectInput.AngleToRadians(_bearing[v]), DirectInput.AngleToRadians(_elevation[v]), _fire[v]);
                if (!held)
                {
                    continue;
                }
                if (_shell[v] < GunneryRules.MainGun(_vehicles[_damage.TypeOf(v)]).AmmoCount)
                {
                    _gunnery.SelectShell(v, _shell[v]);
                }
                Drive(v);
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            for (int v = 0; v < _damage.Count; v++)
            {
                if (_controller[v] < 0)
                {
                    continue;
                }
                hasher.Write(v);
                hasher.Write(_controller[v]);
                hasher.Write(_bearing[v]);
                hasher.Write(_elevation[v]);
                hasher.Write(_fire[v]);
                hasher.Write(_shell[v]);
                hasher.Write(_throttle[v]);
                hasher.Write(_steer[v]);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int held = 0;
            for (int v = 0; v < _damage.Count; v++)
            {
                held += _controller[v] >= 0 ? 1 : 0;
            }
            writer.WriteCount(held);
            for (int v = 0; v < _damage.Count; v++)
            {
                if (_controller[v] < 0)
                {
                    continue;
                }
                writer.WriteInt32(v);
                writer.WriteInt32(_controller[v]);
                writer.WriteInt32(_bearing[v]);
                writer.WriteInt32(_elevation[v]);
                writer.WriteBool(_fire[v]);
                writer.WriteInt32(_shell[v]);
                writer.WriteInt32(_throttle[v]);
                writer.WriteInt32(_steer[v]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/> puis rejoue <see cref="Push"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int held = reader.ReadCount(RecordSize);
            _controller.AsSpan().Fill(-1);
            for (int k = 0; k < held; k++)
            {
                int v = reader.ReadInt32();
                int player = reader.ReadInt32();
                var input = new VehicleInput(v, reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool(), reader.ReadInt32(), reader.ReadInt32(),
                    reader.ReadInt32());
                if ((uint)v >= (uint)_damage.Count || player < 0 || _controller[v] >= 0 || ControlledBy(player) >= 0
                    || !VehicleInput.TryParse(input.ToCommand(0, player, 0), out _))
                {
                    throw new InvalidDataException($"contrôle des véhicules : enregistrement {k} invalide");
                }
                _controller[v] = player;
                Store(v, input);
            }
            Push();
        }

        private void TakeVehicle(int player, long vehicle)
        {
            if (vehicle < 0 || vehicle >= _damage.Count)
            {
                return;
            }
            int v = (int)vehicle;
            if (_controller[v] == player || _controller[v] >= 0 || !_movement.IsPlaced(v) || !_gunnery.IsArmed(v)
                || _damage.ConditionOf(v) != VehicleCondition.Crewed)
            {
                return;
            }
            int held = ControlledBy(player);
            if (held >= 0)
            {
                Free(held);
            }
            _controller[v] = player;
            Fix bearing = _movement.YawOf(v) + _gunnery.TurretYawOf(v);
            Store(v, new VehicleInput(v, Units(bearing) & (DirectInput.AngleUnitsPerTurn - 1), Units(_gunnery.ElevationOf(v)), false,
                _gunnery.SelectedShellOf(v), 0, 0));
        }

        private void Store(int v, in VehicleInput input)
        {
            _bearing[v] = input.Bearing;
            _elevation[v] = input.Elevation;
            _fire[v] = input.Fire;
            _shell[v] = input.Shell;
            _throttle[v] = input.Throttle;
            _steer[v] = input.Steer;
        }

        private void Free(int v)
        {
            _controller[v] = -1;
            _fire[v] = false;
            if (_movement.IsPlaced(v))
            {
                _movement.Stop(v);
            }
        }

        private void Drive(int v)
        {
            int throttle = _throttle[v];
            if (throttle == 0)
            {
                if (_movement.HasDestination(v))
                {
                    _movement.Stop(v);
                }
                return;
            }
            Fix turn = Rules.DriveSteer * (Fix)_steer[v] / Axis;
            Fix heading = _movement.YawOf(v) + (throttle > 0 ? turn : Fix.Pi - turn);
            FVec2 at = _movement.PositionOf(v) + (new FVec2(FixMath.Cos(heading), FixMath.Sin(heading)) * Rules.DriveLookahead);
            if (throttle > 0)
            {
                _movement.SetDestination(v, at);
                return;
            }
            Fix offroad = _vehicles[_damage.TypeOf(v)].OffroadSpeedKmh * KmhToMps;
            _movement.SetReverse(v, at, offroad * (Fix)(-throttle) / Axis);
        }

        private static int Units(Fix radians) => (int)Fix.Floor((radians * (Fix)DirectInput.AngleUnitsPerTurn / Fix.TwoPi) + Fix.FromRatio(1, 2));

        private int Check(int vehicle)
        {
            if ((uint)vehicle >= (uint)_damage.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, "véhicule inconnu");
            }
            return vehicle;
        }
    }
}
