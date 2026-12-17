using System;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Duel de véhicules à commandes (T-S6-03) : un <see cref="VehicleDuel"/> et le contrôle direct de son équipage
    /// (<see cref="VehicleControl"/>), joués par <see cref="SimRunner"/> (replays, snapshots, hash). Ordre d'un tick : contrôle
    /// (véhicules plus servis relâchés, commandes 16 à 18, état dérivé), puis <see cref="VehicleDuel.Step"/> (IA, mouvement, tir,
    /// dégâts). Duel fini : les ticks passent, seul le contrôle suit (relâchement). Sans commande, le duel est celui du banc, tick pour tick.
    /// </summary>
    public sealed class VehicleDuelSimulation : ISimulation
    {
        /// <summary>Version du snapshot ; <see cref="Load"/> refuse toute autre version.</summary>
        public const int SnapshotVersion = 1;

        private readonly StateHasher _hasher = new StateHasher();

        public VehicleDuelSimulation(VehicleDuelBench bench, VehicleDuel duel, GunSightRules sight)
        {
            if (bench == null)
            {
                throw new ArgumentNullException(nameof(bench));
            }
            Duel = duel ?? throw new ArgumentNullException(nameof(duel));
            Control = new VehicleControl(bench.Vehicles, sight, duel.Damage, duel.Movement, duel.Gunnery, duel.AI);
        }

        public VehicleDuel Duel { get; }

        public VehicleControl Control { get; }

        public long CurrentTick { get; private set; }

        public void Tick(ReadOnlySpan<Command> commands)
        {
            Control.Apply(commands); // aussi une fois le duel fini : un véhicule hors de combat est relâché
            Duel.Step();
            CurrentTick++;
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(CurrentTick);
            _hasher.Write(Duel.Tick);
            _hasher.Write(Duel.IsOver);
            Duel.Damage.WriteHash(_hasher);
            Duel.Movement.WriteHash(_hasher);
            Duel.Gunnery.WriteHash(_hasher);
            Duel.AI.WriteHash(_hasher);
            Control.WriteHash(_hasher);
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var writer = new SnapshotWriter(output, SnapshotVersion);
            writer.WriteInt64(CurrentTick);
            writer.WriteInt32(Duel.Tick);
            writer.WriteBool(Duel.IsOver);
            writer.WritePcg32(Duel.MoveRng.Save());
            writer.WritePcg32(Duel.FireRng.Save());
            Duel.Damage.Save(writer);
            Duel.Movement.Save(writer);
            Duel.Gunnery.Save(writer);
            Duel.AI.Save(writer);
            Control.Save(writer);
            writer.Complete();
        }

        /// <summary>Relit un snapshot dans un duel créé avec le même scénario, la même distance et la même graine.</summary>
        public void Load(Stream input)
        {
            var reader = new SnapshotReader(input);
            if (reader.Version != SnapshotVersion)
            {
                throw new InvalidDataException($"duel de véhicules : snapshot version {reader.Version}, {SnapshotVersion} attendue");
            }
            long tick = reader.ReadInt64();
            int duelTick = reader.ReadInt32();
            bool over = reader.ReadBool();
            if (tick < 0 || duelTick < 0 || duelTick > tick)
            {
                throw new InvalidDataException($"duel de véhicules : ticks {tick} et {duelTick} incohérents");
            }
            Duel.MoveRng.Restore(reader.ReadPcg32());
            Duel.FireRng.Restore(reader.ReadPcg32());
            Duel.Damage.Load(reader);
            Duel.Movement.Load(reader);
            Duel.Gunnery.Load(reader);
            Duel.AI.Load(reader);
            Control.Load(reader);
            reader.ReadEnd();
            Duel.Restore(duelTick, over);
            CurrentTick = tick;
        }
    }
}
