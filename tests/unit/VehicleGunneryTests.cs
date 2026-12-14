// T-S5-06 : tests d'acceptation de la tourelle et du tir, écrits depuis la spécification du ticket et la roadmap (S5) :
// vitesses de rotation et limites d'élévation, temps de visée selon l'adresse du tireur, cadence selon le chargeur,
// changement d'obus en 2 s, dispersion croissante avec la distance. Le tir passe par la grille de présélection, puis
// ResolveShot (T-S5-03) et ApplyShot (T-S5-04). Simulation à 20 ticks par seconde.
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
    public class VehicleGunneryTests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string M42 = "vehicle.sov.m42_45mm";
        private const string Blitz = "vehicle.ger.opel_blitz";
        private const int Tps = SoldierMovement.TicksPerSecond;
        private const int Ap = 0;
        private const int He = 1;
        private const int PanzerLoader = 2;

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

        private static GunneryRules Rules(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "vehicles", "gunnery.json");
            return GunneryRules.Load(new StrictJsonReader(), edit == null ? text : edit(text), "gunnery.json", Vehicles());
        }

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static double Deg(Fix radians) => D(radians) * 180 / Math.PI;

        private sealed class World
        {
            public World(ulong seed = 7, Action<TacticalMap>? paint = null)
            {
                Map = new TacticalMap(512, 512);
                Map.Grounds.Fill(GroundType.Grass);
                paint?.Invoke(Map);
                var props = new PropLayer(Props(), 4);
                var layers = new DerivedLayers(Map, props, null);
                DataRegistry<VehicleDefinition> v = Vehicles();
                Damage = new VehicleDamage(v, DamageRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "damage.json"), "damage.json", v), 48);
                Movement = new VehicleMovement(v, Geometries(), MobilityRules.Load(new StrictJsonReader(),
                    RepoFile("data", "base", "vehicles", "mobility.json"), "mobility.json", v), Damage, Map, layers, props);
                var ballistics = BallisticsRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "ballistics.json"), "ballistics.json");
                Gunnery = new VehicleGunnery(v, Geometries(), Shells(), ballistics, Rules(), Damage, Movement, new VehicleGrid(48, 32, 32, (Fix)16, (Fix)6));
                MoveRng = Pcg32.ForStream(seed, "mouvement");
                FireRng = Pcg32.ForStream(seed, "tir");
            }

            public TacticalMap Map { get; }

            public VehicleDamage Damage { get; }

            public VehicleMovement Movement { get; }

            public VehicleGunnery Gunnery { get; }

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

            /// <summary>Avance jusqu'au tir suivant de <paramref name="v"/> ; rend le nombre de ticks, ou -1 au-delà de <paramref name="max"/>.</summary>
            public int UntilShot(int v, int max)
            {
                int shots = Gunnery.ShotsFiredOf(v);
                for (int t = 1; t <= max; t++)
                {
                    Step();
                    if (Gunnery.ShotsFiredOf(v) > shots)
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
                return h.Digest();
            }
        }

        [Test]
        public void Donnees_ChargeesEtCoherentes()
        {
            GunneryRules r = Rules();
            DataRegistry<VehicleDefinition> v = Vehicles();
            for (int t = 0; t < v.Count; t++)
            {
                bool gun = false;
                foreach (VehicleWeapon w in v[t].Weapons)
                {
                    gun |= w.IsGun;
                }
                Assert.That(r.HasGun(t), Is.EqualTo(gun), v.IdAt(t));
            }
            int pz = v.IndexOf(PanzerIv);
            Assert.That(r.ShellChangeTicks, Is.EqualTo(2 * Tps), "changement d'obus en 2 s (roadmap)");
            Assert.That(r.AimTicks(0), Is.GreaterThan(r.AimTicks(100)), "le tireur adroit vise plus vite");
            Assert.That(D(r.DispersionRadians(0)), Is.GreaterThan(D(r.DispersionRadians(100))), "le tireur adroit disperse moins");
            Assert.That(r.ReloadTicks(pz, true), Is.LessThan(r.ReloadTicks(pz, false)), "le chargeur accélère la cadence");
            Assert.That(Deg(r.MinElevation(pz)), Is.LessThan(0).And.GreaterThan(-90));
            Assert.That(Deg(r.MaxElevation(pz)), Is.GreaterThan(0));
            Assert.That(RepoFile("data", "base", "vehicles", "gunnery.json"), Does.Contain("docs/historical/vehicules.md"));
            Assert.That(RepoFile("docs", "historical", "vehicules.md"), Does.Contain("Tourelle et tir"));

            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "{\"vehicle\": \"vehicle.sov.t_70\"", "{\"vehicle\": \"vehicle.ger.opel_blitz\"")), "camion sans canon, T-70 oublié");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"elevation_deg\": {\"min\": -8, \"max\": 20}", "\"elevation_deg\": {\"min\": 25, \"max\": 20}")), "élévation inversée");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"training_100\": 2}", "\"training_100\": 9}")), "visée plus longue à l'entraînement maximal");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"no_loader\": 12", "\"no_loader\": 3")), "plus lent avec un chargeur");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"shell_change_s\": 2,", "\"shell_change_s\": 2, \"x\": 1,")), "clé inconnue");
        }

        [Test]
        public void Tourelle_TourneAuPlusASaVitesse_PuisTire()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target = w.Add(PanzerIv, 100, 400, 0, 1);
            w.Gunnery.SelectShell(pz, He);
            w.Gunnery.SetTarget(pz, target);
            double rate = 14.0 / Tps;
            double previous = 0;
            int laid = -1;
            for (int t = 1; t <= 10 * Tps && laid < 0; t++)
            {
                w.Step();
                double yaw = Deg(w.Gunnery.TurretYawOf(pz));
                Assert.That(Math.Abs(yaw - previous), Is.LessThanOrEqualTo(rate + 1e-6), "rotation par tick");
                Assert.That(D(w.Movement.YawOf(pz)), Is.EqualTo(0).Within(1e-9), "la coque ne bouge pas");
                previous = yaw;
                if (Math.Abs(yaw - 90) < 0.5)
                {
                    laid = t;
                }
            }
            int expected = (int)Math.Ceiling((90 - 0.5) / rate);
            Assert.That(laid, Is.InRange(expected - 1, expected + 1), "quart de tour à 14 °/s");
            Assert.That(w.Gunnery.ShotsFiredOf(pz), Is.Zero, "pas de tir avant la fin de la visée");
            Assert.That(D(w.Movement.PoseOf(pz).TurretYaw), Is.Zero, "la pose de mouvement ignore la tourelle");
            Assert.That(Deg(w.Gunnery.PoseOf(pz).TurretYaw), Is.EqualTo(90).Within(0.6), "pose de tir : tourelle tournée");
            int shot = w.UntilShot(pz, 20 * Tps);
            Assert.That(shot, Is.InRange(1, w.Gunnery.Rules.AimTicks(100) + 2), "tir après la visée");
        }

        [TestCase(0)]
        [TestCase(50)]
        [TestCase(100)]
        public void Visee_DureeSelonLAdresseDuTireur(int training)
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, training);
            int target = w.Add(PanzerIv, 600 - 100, 100, 180, 1);
            w.Gunnery.SetTarget(pz, target);
            int aim = w.Gunnery.Rules.AimTicks(training);
            Assert.That(aim, Is.EqualTo((int)Math.Round((6 - (4 * training / 100.0)) * Tps)), "6 s sans entraînement, 2 s au maximum");
            Assert.That(w.UntilShot(pz, 30 * Tps), Is.EqualTo(aim), "cible droit devant : tir à la fin de la visée");
        }

        [Test]
        public void Cadence_SelonLeChargeur()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target = w.Add(PanzerIv, 600 - 100, 100, 180, 1);
            int t70 = w.Add(T70, 100, 200, 0, 0, 100);
            int target2 = w.Add(PanzerIv, 600 - 100, 200, 180, 1);
            w.Gunnery.SelectShell(pz, He);
            w.Gunnery.SelectShell(t70, He);
            w.Gunnery.SetTarget(pz, target);
            w.Gunnery.SetTarget(t70, target2);
            GunneryRules r = w.Gunnery.Rules;
            int pzType = Vehicles().IndexOf(PanzerIv);
            int t70Type = Vehicles().IndexOf(T70);

            Assert.That(w.UntilShot(pz, 30 * Tps), Is.GreaterThan(0));
            Assert.That(w.UntilShot(pz, 30 * Tps), Is.EqualTo(r.ReloadTicks(pzType, true)), "chargeur valide : 6 s");
            Assert.That(w.Gunnery.ShotsFiredOf(t70), Is.GreaterThan(0));
            int before = w.Gunnery.ShotsFiredOf(t70);
            int t1 = w.UntilShot(t70, 30 * Tps);
            int t2 = w.UntilShot(t70, 30 * Tps);
            Assert.That(w.Gunnery.ShotsFiredOf(t70), Is.EqualTo(before + 2));
            Assert.That(t2, Is.EqualTo(r.ReloadTicks(t70Type, false)), "T-70 : le chef-tireur charge lui-même");
            Assert.That(t1, Is.LessThanOrEqualTo(t2));

            // Chargeur du Panzer IV blessé ou tué : le tireur charge lui-même.
            Span<int> crew = stackalloc int[] { PanzerLoader };
            var hit = new ShotResult(ShotOutcome.Penetrated, (Fix)500, Fix.One, (Fix)80, Fix.One, (Fix)30, (Fix)2, 0, 1);
            w.Damage.ApplyShot(pz, hit, ReadOnlySpan<int>.Empty, crew, Pcg32.ForStream(1, "tir"));
            Assert.That(w.Damage.CrewStatusOf(pz, PanzerLoader), Is.Not.EqualTo(CrewStatus.Active));
            Assert.That(w.Damage.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed));
            w.UntilShot(pz, 30 * Tps);
            Assert.That(w.UntilShot(pz, 30 * Tps), Is.EqualTo(r.ReloadTicks(pzType, false)), "sans chargeur : 12 s");
        }

        [Test]
        public void ChangementDObus_DeuxSecondes()
        {
            var w = new World();
            int t70 = w.Add(T70, 100, 100, 0, 0, 100);
            int target = w.Add(PanzerIv, 600 - 100, 100, 180, 1);
            w.Gunnery.SetTarget(t70, target);
            Assert.That(w.Gunnery.LoadedShellOf(t70), Is.EqualTo(Ap), "chargé du premier obus de la dotation");
            int ap = w.Gunnery.RoundsOf(t70, Ap), he = w.Gunnery.RoundsOf(t70, He);
            Assert.That(w.UntilShot(t70, 30 * Tps), Is.GreaterThan(0));
            Assert.That(w.Gunnery.LastShotOf(t70).Shell, Is.EqualTo(Ap));
            Assert.That(w.Gunnery.RoundsOf(t70, Ap), Is.EqualTo(ap - 1));

            // Changement demandé 10 ticks avant la fin du rechargement : le coup part 2 s après la demande.
            int reload = w.Gunnery.Rules.ReloadTicks(Vehicles().IndexOf(T70), false);
            int change = w.Gunnery.Rules.ShellChangeTicks;
            Assert.That(change, Is.GreaterThan(10));
            w.Run(reload - 10);
            Assert.That(w.Gunnery.ShotsFiredOf(t70), Is.EqualTo(1));
            Assert.That(w.Gunnery.ReloadTicksOf(t70), Is.EqualTo(10));
            w.Gunnery.SelectShell(t70, He);
            Assert.That(w.UntilShot(t70, 30 * Tps), Is.EqualTo(change), "explosif chargé en 2 s");
            Assert.That(w.Gunnery.LastShotOf(t70).Shell, Is.EqualTo(He));
            Assert.That(w.Gunnery.RoundsOf(t70, He), Is.EqualTo(he - 1));
            Assert.That(w.Gunnery.RoundsOf(t70, Ap), Is.EqualTo(ap - 1), "le perforant déchargé retourne au râtelier");
        }

        [Test]
        public void Elevation_HorsLimites_JamaisDeTir()
        {
            // Cible sur une butte à 50 m : 30 m plus haut, au-delà des +20° du Panzer IV.
            var high = new World(paint: m => Fill(m, 140, 90, 160, 110, 3000));
            int pz = high.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target = high.Add(Blitz, 150, 100, 0, 1);
            high.Gunnery.SetTarget(pz, target);
            high.Run(20 * Tps);
            Assert.That(high.Gunnery.ShotsFiredOf(pz), Is.Zero, "élévation au-delà du maximum");
            Assert.That(Deg(high.Gunnery.ElevationOf(pz)), Is.LessThanOrEqualTo(20 + 1e-6));

            // Tireur sur la butte, cible 30 m plus bas : au-delà des −8°.
            var low = new World(paint: m => Fill(m, 90, 90, 110, 110, 3000));
            int pz2 = low.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target2 = low.Add(Blitz, 150, 100, 0, 1);
            low.Gunnery.SetTarget(pz2, target2);
            low.Run(20 * Tps);
            Assert.That(low.Gunnery.ShotsFiredOf(pz2), Is.Zero, "dépression au-delà du minimum");
            Assert.That(Deg(low.Gunnery.ElevationOf(pz2)), Is.GreaterThanOrEqualTo(-8 - 1e-6));

            // Même cible à plat : tir.
            var flat = new World();
            int pz3 = flat.Add(PanzerIv, 100, 100, 0, 0, 100);
            flat.Gunnery.SetTarget(pz3, flat.Add(Blitz, 150, 100, 0, 1));
            flat.Run(20 * Tps);
            Assert.That(flat.Gunnery.ShotsFiredOf(pz3), Is.GreaterThan(0));
        }

        [Test]
        public void Affut_ArcLimite_CanonAntichar()
        {
            var w = new World();
            int gun = w.Add(M42, 100, 100, 0, 0, 100);
            int side = w.Add(PanzerIv, 100, 400, 0, 1);
            w.Gunnery.SelectShell(gun, He);
            w.Gunnery.SetTarget(gun, side);
            w.Run(20 * Tps);
            Assert.That(w.Gunnery.ShotsFiredOf(gun), Is.Zero, "cible à 90° : hors de l'arc de ±30°");
            Assert.That(Math.Abs(Deg(w.Gunnery.TurretYawOf(gun))), Is.LessThanOrEqualTo(30 + 1e-6));
            Assert.That(D(w.Gunnery.PoseOf(gun).TurretYaw), Is.Zero, "sans tourelle, la pose garde une tourelle droite");

            int ahead = w.Add(PanzerIv, 400, 100 + (300 * Math.Tan(20 * Math.PI / 180)), 180, 1);
            w.Gunnery.SetTarget(gun, ahead);
            Assert.That(w.UntilShot(gun, 20 * Tps), Is.GreaterThan(0), "cible à 20° : dans l'arc");
            Assert.That(Deg(w.Gunnery.TurretYawOf(gun)), Is.EqualTo(20).Within(1));
        }

        private static void Fill(TacticalMap map, int x0, int y0, int x1, int y1, int cm)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    map.SetHeight(x, y, cm);
                }
            }
        }

        [Test]
        public void Dispersion_CroissanteAvecLaDistance()
        {
            GunneryRules r = Rules();
            var muzzle = new FVec3((Fix)10, (Fix)10, (Fix)2);
            double Mean(int range, int training, out double max)
            {
                var rng = Pcg32.ForStream(3, "tir");
                var aim = new FVec3((Fix)(10 + range), (Fix)10, (Fix)2);
                double sum = 0;
                max = 0;
                for (int i = 0; i < 2000; i++)
                {
                    FVec3 end = VehicleGunnery.DispersedEnd(muzzle, aim, r.DispersionRadians(training), (Fix)300, rng);
                    // Point du tir à la distance de la cible.
                    double k = range / D(end.X - muzzle.X);
                    double dy = D(end.Y - muzzle.Y) * k, dz = D(end.Z - muzzle.Z) * k;
                    double miss = Math.Sqrt((dy * dy) + (dz * dz));
                    sum += miss;
                    max = Math.Max(max, miss);
                }
                return sum / 2000;
            }
            double near = Mean(200, 50, out double maxNear);
            double far = Mean(1000, 50, out double maxFar);
            TestContext.WriteLine($"écart moyen : {near:F3} m à 200 m, {far:F3} m à 1 000 m");
            Assert.That(far, Is.GreaterThan(near * 4.5).And.LessThan(near * 5.5), "écart proportionnel à la distance");
            double bound = D(r.DispersionRadians(50)) * Math.Sqrt(2) * 1.01;
            Assert.That(maxNear, Is.LessThanOrEqualTo(200 * bound));
            Assert.That(maxFar, Is.LessThanOrEqualTo(1000 * bound));
            Assert.That(Mean(1000, 100, out _), Is.LessThan(Mean(1000, 0, out _)), "le tireur adroit disperse moins");
        }

        [Test]
        public void Dispersion_MoinsDeCoupsAuButDeLoin()
        {
            static double HitRate(double range)
            {
                int hits = 0, shots = 0;
                for (ulong seed = 1; seed <= 4; seed++)
                {
                    var w = new World(seed);
                    int pz = w.Add(PanzerIv, 10, 100, 0, 0, 0);
                    int target = w.Add(PanzerIv, 10 + range, 100, 180, 1);
                    w.Gunnery.SelectShell(pz, He);
                    w.Gunnery.SetTarget(pz, target);
                    for (int s = 0; s < 10; s++)
                    {
                        w.UntilShot(pz, 30 * Tps);
                        shots++;
                        hits += w.Gunnery.LastShotOf(pz).Vehicle == target ? 1 : 0;
                    }
                }
                return hits / (double)shots;
            }
            double near = HitRate(150), far = HitRate(490);
            TestContext.WriteLine($"coups au but : {near:P0} à 150 m, {far:P0} à 490 m");
            Assert.That(near, Is.GreaterThan(far));
        }

        [Test]
        public void DeBoutEnBout_PanzerIvBatT70A500m()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var w = new World(seed);
                int pz = w.Add(PanzerIv, 0 + 6, 250, 0, 0, 50);
                int t70 = w.Add(T70, 506, 250, 180, 1, 50);
                w.Gunnery.SetTarget(pz, t70);
                w.Gunnery.SetTarget(t70, pz);
                var poses = new VehiclePose[2];
                for (int t = 0; t < 90 * Tps && w.Damage.ConditionOf(t70) == VehicleCondition.Crewed; t++)
                {
                    w.Step();
                    poses[0] = w.Movement.PoseOf(pz);
                    poses[1] = w.Movement.PoseOf(t70);
                    w.Damage.Step(poses, ReadOnlySpan<FVec2>.Empty, ReadOnlySpan<int>.Empty);
                }
                Assert.That(w.Damage.ConditionOf(t70), Is.Not.EqualTo(VehicleCondition.Crewed), $"graine {seed} : T-70 hors de combat");
                Assert.That(w.Damage.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed), $"graine {seed} : le 45 mm ne perce pas l'avant du Panzer IV");
                Assert.That(w.Gunnery.ShotsFiredOf(pz), Is.GreaterThan(0));
            }
        }

        [Test]
        public void Munitions_Epuisees_LeCanonSeTait()
        {
            var w = new World();
            int pz = w.Add(PanzerIv, 100, 100, 0, 0, 100);
            int target = w.Add(PanzerIv, 300, 100, 180, 1);
            w.Gunnery.SelectShell(pz, He);
            w.Gunnery.SetTarget(pz, target);
            w.Run(300 * Tps);
            Assert.That(w.Gunnery.RoundsOf(pz, He), Is.Zero, "43 explosifs tirés au plus");
            int shots = w.Gunnery.ShotsFiredOf(pz);
            Assert.That(shots, Is.EqualTo(43));
            w.Run(20 * Tps);
            Assert.That(w.Gunnery.ShotsFiredOf(pz), Is.EqualTo(shots), "plus d'explosif : le canon se tait");
        }

        private static World Battle()
        {
            var w = new World(11);
            for (int i = 0; i < 10; i++)
            {
                int a = w.Add(i % 2 == 0 ? PanzerIv : T70, 50, 30 + (i * 40), 0, 0, 30 + (i * 7));
                int b = w.Add(i % 3 == 0 ? M42 : T70, 450, 30 + (i * 40), 180, 1, 60);
                w.Gunnery.SetTarget(a, b);
                w.Gunnery.SetTarget(b, a);
                w.Movement.SetDestination(a, new FVec2((Fix)300, (Fix)(30 + (i * 40))));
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
            writer.Complete();
            Pcg32State move = a.MoveRng.Save(), fire = a.FireRng.Save();
            a.Run(20 * Tps);
            int shots = 0;
            for (int v = 0; v < a.Damage.Count; v++)
            {
                shots += a.Gunnery.ShotsFiredOf(v);
            }
            Assert.That(shots, Is.GreaterThan(10), "la bataille tire");

            World b = Battle();
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            b.Damage.Load(reader);
            b.Movement.Load(reader);
            b.Gunnery.Load(reader);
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
