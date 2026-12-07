// T-S3-07 : bataille de démo du sprint S3 (40 soldats en 4 escouades sur une carte générée), assemblée depuis data/.
// ISimulation (pilotée par un SimRunner à 20 Hz) et ITacticalScene (branchée sur SelectionController). Ordre d'un tick,
// celui des tests de S3 : ordres reçus, navigation, formations, ordres en cours, mouvement ; puis capture pour la vue.
// Save/Load non pris en charge : le Navigator n'a pas encore de snapshot (dette de T-S3-05).
#nullable enable
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Selection;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Game.Presentation.Units
{
    public sealed class DemoBattle : ISimulation, ITacticalScene
    {
        private const int TicksPerSecond = SoldierMovement.TicksPerSecond;
        private const long MillionthsPerTick = 1_000_000;

        private readonly CommandQueue _queue = new CommandQueue();
        private readonly Orders _orders;
        private readonly StateHasher _hasher = new StateHasher();
        private readonly int _maxTicksPerFrame;
        private int _sequence;

        private DemoBattle(GeneratedMap generated, MovementRules movement, NavigationRules navigation, FormationRules formations,
            OrderRules orders, SoldierViewStyle style)
        {
            Generated = generated;
            Soldiers = new Soldiers(style.DemoSquads * style.DemoSquadRoles.Length);
            var layers = new DerivedLayers(Map, null!, null!);
            Movement = new SoldierMovement(Soldiers, Map, layers, generated.Woods, movement);
            Grid = new NavGrid(Map, layers, generated.Woods, movement);
            Navigator = new Navigator(Soldiers, Movement, Grid, navigation);
            Formations = new Formations(Soldiers, Movement, Grid, movement, formations, style.DemoSquads);
            _orders = new Orders(Soldiers, Movement, Navigator, Formations, Grid, null!, orders);
            Frames = new TickFrames(Soldiers.Capacity, style.SnapDistanceM);
            Runner = new SimRunner(this, _queue, TicksPerSecond);
            _maxTicksPerFrame = style.MaxTicksPerFrame;
        }

        public GeneratedMap Generated { get; }

        public TacticalMap Map => Generated.Map;

        public Soldiers Soldiers { get; }

        public SoldierMovement Movement { get; }

        public Formations Formations { get; }

        public Navigator Navigator { get; }

        public NavGrid Grid { get; }

        public BuildingLayer? Buildings => null;

        public SimRunner Runner { get; }

        /// <summary>Positions et orientations des deux derniers ticks, pour l'affichage interpolé.</summary>
        public TickFrames Frames { get; }

        /// <summary>Part du tick suivant déjà écoulée, dans [0, 1) : paramètre d'interpolation de l'image.</summary>
        public float Alpha => Runner.TickProgressMillionths / (float)MillionthsPerTick;

        public long CurrentTick { get; private set; }

        /// <summary>
        /// Construit la démo : carte du profil et de la graine de <paramref name="style"/>, règles lues par
        /// <paramref name="readData"/> (chemin relatif à <c>data/</c> → texte), escouades en ligne autour du centre.
        /// </summary>
        public static DemoBattle Create(IJsonReader reader, Func<string, string> readData, SoldierViewStyle style)
        {
            DataRegistry<RegionProfile> profiles = RegionProfile.Load(reader, readData("base/map/region_profiles.json"),
                "region_profiles.json");
            int profile = profiles.IndexOf(style.DemoProfile);
            GeneratedMap map = MapGenerator.Generate(profiles[profile], style.DemoSeed);
            return Create(reader, readData, style, map);
        }

        /// <summary>Comme l'autre surcharge, sur une carte déjà générée (celle qu'affiche la vue du terrain).</summary>
        public static DemoBattle Create(IJsonReader reader, Func<string, string> readData, SoldierViewStyle style, GeneratedMap map)
        {
            MovementRules movement = MovementRules.Load(reader, readData("base/units/movement.json"), "movement.json",
                readData("base/units/roles.json"), "roles.json");
            var battle = new DemoBattle(map, movement,
                NavigationRules.Load(reader, readData("base/units/navigation.json"), "navigation.json"),
                FormationRules.Load(reader, readData("base/units/formations.json"), "formations.json"),
                OrderRules.Load(reader, readData("base/units/orders.json"), "orders.json"), style);
            battle.Deploy(movement, style);
            battle.Frames.Capture(battle.Soldiers);
            return battle;
        }

        /// <summary>Joue les ticks contenus dans <paramref name="elapsedMicroseconds"/> (plafond des réglages) ; rend leur nombre.</summary>
        public int Advance(long elapsedMicroseconds) => Runner.Advance(elapsedMicroseconds, _maxTicksPerFrame);

        public void Submit(in Order order) => _queue.Enqueue(order.ToCommand(CurrentTick, 0, _sequence++));

        public void Tick(ReadOnlySpan<Command> commands)
        {
            _orders.Apply(commands);
            Navigator.Step();
            Formations.Step();
            _orders.Step();
            Movement.Step();
            CurrentTick++;
            Frames.Capture(Soldiers);
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(CurrentTick);
            Soldiers.WriteHash(_hasher);
            Movement.WriteHash(_hasher);
            Navigator.WriteHash(_hasher);
            Formations.WriteHash(_hasher);
            _orders.WriteHash(_hasher);
            return _hasher.Digest();
        }

        public void Save(Stream output) => throw new NotSupportedException("démo : Navigator sans snapshot (dette T-S3-05)");

        public void Load(Stream input) => throw new NotSupportedException("démo : Navigator sans snapshot (dette T-S3-05)");

        /// <summary>
        /// Centre de la cellule franchissable la plus proche de <paramref name="point"/> (anneaux carrés croissants, ordre
        /// fixe) ; le point lui-même s'il est sur une cellule franchissable.
        /// </summary>
        public FVec2 NearestWalkable(FVec2 point)
        {
            int w = Grid.Width, h = Grid.Height;
            int cx = Math.Clamp((int)Fix.Floor(point.X), 0, w - 1);
            int cy = Math.Clamp((int)Fix.Floor(point.Y), 0, h - 1);
            if ((int)Fix.Floor(point.X) == cx && (int)Fix.Floor(point.Y) == cy && Grid.WeightAt((cy * w) + cx) > 0)
            {
                return point;
            }
            Fix half = Fix.One / (Fix)2;
            for (int r = 0; r < Math.Max(w, h); r++)
            {
                for (int y = cy - r; y <= cy + r; y++)
                {
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        bool ring = y == cy - r || y == cy + r || x == cx - r || x == cx + r;
                        if (ring && x >= 0 && y >= 0 && x < w && y < h && Grid.WeightAt((y * w) + x) > 0)
                        {
                            return new FVec2((Fix)x + half, (Fix)y + half);
                        }
                    }
                }
            }
            throw new InvalidOperationException("carte sans cellule franchissable");
        }

        // Escouades côte à côte, centrées sur la carte, écartées de squad_gap_m, face à l'est (orientation 0) ; membres en
        // ligne nord-sud de part et d'autre du chef, à spacing_m (dans la cohésion : sinon le chef les attend) ; chacun sur
        // la cellule franchissable la plus proche ; formation en ligne.
        private void Deploy(MovementRules movement, SoldierViewStyle style)
        {
            int size = style.DemoSquadRoles.Length;
            var roles = new int[size];
            for (int m = 0; m < size; m++)
            {
                roles[m] = movement.RoleIndexOf(style.DemoSquadRoles[m]);
            }
            var members = new int[size];
            Fix centreX = (Fix)(Map.Width / 2), centreY = (Fix)(Map.Height / 2);
            for (int k = 0; k < style.DemoSquads; k++)
            {
                Fix x = centreX + (style.DemoSquadGap * ((Fix)(2 * k) - (Fix)(style.DemoSquads - 1)) / (Fix)2);
                for (int m = 0; m < size; m++)
                {
                    int side = (m + 1) / 2 * ((m & 1) == 1 ? 1 : -1); // 0, +1, -1, +2, -2…
                    FVec2 at = NearestWalkable(new FVec2(x, centreY + (style.DemoSpacing * (Fix)side)));
                    members[m] = Soldiers.Add(0, k, roles[m], at, Fix.Zero, style.DemoHitPoints);
                }
                Formations.Create(members, FormationKind.Line);
            }
        }
    }
}
