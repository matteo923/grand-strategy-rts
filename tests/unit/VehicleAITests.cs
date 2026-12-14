// T-S5-08 : tests d'acceptation de l'IA subordonnée des véhicules, écrits depuis la spécification du ticket et la roadmap
// (S5) : choix d'obus selon la cible (perforant contre blindé, explosif contre infanterie ou véhicule léger) avec
// hystérésis, blindage frontal vers la menace incliné de 20 à 30°, jamais de dos à l'ennemi, positions défilées sur les
// pentes, dégagement automatique des obstacles, recul sous le feu, repli quand le véhicule est endommagé. Pièges du sprint :
// véhicules qui tournent sur place à l'infini, alternance rapide perforant/explosif. Simulation à 20 ticks par seconde.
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
    public class VehicleAITests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string Blitz = "vehicle.ger.opel_blitz";
        private const int Tps = SoldierMovement.TicksPerSecond;
        private const int Ap = 0;
        private const int He = 1;
        private const int PanzerMainGun = 4;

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

        private static string Replace(string text, string from, string to)
        {
            Assert.That(text, Does.Contain(from));
            return text.Replace(from, to);
        }

        private static VehicleAIRules Rules(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "vehicles", "vehicle_ai.json");
            return VehicleAIRules.Load(new StrictJsonReader(), edit == null ? text : edit(text), "vehicle_ai.json");
        }

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static double Deg(double radians) => radians * 180 / Math.PI;

        private static double Wrap(double a)
        {
            while (a > Math.PI)
            {
                a -= 2 * Math.PI;
            }
            while (a <= -Math.PI)
            {
                a += 2 * Math.PI;
            }
            return a;
        }

        private sealed class World
        {
            public World(ulong seed = 7, Action<TacticalMap>? paint = null, Func<string, string>? edit = null)
            {
                Map = new TacticalMap(512, 512);
                Map.Grounds.Fill(GroundType.Grass);
                paint?.Invoke(Map);
                var props = new PropLayer(Props(), 4);
                var layers = new DerivedLayers(Map, props, null);
                DataRegistry<VehicleDefinition> v = Vehicles();
                Damage = new VehicleDamage(v, DamageRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "damage.json"), "damage.json", v), 48);
                var mobility = MobilityRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "mobility.json"), "mobility.json", v);
                Movement = new VehicleMovement(v, Geometries(), mobility, Damage, Map, layers, props);
                var ballistics = BallisticsRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "ballistics.json"), "ballistics.json");
                var gunnery = GunneryRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "gunnery.json"), "gunnery.json", v);
                Gunnery = new VehicleGunnery(v, Geometries(), Shells(), ballistics, gunnery, Damage, Movement, new VehicleGrid(48, 32, 32, (Fix)16, (Fix)6));
                AI = new VehicleAI(v, Shells(), ballistics, Rules(edit), mobility, Damage, Movement, Gunnery, Map, layers);
                MoveRng = Pcg32.ForStream(seed, "mouvement");
                FireRng = Pcg32.ForStream(seed, "tir");
            }

            public TacticalMap Map { get; }

            public VehicleDamage Damage { get; }

            public VehicleMovement Movement { get; }

            public VehicleGunnery Gunnery { get; }

            public VehicleAI AI { get; }

            public Pcg32 MoveRng { get; }

            public Pcg32 FireRng { get; }

            public int Add(string id, double x, double y, double yawDeg = 0, int side = 0, int training = -1)
            {
                int v = Damage.Add(Vehicles().IndexOf(id), side);
                Movement.Place(v, new FVec2(F(x), F(y)), F(yawDeg * Math.PI / 180));
                if (training >= 0)
                {
                    Gunnery.Arm(v, training);
                }
                return v;
            }

            public void Step()
            {
                AI.Step();
                Movement.Step(MoveRng);
                Gunnery.Step(FireRng);
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Step();
                }
            }

            public double X(int v) => D(Movement.PositionOf(v).X);

            public double Y(int v) => D(Movement.PositionOf(v).Y);

            public double Distance(int a, int b) => Math.Sqrt(Math.Pow(X(a) - X(b), 2) + Math.Pow(Y(a) - Y(b), 2));

            /// <summary>Cosinus de l'angle entre l'avant de la coque de <paramref name="v"/> et la direction de <paramref name="threat"/>.</summary>
            public double FrontCos(int v, int threat)
            {
                double bearing = Math.Atan2(Y(threat) - Y(v), X(threat) - X(v));
                return Math.Cos(D(Movement.YawOf(v)) - bearing);
            }

            public double OffsetDeg(int v, int threat)
            {
                double bearing = Math.Atan2(Y(threat) - Y(v), X(threat) - X(v));
                return Math.Abs(Deg(Wrap(D(Movement.YawOf(v)) - bearing)));
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Damage.WriteHash(h);
                Movement.WriteHash(h);
                Gunnery.WriteHash(h);
                AI.WriteHash(h);
                return h.Digest();
            }
        }

        [Test]
        public void Regles_ChargeesEtBornees()
        {
            VehicleAIRules r = Rules();
            Assert.That(Deg(D(r.FacingAngle)), Is.InRange(20.0, 30.0), "inclinaison de 20 à 30° (roadmap)");
            Assert.That(D(r.HighExplosiveAbove), Is.GreaterThan(D(r.ArmorPiercingBelow)), "bande d'hystérésis");
            Assert.That(r.MinHoldTicks, Is.EqualTo(5 * Tps));
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"angle_deg\": 25", "\"angle_deg\": 35")));
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"armor_piercing_below\": 0.9", "\"armor_piercing_below\": 2")));
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"crest_m\": {\"min\": 3, \"max\": 10}", "\"crest_m\": {\"min\": 10, \"max\": 3}")));
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"recoil_m\": 12,", "")));
        }

        [Test]
        public void Obus_PerforantContreBlinde_ExplosifContreVehiculeLeger()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            int t70 = w.Add(T70, 400, 100, 180, 1);
            int truck = w.Add(Blitz, 400, 140, 180, 1);
            // Le char tire : chaque phase se vérifie avant que la cible ne soit mise hors de combat (visée de 2 s au moins).
            w.Gunnery.SetTarget(pz, truck);
            w.Run(Tps);
            Assert.That(w.Gunnery.SelectedShellOf(pz), Is.EqualTo(He), "explosif contre le camion (non blindé)");
            w.Gunnery.SetTarget(pz, t70);
            w.Run(6 * Tps);
            Assert.That(w.Gunnery.SelectedShellOf(pz), Is.EqualTo(Ap), "perforant contre le T-70 (blindé), après la tenue de 5 s");

            var w2 = new World();
            int p2 = w2.Add(PanzerIv, 100, 100, 0, 0, 100);
            int t2 = w2.Add(T70, 400, 100, 180, 1);
            w2.Gunnery.SelectShell(p2, He);
            w2.Gunnery.SetTarget(p2, t2);
            w2.Run(Tps);
            Assert.That(w2.Gunnery.SelectedShellOf(p2), Is.EqualTo(Ap), "explosif chargé, cible blindée : perforant");
        }

        [Test]
        public void Obus_ExplosifContreInfanterie()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            w.Run(Tps);
            Assert.That(w.Gunnery.SelectedShellOf(pz), Is.EqualTo(Ap), "sans cible, l'obus ne change pas");
            w.AI.EngageInfantry(pz, true);
            w.Run(Tps);
            Assert.That(w.Gunnery.SelectedShellOf(pz), Is.EqualTo(He), "explosif contre l'infanterie");
        }

        [Test]
        public void Obus_Hysteresis_PasDAlternanceRapide()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            int t70 = w.Add(T70, 400, 100, 180, 1);
            int truck = w.Add(Blitz, 400, 140, 180, 1);
            int changes = 0, last = w.Gunnery.SelectedShellOf(pz);
            for (int s = 0; s < 30; s++)
            {
                w.Gunnery.SetTarget(pz, s % 2 == 0 ? truck : t70);
                for (int t = 0; t < Tps; t++)
                {
                    w.Step();
                    if (w.Gunnery.SelectedShellOf(pz) != last)
                    {
                        last = w.Gunnery.SelectedShellOf(pz);
                        changes++;
                    }
                }
            }
            Assert.That(changes, Is.GreaterThan(0), "l'obus change");
            Assert.That(changes, Is.LessThanOrEqualTo(7), "au plus un changement par tenue de 5 s sur 30 s");

            // Dans la bande d'hystérésis, l'obus en place reste.
            var band = new World(edit: t => Replace(Replace(t, "\"high_explosive_above\": 1.25", "\"high_explosive_above\": 10"),
                "\"armor_piercing_below\": 0.9", "\"armor_piercing_below\": 0.1"));
            int p2 = band.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target = band.Add(T70, 400, 100, 180, 1);
            band.Gunnery.SelectShell(p2, He);
            band.Gunnery.SetTarget(p2, target);
            band.Run(10 * Tps);
            Assert.That(band.Gunnery.SelectedShellOf(p2), Is.EqualTo(He), "rapport dans la bande : pas de changement");
        }

        [Test]
        public void Orientation_BlindageFrontalVersLaMenace_Incline_SansTournerAlInfini()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 200, 100, 0, 0);
            int t70 = w.Add(T70, 200, 500, 270, 1);
            w.Run(10 * Tps);
            Assert.That(w.AI.ThreatOf(pz), Is.EqualTo(t70));
            double offset = w.OffsetDeg(pz, t70);
            Assert.That(offset, Is.InRange(20.0, 30.0), "avant de la coque à 20-30° de la menace");
            Fix yaw = w.Movement.YawOf(pz);
            FVec2 at = w.Movement.PositionOf(pz);
            for (int t = 0; t < 30 * Tps; t++)
            {
                w.Step();
                Assert.That(w.Movement.YawOf(pz), Is.EqualTo(yaw), $"tick {t} : le char ne tourne plus");
            }
            Assert.That(w.Movement.PositionOf(pz), Is.EqualTo(at), "terrain plat : pas de position défilée, il reste");
        }

        [Test]
        public void JamaisDeDos_TrajetVersLArriere_EnMarcheArriere()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 300, 300, 0, 0);
            int t70 = w.Add(T70, 480, 300, 180, 1);
            var goal = new FVec2((Fix)220, (Fix)300);
            w.AI.MoveTo(pz, goal);
            bool reversed = false;
            for (int t = 0; t < 90 * Tps; t++)
            {
                w.Step();
                Assert.That(w.FrontCos(pz, t70), Is.GreaterThan(0.0), $"tick {t} : jamais de dos à l'ennemi");
                reversed |= w.Movement.IsReversing(pz);
            }
            Assert.That(reversed, Is.True, "marche arrière");
            Assert.That(FVec2.DistanceSquared(w.Movement.PositionOf(pz), goal), Is.LessThan((Fix)9), "arrivé");
            Assert.That(w.AI.ManeuverOf(pz), Is.EqualTo(VehicleManeuver.Idle));

            // Sans menace, le même trajet se fait en marche avant.
            var free = new World();
            int p2 = free.Add(PanzerIv, 300, 300, 0, 0);
            free.AI.MoveTo(p2, goal);
            for (int t = 0; t < 60 * Tps; t++)
            {
                free.Step();
                Assert.That(free.Movement.IsReversing(p2), Is.False);
            }
            Assert.That(FVec2.DistanceSquared(free.Movement.PositionOf(p2), goal), Is.LessThan((Fix)9));
        }

        [Test]
        public void Defilement_GagneLaPositionDerriereLaCrete()
        {
            // Crête de 1,5 m entre x = 214 et 218 ; menace à l'est : sont défilées les cellules de 205 à 211 (crête de 3 à 10 m devant).
            var w = new World(paint: map =>
            {
                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 214; x <= 218; x++)
                    {
                        map.SetHeight(x, y, 150);
                    }
                }
            });
            int pz = w.Add(PanzerIv, 200.5, 200.5, 0, 0);
            int t70 = w.Add(T70, 500, 200.5, 180, 1);
            w.Run(40 * Tps);
            Assert.That(w.X(pz), Is.InRange(202.5, 212.0), "derrière la crête");
            Assert.That(w.AI.ManeuverOf(pz), Is.EqualTo(VehicleManeuver.Idle));
            Assert.That(w.FrontCos(pz, t70), Is.GreaterThan(0.8), "face à la menace");
            FVec2 at = w.Movement.PositionOf(pz);
            w.Run(20 * Tps);
            Assert.That(w.Movement.PositionOf(pz), Is.EqualTo(at), "il y reste");
        }

        [Test]
        public void Degagement_ContourneLObstacle()
        {
            var w = new World(paint: map =>
            {
                for (int y = 296; y <= 304; y++)
                {
                    for (int x = 120; x <= 123; x++)
                    {
                        map.SetGround(x, y, GroundType.DeepWater);
                    }
                }
            });
            int pz = w.Add(PanzerIv, 100, 300.5, 0, 0);
            var goal = new FVec2((Fix)160, F(300.5));
            w.AI.MoveTo(pz, goal);
            bool unstuck = false;
            for (int t = 0; t < 90 * Tps && w.AI.ManeuverOf(pz) != VehicleManeuver.Idle; t++)
            {
                w.Step();
                unstuck |= w.AI.ManeuverOf(pz) == VehicleManeuver.Unstick;
            }
            Assert.That(unstuck, Is.True, "bloqué, il se dégage");
            Assert.That(FVec2.DistanceSquared(w.Movement.PositionOf(pz), goal), Is.LessThan((Fix)9), "arrivé de l'autre côté");
        }

        [Test]
        public void SousLeFeu_ReculeFaceAuTireur()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 200, 0, 0);
            int t70 = w.Add(T70, 500, 200, 180, 1, 100);
            w.Gunnery.SetTarget(t70, pz);
            int shots = 0;
            double before = -1;
            for (int t = 0; t < 120 * Tps && before < 0; t++)
            {
                w.Step();
                if (w.Gunnery.ShotsFiredOf(t70) > shots)
                {
                    shots = w.Gunnery.ShotsFiredOf(t70);
                    if (w.Gunnery.LastShotOf(t70).Vehicle == pz)
                    {
                        before = w.Distance(pz, t70);
                    }
                }
            }
            Assert.That(before, Is.GreaterThan(0.0), "le T-70 touche le char");
            Assert.That(w.Damage.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed));
            bool recoil = false;
            for (int t = 0; t < 15 * Tps; t++)
            {
                w.Step();
                recoil |= w.AI.ManeuverOf(pz) == VehicleManeuver.Recoil;
                Assert.That(w.FrontCos(pz, t70), Is.GreaterThan(0.0), $"tick {t} : face au tireur");
            }
            Assert.That(recoil, Is.True);
            Assert.That(w.Distance(pz, t70), Is.GreaterThan(before + 8), "recul");
        }

        [Test]
        public void Endommage_SeReplie_UneSeuleFois()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 200, 250, 0, 0);
            int t70 = w.Add(T70, 450, 250, 180, 1);
            w.Run(5 * Tps);
            Assert.That(w.AI.ManeuverOf(pz), Is.EqualTo(VehicleManeuver.Idle), "intact : il tient");
            var rng = Pcg32.ForStream(3, "tir");
            var shot = new ShotResult(ShotOutcome.Penetrated, (Fix)500, Fix.One, (Fix)80, Fix.One, (Fix)30, (Fix)2, 1, 0);
            int[] gun = { PanzerMainGun };
            for (int i = 0; i < 10 && !w.Damage.IsComponentDestroyed(pz, PanzerMainGun); i++)
            {
                w.Damage.ApplyShot(pz, shot, gun, Array.Empty<int>(), rng);
            }
            Assert.That(w.Damage.CanFireMainGun(pz), Is.False, "canon détruit");
            double start = w.Distance(pz, t70);
            w.Step();
            Assert.That(w.AI.ManeuverOf(pz), Is.EqualTo(VehicleManeuver.Retreat));
            for (int t = 0; t < 150 * Tps; t++)
            {
                w.Step();
                Assert.That(w.FrontCos(pz, t70), Is.GreaterThan(0.0), $"tick {t} : repli face à la menace");
            }
            Assert.That(w.Distance(pz, t70), Is.GreaterThan(start + 140), "replié de 150 m");
            Assert.That(w.AI.ManeuverOf(pz), Is.EqualTo(VehicleManeuver.Idle), "une seule fois");
        }

        private static World Battle()
        {
            var w = new World(13, map =>
            {
                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        map.SetHeight(x, y, ((x * 7) + (y * 3)) % 400);
                    }
                }
            });
            for (int i = 0; i < 10; i++)
            {
                int a = w.Add(i % 2 == 0 ? PanzerIv : T70, 60, 40 + (i * 40), 0, 0, 40 + (i * 5));
                int b = w.Add(i % 3 == 0 ? Blitz : T70, 420, 40 + (i * 40), 180, 1, i % 3 == 0 ? -1 : 60);
                w.AI.MoveTo(a, new FVec2((Fix)250, (Fix)(40 + (i * 40))));
                w.AI.EngageInfantry(b, i % 2 == 0);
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
            a.AI.Save(writer);
            writer.Complete();
            Pcg32State move = a.MoveRng.Save(), fire = a.FireRng.Save();
            a.Run(20 * Tps);

            World b = Battle();
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            b.Damage.Load(reader);
            b.Movement.Load(reader);
            b.Gunnery.Load(reader);
            b.AI.Load(reader);
            reader.ReadEnd();
            b.MoveRng.Restore(move);
            b.FireRng.Restore(fire);
            b.Run(20 * Tps);
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()), "reprise depuis le snapshot");

            World c = Battle();
            c.Run(30 * Tps);
            Assert.That(c.Hash(), Is.EqualTo(a.Hash()), "même graine, même hash");
        }
    }
}
