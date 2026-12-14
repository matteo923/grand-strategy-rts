// T-S5-07 : tests d'acceptation de l'antichar d'infanterie et des mines, écrits depuis la spécification du ticket et la
// roadmap (S5) : canons antichars, mines, fusils antichars et lance-roquettes de l'ère passent tous par la même fonction
// ResolveShot (T-S5-03), puis ApplyShot (T-S5-04). Le canon antichar tracté (M-42) est un véhicule armé (T-S5-06).
// Simulation à 20 ticks par seconde.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class AntiTankTests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string Ptrd = "antitank.sov.ptrd_41";
        private const string Rpzb = "antitank.ger.rpzb_54";
        private const string Tm41 = "antitank.sov.tm_41";
        private const int Tps = SoldierMovement.TicksPerSecond;

        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return File.ReadAllText(Path.Combine(dir!.FullName, Path.Combine(parts)));
        }

        private static DataRegistry<VehicleDefinition>? _vehicles;
        private static DataRegistry<VehicleGeometry>? _geometries;
        private static DataRegistry<ShellDefinition>? _shells;
        private static DataRegistry<PropDefinition>? _props;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DataRegistry<VehicleGeometry> Geometries() => _geometries ??=
            VehicleGeometry.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", Vehicles());

        private static DataRegistry<ShellDefinition> Shells() => _shells ??=
            ShellDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "shells.json"), "shells.json");

        private static DataRegistry<PropDefinition> Props() => _props ??=
            PropDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "props", "props.json"), "props.json");

        private static DataRegistry<AntiTankDefinition> AntiTank(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "weapons", "anti_tank.json");
            return AntiTankDefinition.Load(new StrictJsonReader(), edit == null ? text : edit(text), "anti_tank.json");
        }

        private static BallisticsRules Ballistic() =>
            BallisticsRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "ballistics.json"), "ballistics.json");

        private static string Replace(string text, string from, string to)
        {
            Assert.That(text, Does.Contain(from));
            return text.Replace(from, to);
        }

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static FVec2 P(double x, double y) => new FVec2(F(x), F(y));

        private sealed class World
        {
            public World(ulong seed = 7, DataRegistry<AntiTankDefinition>? types = null)
            {
                Map = new TacticalMap(512, 512);
                Map.Grounds.Fill(GroundType.Grass);
                var props = new PropLayer(Props(), 4);
                var layers = new DerivedLayers(Map, props, null);
                DataRegistry<VehicleDefinition> v = Vehicles();
                Types = types ?? AntiTank();
                Damage = new VehicleDamage(v, DamageRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "damage.json"), "damage.json", v), 48);
                Movement = new VehicleMovement(v, Geometries(), MobilityRules.Load(new StrictJsonReader(),
                    RepoFile("data", "base", "vehicles", "mobility.json"), "mobility.json", v), Damage, Map, layers, props);
                GunneryRules gunnery = GunneryRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "gunnery.json"), "gunnery.json", v);
                Gunnery = new VehicleGunnery(v, Geometries(), Shells(), Ballistic(), gunnery, Damage, Movement, new VehicleGrid(48, 32, 32, (Fix)16, (Fix)6));
                Teams = new InfantryAntiTank(Types, v, Geometries(), Shells(), Ballistic(), Damage, Movement, Gunnery,
                    new VehicleGrid(48, 32, 32, (Fix)16, (Fix)6), 16);
                Mines = new Minefield(Types, v, Geometries(), Shells(), Ballistic(), Damage, Movement, new VehicleGrid(48, 32, 32, (Fix)16, (Fix)6), 64);
                MoveRng = Pcg32.ForStream(seed, "mouvement");
                FireRng = Pcg32.ForStream(seed, "tir");
            }

            public TacticalMap Map { get; }

            public DataRegistry<AntiTankDefinition> Types { get; }

            public VehicleDamage Damage { get; }

            public VehicleMovement Movement { get; }

            public VehicleGunnery Gunnery { get; }

            public InfantryAntiTank Teams { get; }

            public Minefield Mines { get; }

            public Pcg32 MoveRng { get; }

            public Pcg32 FireRng { get; }

            public int Add(string id, double x, double y, double yawDeg = 0, int side = 1)
            {
                int v = Damage.Add(Vehicles().IndexOf(id), side);
                Movement.Place(v, P(x, y), F(yawDeg * Math.PI / 180));
                return v;
            }

            public int Team(string id, double x, double y) => Teams.Add(Types.IndexOf(id), P(x, y));

            public void Step()
            {
                Movement.Step(MoveRng);
                Gunnery.Step(FireRng);
                Teams.Step(FireRng);
                Mines.Step(FireRng);
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Step();
                }
            }

            /// <summary>Avance jusqu'au tir suivant de l'équipe ; rend le nombre de ticks, ou -1 au-delà de <paramref name="max"/>.</summary>
            public int UntilShot(int team, int max)
            {
                int shots = Teams.ShotsFiredOf(team);
                for (int t = 1; t <= max; t++)
                {
                    Step();
                    if (Teams.ShotsFiredOf(team) > shots)
                    {
                        return t;
                    }
                }
                return -1;
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Damage.WriteHash(h);
                Movement.WriteHash(h);
                Gunnery.WriteHash(h);
                Teams.WriteHash(h);
                Mines.WriteHash(h);
                return h.Digest();
            }
        }

        private static int ComponentOf(string vehicle, ComponentKind kind)
        {
            VehicleDefinition def = Vehicles()[Vehicles().IndexOf(vehicle)];
            for (int c = 0; c < def.Components.Count; c++)
            {
                if (def.Components[c].Kind == kind)
                {
                    return c;
                }
            }
            throw new AssertionException($"{vehicle} sans {kind}");
        }

        [Test]
        public void Donnees_ChargeesEtCoherentes()
        {
            DataRegistry<AntiTankDefinition> types = AntiTank();
            AntiTankDefinition ptrd = types[types.IndexOf(Ptrd)];
            AntiTankDefinition rpzb = types[types.IndexOf(Rpzb)];
            AntiTankDefinition tm41 = types[types.IndexOf(Tm41)];
            Assert.That(ptrd.Kind, Is.EqualTo(AntiTankKind.AntiTankRifle));
            Assert.That(rpzb.Kind, Is.EqualTo(AntiTankKind.RocketLauncher));
            Assert.That(tm41.Kind, Is.EqualTo(AntiTankKind.Mine));
            Assert.That(Shells()[Shells().IndexOf(ptrd.Shell)].Kind, Is.EqualTo(ShellKind.ArmorPiercing), "fusil antichar : balle perforante");
            Assert.That(Shells()[Shells().IndexOf(rpzb.Shell)].Kind, Is.EqualTo(ShellKind.HollowCharge), "lance-roquettes : charge creuse");
            Assert.That(Shells()[Shells().IndexOf(tm41.Shell)].Kind, Is.EqualTo(ShellKind.HighExplosive), "mine : explosif");
            foreach (AntiTankDefinition w in new[] { ptrd, rpzb })
            {
                Assert.That(w.RangeM, Is.GreaterThan(Fix.Zero), w.Id);
                Assert.That(w.AimTicks, Is.GreaterThan(0), w.Id);
                Assert.That(w.ReloadTicks, Is.GreaterThan(0), w.Id);
                Assert.That(w.Rounds, Is.GreaterThan(0), w.Id);
            }
            Assert.That(rpzb.RangeM, Is.LessThan(ptrd.RangeM), "le lance-roquettes porte moins loin");
            Assert.That(tm41.DepthM, Is.GreaterThan(Fix.Zero), "mine enterrée");
        }

        [Test]
        public void Donnees_ChampsDUnAutreType_Refuses()
        {
            Assert.Throws<JsonDataException>(() => AntiTank(t => Replace(t, "\"kind\": \"mine\",", "\"kind\": \"mine\", \"range_m\": 10,")),
                "mine avec une portée");
            Assert.Throws<JsonDataException>(() => AntiTank(t => Replace(t, "\"kind\": \"rocket_launcher\",", "\"kind\": \"rocket_launcher\", \"depth_m\": 0.1,")),
                "arme avec une profondeur");
            Assert.Throws<JsonDataException>(() => AntiTank(t => Replace(t, "\"kind\": \"mine\",", "\"kind\": \"anti_tank_rifle\",")),
                "arme sans portée ni cadence");
        }

        [Test]
        public void Systemes_ObusInconnu_Refuse()
        {
            DataRegistry<AntiTankDefinition> bad = AntiTank(t => Replace(t, "\"shell.sov.b32_ptrd\"", "\"shell.sov.inconnu\""));
            Assert.Throws<ArgumentException>(() => new World(7, bad));
        }

        [Test]
        public void LanceRoquettes_PerceLaFaceAvantDuT70()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var w = new World(seed);
                int t70 = w.Add(T70, 200, 100, 180);
                int team = w.Team(Rpzb, 100, 100);
                w.Teams.SetTarget(team, t70);
                Assert.That(w.UntilShot(team, 30 * Tps), Is.GreaterThan(0), "tir");
                GunShot shot = w.Teams.LastShotOf(team);
                Assert.That(shot.Vehicle, Is.EqualTo(t70), "touché à 100 m");
                Assert.That(shot.Outcome, Is.EqualTo(ShotOutcome.Penetrated), "charge creuse contre 35 mm à 60°");
            }
        }

        [Test]
        public void FusilAntichar_FlancPerceAChaqueFois_FaceArretee()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var w = new World(seed);
                int flank = w.Add(PanzerIv, 100, 200, 0);
                int front = w.Add(PanzerIv, 400, 100, 180);
                int a = w.Team(Ptrd, 100, 100);
                int b = w.Team(Ptrd, 300, 100);
                w.Teams.SetTarget(a, flank);
                w.Teams.SetTarget(b, front);
                Assert.That(w.UntilShot(a, 30 * Tps), Is.GreaterThan(0));
                Assert.That(w.Teams.ShotsFiredOf(b), Is.EqualTo(1), "même arme, même visée");
                Assert.That(w.Teams.LastShotOf(a).Vehicle, Is.EqualTo(flank));
                Assert.That(w.Teams.LastShotOf(a).Outcome, Is.EqualTo(ShotOutcome.Penetrated), "flanc de 30 mm : P(100 m) le dépasse");
                Assert.That(w.Teams.LastShotOf(b).Vehicle, Is.EqualTo(front));
                Assert.That(w.Teams.LastShotOf(b).Outcome, Is.EqualTo(ShotOutcome.Stopped), "face de 50 mm : arrêtée");
            }
        }

        [Test]
        public void Portee_HorsDePortee_PasDeTir()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 400, 100, 180);
            int team = w.Team(Rpzb, 100, 100);
            w.Teams.SetTarget(team, pz);
            w.Run(20 * Tps);
            Assert.That(w.Teams.ShotsFiredOf(team), Is.Zero, "300 m : hors de portée");
            Assert.That(w.Teams.AimTicksOf(team), Is.Zero, "pas de visée hors de portée");
            w.Teams.MoveTo(team, P(320, 100));
            Assert.That(w.UntilShot(team, 30 * Tps), Is.GreaterThan(0), "à portée : tir");
        }

        [Test]
        public void Cadence_ViseePuisRechargement_PuisMunitionsEpuisees()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 300, 100, 180);
            int team = w.Team(Ptrd, 100, 100);
            AntiTankDefinition ptrd = w.Types[w.Types.IndexOf(Ptrd)];
            w.Teams.SetTarget(team, pz);
            Assert.That(w.UntilShot(team, 60 * Tps), Is.EqualTo(ptrd.AimTicks), "premier tir à la fin de la visée");
            Assert.That(w.UntilShot(team, 60 * Tps), Is.EqualTo(ptrd.ReloadTicks), "second tir après le rechargement");
            Assert.That(w.Teams.RoundsOf(team), Is.EqualTo(ptrd.Rounds - 2));
            w.Run((ptrd.Rounds * ptrd.ReloadTicks) + Tps);
            Assert.That(w.Teams.ShotsFiredOf(team), Is.EqualTo(ptrd.Rounds), "munitions épuisées");
            Assert.That(w.Teams.RoundsOf(team), Is.Zero);
            Assert.That(w.UntilShot(team, 10 * Tps), Is.EqualTo(-1), "l'arme se tait");
        }

        [Test]
        public void Mine_SousLeChar_ExploseUneFois_PerceLePlancher()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0);
            int beside = w.Mines.Lay(w.Types.IndexOf(Tm41), P(150, 110));
            int mine = w.Mines.Lay(w.Types.IndexOf(Tm41), P(150, 100));
            int tracks = ComponentOf(PanzerIv, ComponentKind.Tracks);
            int hp = w.Damage.ComponentHitPointsOf(pz, tracks);
            w.Movement.SetDestination(pz, P(200, 100));
            w.Run(40 * Tps);
            Assert.That(w.Mines.IsLive(mine), Is.False, "le char est passé sur la mine");
            Assert.That(w.Mines.VictimOf(mine), Is.EqualTo(pz));
            Assert.That(w.Mines.LastResultOf(mine).Outcome, Is.EqualTo(ShotOutcome.Penetrated), "plancher de 10 mm percé");
            Assert.That(w.Damage.ComponentHitPointsOf(pz, tracks), Is.LessThan(hp), "le train de roulement prend le souffle");
            Assert.That(w.Mines.IsLive(beside), Is.True, "mine à 10 m du passage : intacte");
            Assert.That(w.Mines.VictimOf(beside), Is.EqualTo(-1));

        }

        [Test]
        public void Mine_ExploseUneSeuleFois()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 150, 100, 0);
            int mine = w.Mines.Lay(w.Types.IndexOf(Tm41), P(150, 100));
            w.Mines.Step(w.FireRng);
            Assert.That(w.Mines.VictimOf(mine), Is.EqualTo(pz), "char posé sur la mine");
            Pcg32State after = w.FireRng.Save();
            for (int i = 0; i < 20; i++)
            {
                w.Mines.Step(w.FireRng);
            }
            Assert.That(w.FireRng.Save(), Is.EqualTo(after), "mine épuisée : plus aucun tir résolu");
            Assert.That(w.Mines.IsLive(mine), Is.False);
        }

        [Test]
        public void Mine_MemeResultatQueResolveShotDirect()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 150, 100, 30);
            AntiTankDefinition tm41 = w.Types[w.Types.IndexOf(Tm41)];
            int mine = w.Mines.Lay(w.Types.IndexOf(Tm41), P(150.4, 100.3));
            Pcg32State before = w.FireRng.Save();
            w.Mines.Step(w.FireRng);
            ShotResult got = w.Mines.LastResultOf(mine);

            VehicleDefinition def = Vehicles()[Vehicles().IndexOf(PanzerIv)];
            VehicleGeometry geo = Geometries()[Geometries().IndexOf("geometry.ger.panzer_iv_f2")];
            VehiclePose pose = w.Movement.PoseOf(pz);
            var from = new FVec3(F(150.4), F(100.3), -tm41.DepthM);
            Assert.That(VehicleHitTest.Raycast(def, geo, pose, from, new FVec3(from.X, from.Y, pose.Position.Z + (geo.BoundingRadius * (Fix)2)), out ArmorHit hit), Is.True);
            Assert.That(hit.Side, Is.EqualTo(ArmorSide.Bottom), "la mine frappe le plancher");
            var rng = new Pcg32(0, 0);
            rng.Restore(before);
            var components = new int[Ballistic().MaxComponentHits];
            var crew = new int[Ballistic().MaxCrewHits];
            ShotResult expected = Ballistics.ResolveShot(Shells()[Shells().IndexOf(tm41.Shell)], from, geo, pose, hit, Ballistic(), rng, components, crew);
            Assert.That(got.Outcome, Is.EqualTo(expected.Outcome));
            Assert.That(got.Roll, Is.EqualTo(expected.Roll));
            Assert.That(got.Margin, Is.EqualTo(expected.Margin));
            Assert.That(got.ComponentHits, Is.EqualTo(expected.ComponentHits));
            Assert.That(got.CrewHits, Is.EqualTo(expected.CrewHits));
        }

        private static World Battle(ulong seed = 11)
        {
            var w = new World(seed);
            for (int i = 0; i < 6; i++)
            {
                int pz = w.Add(PanzerIv, 40, 40 + (i * 40), 0, 0);
                w.Movement.SetDestination(pz, P(400, 40 + (i * 40)));
                w.Mines.Lay(w.Types.IndexOf(Tm41), P(120 + (i * 20), 40 + (i * 40)));
                int team = w.Team(i % 2 == 0 ? Ptrd : Rpzb, 220, 60 + (i * 40));
                w.Teams.SetTarget(team, pz);
            }
            return w;
        }

        [Test]
        public void Step_ZeroAllocationParTick()
        {
            World w = Battle();
            w.Run(Tps);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(20 * Tps);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Snapshot_RepriseIdentique_EtDeterministe()
        {
            World a = Battle();
            a.Run(10 * Tps);
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            a.Damage.Save(writer);
            a.Movement.Save(writer);
            a.Gunnery.Save(writer);
            a.Teams.Save(writer);
            a.Mines.Save(writer);
            writer.Complete();
            Pcg32State move = a.MoveRng.Save(), fire = a.FireRng.Save();
            a.Run(30 * Tps);
            int shots = 0, blown = 0;
            for (int t = 0; t < a.Teams.Count; t++)
            {
                shots += a.Teams.ShotsFiredOf(t);
            }
            for (int m = 0; m < a.Mines.Count; m++)
            {
                blown += a.Mines.IsLive(m) ? 0 : 1;
            }
            Assert.That(shots, Is.GreaterThan(5), "les équipes tirent");
            Assert.That(blown, Is.GreaterThan(0), "des mines explosent");

            World b = Battle();
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            b.Damage.Load(reader);
            b.Movement.Load(reader);
            b.Gunnery.Load(reader);
            b.Teams.Load(reader);
            b.Mines.Load(reader);
            reader.ReadEnd();
            b.MoveRng.Restore(move);
            b.FireRng.Restore(fire);
            b.Run(30 * Tps);
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()), "reprise depuis le snapshot");

            World c = Battle();
            c.Run(40 * Tps);
            Assert.That(c.Hash(), Is.EqualTo(a.Hash()), "même graine, même hash");
        }
    }
}
