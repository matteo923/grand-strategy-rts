using System;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Un duel de véhicules (T-S5-10), joué tick par tick : créé par <see cref="VehicleDuelBench.Start"/>, utilisé par le banc
    /// et par la démo jouable. Véhicule <see cref="Attacker"/> (camp 0) à l'ouest tourné vers l'est, <see cref="Defender"/>
    /// (camp 1) à la distance demandée à l'est tourné vers l'ouest, sur herbe plate, armés, sans ordre : leur IA subordonnée
    /// choisit cible, obus, orientation, recul et repli. Ordre par tick : <c>VehicleAI.Step</c>, <c>VehicleMovement.Step</c>
    /// (flux <c>mouvement</c>), <c>VehicleGunnery.Step</c> (flux <c>tir</c>), <c>VehicleDamage.Step</c>. Fin : un camp ne
    /// peut plus tirer de son canon principal (<see cref="VehicleDamage.CanFireMainGun"/>), ou plafond de durée (nul).
    /// Tout part de la graine ; aucune allocation par tick.
    /// </summary>
    public sealed class VehicleDuel
    {
        public const int Attacker = 0;
        public const int Defender = 1;

        private readonly int _maxTicks;
        private readonly Pcg32 _moveRng;
        private readonly Pcg32 _fireRng;
        private readonly VehiclePose[] _poses = new VehiclePose[2];

        internal VehicleDuel(VehicleDuelBench bench, VehicleDuelScenario scenario, int distanceM, ulong seed, TacticalMap map, DerivedLayers layers)
        {
            Map = map;
            _maxTicks = scenario.MaxTicks;
            _moveRng = Pcg32.ForStream(seed, "mouvement");
            _fireRng = Pcg32.ForStream(seed, "tir");
            Damage = new VehicleDamage(bench.Vehicles, bench.DamageRules, 2);
            Movement = new VehicleMovement(bench.Vehicles, bench.Geometries, bench.Mobility, Damage, map, layers, null);
            var grid = new VehicleGrid(2, (map.Width / GridCellM) + 1, (map.Height / GridCellM) + 1, (Fix)GridCellM, bench.MaxRadius);
            Gunnery = new VehicleGunnery(bench.Vehicles, bench.Geometries, bench.Shells, bench.Ballistics, bench.Gunnery, Damage, Movement, grid);
            AI = new VehicleAI(bench.Vehicles, bench.Shells, bench.Ballistics, bench.AIRules, bench.Mobility, Damage, Movement, Gunnery, map, layers);

            Fix west = ((Fix)map.Width - (Fix)distanceM) / (Fix)2;
            Fix y = (Fix)(map.Height / 2);
            Add(bench, scenario.Attacker, Attacker, new FVec2(west, y), Fix.Zero, scenario.AttackerTraining);
            Add(bench, scenario.Defender, Defender, new FVec2(west + (Fix)distanceM, y), Fix.Pi, scenario.DefenderTraining);
        }

        /// <summary>Cellule de la grille de présélection des tirs, en m (sans effet sur le résultat, T-S5-02).</summary>
        private const int GridCellM = 16;

        public TacticalMap Map { get; }

        public VehicleDamage Damage { get; }

        public VehicleMovement Movement { get; }

        public VehicleGunnery Gunnery { get; }

        public VehicleAI AI { get; }

        /// <summary>Ticks joués.</summary>
        public int Tick { get; private set; }

        public bool IsOver { get; private set; }

        /// <summary>Résultat à ce tick (vainqueur −1 tant que le duel n'est pas fini).</summary>
        public VehicleDuelResult Result
        {
            get
            {
                bool a = Damage.CanFireMainGun(Attacker), d = Damage.CanFireMainGun(Defender);
                int winner = !IsOver ? -1 : a && !d ? Attacker : d && !a ? Defender : -1;
                return new VehicleDuelResult(winner, Tick, Gunnery.ShotsFiredOf(Attacker), Gunnery.ShotsFiredOf(Defender));
            }
        }

        /// <summary>Flux <c>mouvement</c> et <c>tir</c> du duel, pour le snapshot de <see cref="VehicleDuelSimulation"/> (T-S6-03).</summary>
        internal Pcg32 MoveRng => _moveRng;

        internal Pcg32 FireRng => _fireRng;

        /// <summary>Remet le compte de ticks et la fin, après le chargement des systèmes (T-S6-03).</summary>
        internal void Restore(int tick, bool over)
        {
            Tick = tick;
            IsOver = over;
        }

        /// <summary>Avance d'un tick ; sans effet une fois le duel fini.</summary>
        public void Step()
        {
            if (IsOver)
            {
                return;
            }
            AI.Step();
            Movement.Step(_moveRng);
            Gunnery.Step(_fireRng);
            _poses[Attacker] = Movement.PoseOf(Attacker);
            _poses[Defender] = Movement.PoseOf(Defender);
            Damage.Step(_poses, ReadOnlySpan<FVec2>.Empty, ReadOnlySpan<int>.Empty);
            Tick++;
            IsOver = Tick >= _maxTicks || !Damage.CanFireMainGun(Attacker) || !Damage.CanFireMainGun(Defender);
        }

        private void Add(VehicleDuelBench bench, string vehicle, int side, FVec2 at, Fix yaw, int training)
        {
            int v = Damage.Add(bench.Vehicles.IndexOf(vehicle), side);
            Movement.Place(v, at, yaw);
            Gunnery.Arm(v, training);
        }
    }
}
