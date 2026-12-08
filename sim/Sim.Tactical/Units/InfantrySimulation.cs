using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Simulation tactique de l'infanterie (T-S3-07 partie a, démo jouable) : soldats (<see cref="Units.Soldiers"/>) et
    /// mouvement (<see cref="SoldierMovement"/>) sur une carte, pilotés par des commandes (<see cref="InfantryCommands"/>)
    /// via <see cref="SimRunner"/>. Ordre d'un tick : commandes du tick dans l'ordre de la file (déjà triées), puis un pas
    /// de mouvement. Une commande inconnue, pour un soldat absent ou mort, ou vers une destination hors de la carte est
    /// ignorée (jamais d'exception en cours de partie).
    /// </summary>
    public sealed class InfantrySimulation : ISimulation
    {
        /// <summary>Version du snapshot de cette simulation (distincte de <see cref="SnapshotWriter.FormatVersion"/>).</summary>
        public const int SnapshotVersion = 1;

        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly byte[] _woods;
        private readonly MovementRules _rules;
        private readonly StateHasher _hasher = new StateHasher();

        public InfantrySimulation(TacticalMap map, DerivedLayers layers, ReadOnlySpan<byte> denseWoods, MovementRules rules,
            int capacity)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _woods = denseWoods.ToArray();
            Soldiers = new Soldiers(capacity);
            Movement = new SoldierMovement(Soldiers, map, layers, _woods, rules);
        }

        public Soldiers Soldiers { get; private set; }

        public SoldierMovement Movement { get; private set; }

        public long CurrentTick { get; private set; }

        /// <summary>Vrai si un soldat peut se tenir dans la cellule (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public bool IsPassableCell(int x, int y) =>
            x >= 0 && y >= 0 && x < _map.Width && y < _map.Height
            && Movement.IsPassable(new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2)));

        public void Tick(ReadOnlySpan<Command> commands)
        {
            for (int c = 0; c < commands.Length; c++)
            {
                Apply(commands[c]);
            }
            Movement.Step();
            CurrentTick++;
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(CurrentTick);
            Soldiers.WriteHash(_hasher);
            Movement.WriteHash(_hasher);
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var writer = new SnapshotWriter(output, SnapshotVersion);
            writer.WriteInt64(CurrentTick);
            Soldiers.Save(writer);
            Movement.Save(writer);
            writer.Complete();
        }

        public void Load(Stream input)
        {
            var reader = new SnapshotReader(input);
            if (reader.Version != SnapshotVersion)
            {
                throw new InvalidDataException($"infanterie : snapshot version {reader.Version}, {SnapshotVersion} attendue");
            }
            long tick = reader.ReadInt64();
            if (tick < 0)
            {
                throw new InvalidDataException($"infanterie : tick {tick} négatif");
            }
            Soldiers soldiers = Soldiers.Load(reader);
            var movement = new SoldierMovement(soldiers, _map, _layers, _woods, _rules);
            movement.Load(reader);
            reader.ReadEnd();
            Soldiers = soldiers;
            Movement = movement;
            CurrentTick = tick;
        }

        private void Apply(in Command command)
        {
            if (command.Type != InfantryCommands.MoveType || command.A <= 0 || command.A > int.MaxValue
                || command.D < 0 || command.D > (long)Gait.Run)
            {
                return;
            }
            int soldier = Soldiers.IndexOf((int)command.A);
            if (soldier < 0 || Soldiers.IsDead(soldier))
            {
                return;
            }
            var destination = new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C));
            if (destination.X < Fix.Zero || destination.Y < Fix.Zero || destination.X >= (Fix)_map.Width
                || destination.Y >= (Fix)_map.Height)
            {
                return;
            }
            Movement.SetDestination(soldier, destination, (Gait)command.D);
        }
    }
}
