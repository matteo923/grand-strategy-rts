// T-S5-05 : tests d'acceptation du mouvement des véhicules, écrits depuis la spécification du ticket et la roadmap (S5) :
// modèle cinématique avec limites d'accélération et de braquage (pas de moteur physique), vitesse selon le rapport
// puissance-masse et le terrain, consommation de carburant par kilomètre, risque d'embourbement en terrain boueux,
// écrasement des clôtures et petits obstacles. Critères du sprint repris ici : 40 véhicules en mouvement, tick sous 2 ms ;
// piège « véhicules qui tournent sur place à l'infini ». Simulation à 20 ticks par seconde.
using System;
using System.Diagnostics;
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
    public class VehicleMovementTests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string M42 = "vehicle.sov.m42_45mm";
        private const string Blitz = "vehicle.ger.opel_blitz";
        private const string HalfTrack = "vehicle.ger.sdkfz_251_1_c";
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
        private static DataRegistry<PropDefinition>? _props;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DataRegistry<VehicleGeometry> Geometries() => _geometries ??=
            VehicleGeometry.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", Vehicles());

        private static DataRegistry<PropDefinition> Props() => _props ??=
            PropDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "props", "props.json"), "props.json");

        private static string Replace(string text, string from, string to)
        {
            Assert.That(text, Does.Contain(from));
            return text.Replace(from, to);
        }

        private static MobilityRules Rules(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "vehicles", "mobility.json");
            return MobilityRules.Load(new StrictJsonReader(), edit == null ? text : edit(text), "mobility.json", Vehicles());
        }

        private static DamageRules DamageRules(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "vehicles", "damage.json");
            return Sim.Tactical.Vehicles.DamageRules.Load(new StrictJsonReader(), edit == null ? text : edit(text), "damage.json", Vehicles());
        }

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static FVec2 At(double x, double y) => new FVec2(F(x), F(y));

        private static double Kmh(double kmh) => kmh / 3.6;

        private sealed class World
        {
            public World(GroundType ground = GroundType.Grass, MobilityRules? rules = null, DamageRules? damage = null, int capacity = 48,
                Action<TacticalMap>? paint = null, Action<PropLayer>? place = null)
            {
                Map = new TacticalMap(512, 512);
                Map.Grounds.Fill(ground);
                paint?.Invoke(Map);
                PropLayer = new PropLayer(Props(), 64);
                place?.Invoke(PropLayer);
                Layers = new DerivedLayers(Map, PropLayer, null);
                Rules = rules ?? VehicleMovementTests.Rules();
                Damage = new VehicleDamage(Vehicles(), damage ?? DamageRules(), capacity);
                Movement = new VehicleMovement(Vehicles(), Geometries(), Rules, Damage, Map, Layers, PropLayer);
                Rng = Pcg32.ForStream(7, "mouvement");
            }

            public TacticalMap Map { get; }

            public PropLayer PropLayer { get; }

            public DerivedLayers Layers { get; }

            public MobilityRules Rules { get; }

            public VehicleDamage Damage { get; }

            public VehicleMovement Movement { get; }

            public Pcg32 Rng { get; set; }

            public int Add(string id, double x, double y, double yawDeg = 0)
            {
                int v = Damage.Add(Vehicles().IndexOf(id), 0);
                Movement.Place(v, At(x, y), F(yawDeg * Math.PI / 180));
                return v;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Movement.Step(Rng);
                }
            }

            /// <summary>Avance jusqu'à l'arrivée ; rend le nombre de ticks, ou -1 au-delà de <paramref name="max"/>.</summary>
            public int RunUntilArrived(int v, int max)
            {
                for (int t = 1; t <= max; t++)
                {
                    Movement.Step(Rng);
                    if (!Movement.HasDestination(v))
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
                PropLayer.WriteHash(h);
                return h.Digest();
            }
        }

        private static double Yaw(World w, int v) => D(w.Movement.YawOf(v));

        private static double AngleDiff(double a, double b)
        {
            double d = a - b;
            while (d > Math.PI)
            {
                d -= 2 * Math.PI;
            }
            while (d < -Math.PI)
            {
                d += 2 * Math.PI;
            }
            return d;
        }

        private static double Pw(string id) => D(Vehicles()[Vehicles().IndexOf(id)].EnginePowerHp) / D(Vehicles()[Vehicles().IndexOf(id)].MassTonnes);

        [Test]
        public void Donnees_ChargeesEtCoherentes()
        {
            MobilityRules r = Rules();
            DataRegistry<VehicleDefinition> v = Vehicles();
            for (int i = 0; i < v.Count; i++)
            {
                if (v[i].HasEngine)
                {
                    Assert.That(D(r.FuelCapacityLitres(i)), Is.GreaterThan(0), v.IdAt(i));
                    Assert.That(D(r.FuelLitresPerKm(i, offroad: true)), Is.GreaterThanOrEqualTo(D(r.FuelLitresPerKm(i, offroad: false))), v.IdAt(i));
                }
                else
                {
                    Assert.That(r.FuelCapacityLitres(i), Is.EqualTo(Fix.Zero), v.IdAt(i));
                }
            }
            Assert.That(r.GroundMultiplier(Mobility.Tracked, GroundType.Road), Is.EqualTo(Fix.One));
            Assert.That(r.GroundMultiplier(Mobility.Wheeled, GroundType.DeepWater), Is.EqualTo(Fix.Zero));
            Assert.That(r.IsBogGround(GroundType.Mud), Is.True);
            Assert.That(r.IsBogGround(GroundType.Grass), Is.False);
            Assert.That(r.IsOffroad(GroundType.Road), Is.False);
            Assert.That(r.IsOffroad(GroundType.Grass), Is.True);
            Assert.That(r.TurnRadius(Mobility.Tracked), Is.EqualTo(Fix.Zero), "un char pivote sur place");
            Assert.That(D(r.TurnRadius(Mobility.Wheeled)), Is.GreaterThan(0), "un camion a un rayon de braquage");
        }

        [Test]
        public void Donnees_Incoherentes_Refusees()
        {
            string blitzFuel = "{\"vehicle\": \"vehicle.ger.opel_blitz\", \"capacity_l\": 82, \"road_l_per_km\": 0.27, \"offroad_l_per_km\": 0.45}";
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, blitzFuel + ",", "")), "véhicule à moteur sans carburant");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, blitzFuel, blitzFuel + ", " + blitzFuel)), "véhicule cité deux fois");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"vehicle\": \"vehicle.ger.opel_blitz\"", "\"vehicle\": \"vehicle.ger.inconnu\"")), "véhicule inconnu");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, blitzFuel, blitzFuel + ", " + blitzFuel.Replace("vehicle.ger.opel_blitz", "vehicle.sov.m42_45mm"))), "pièce tractée");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"ground\": \"cobblestone\"", "\"ground\": \"road\"")), "sol cité deux fois");
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, "\"offroad_l_per_km\": 0.45", "\"offroad_l_per_km\": 0.1")), "tout terrain sous la route");
        }

        [Test]
        public void Acceleration_LimiteeParLeRapportPuissanceMasse()
        {
            MobilityRules r = Rules();
            var w = new World(GroundType.Road);
            int tank = w.Add(PanzerIv, 100.5, 100.5);
            int truck = w.Add(Blitz, 100.5, 150.5);
            w.Movement.SetDestination(tank, At(400, 100.5));
            w.Movement.SetDestination(truck, At(400, 150.5));
            w.Run(1);
            double expectedTank = Math.Min(D(r.AccelerationPerHpPerTonne) * Pw(PanzerIv), D(r.MaxAcceleration)) / Tps;
            double expectedTruck = Math.Min(D(r.AccelerationPerHpPerTonne) * Pw(Blitz), D(r.MaxAcceleration)) / Tps;
            Assert.That(D(w.Movement.SpeedOf(tank)), Is.EqualTo(expectedTank).Within(1e-6));
            Assert.That(D(w.Movement.SpeedOf(truck)), Is.EqualTo(expectedTruck).Within(1e-6));
            w.Run(Tps - 1);
            Assert.That(D(w.Movement.SpeedOf(tank)), Is.LessThan(D(w.Movement.SpeedOf(truck))), "le char, plus lourd par cheval, accélère moins");
            w.Run(28 * Tps);
            Assert.That(D(w.Movement.SpeedOf(tank)), Is.EqualTo(Kmh(40)).Within(1e-3), "vitesse sur route du char");
            Assert.That(D(w.Movement.SpeedOf(truck)), Is.LessThanOrEqualTo(Kmh(80) + 1e-6));
        }

        [Test]
        public void VitesseMax_SelonLeTerrainEtLeTrainDeRoulement()
        {
            double Top(GroundType ground, string id)
            {
                var w = new World(ground);
                int v = w.Add(id, 50.5, 100.5);
                w.Movement.SetDestination(v, At(500, 100.5));
                w.Run(40 * Tps);
                return D(w.Movement.SpeedOf(v));
            }
            MobilityRules r = Rules();
            Assert.That(Top(GroundType.Grass, PanzerIv), Is.EqualTo(Kmh(20)).Within(1e-3), "tout terrain");
            Assert.That(Top(GroundType.Mud, PanzerIv), Is.EqualTo(Kmh(20) * D(r.GroundMultiplier(Mobility.Tracked, GroundType.Mud))).Within(1e-3));
            Assert.That(Top(GroundType.Mud, Blitz) / Kmh(30), Is.LessThan(Top(GroundType.Mud, PanzerIv) / Kmh(20)), "les roues souffrent plus dans la boue");
            Assert.That(Top(GroundType.DeepWater, PanzerIv), Is.EqualTo(0), "eau profonde infranchissable");
        }

        [Test]
        public void Pente_RalentitSelonLeRapportPuissanceMasse()
        {
            double Ratio(string id)
            {
                double Top(int centimetresPerMetre)
                {
                    var w = new World(GroundType.Grass, paint: m =>
                    {
                        for (int y = 0; y < m.Height; y++)
                        {
                            for (int x = 0; x < m.Width; x++)
                            {
                                m.SetHeight(x, y, x * centimetresPerMetre);
                            }
                        }
                    });
                    int v = w.Add(id, 50.5, 100.5);
                    w.Movement.SetDestination(v, At(500, 100.5));
                    w.Run(40 * Tps);
                    return D(w.Movement.SpeedOf(v));
                }
                return Top(25) / Top(0);
            }
            double tank = Ratio(PanzerIv), truck = Ratio(Blitz);
            Assert.That(tank, Is.LessThan(1), "une pente de 25 % ralentit");
            Assert.That(tank, Is.LessThan(truck), "le rapport puissance-masse plus faible du char le ralentit davantage");
        }

        [Test]
        public void Braquage_UnCharPivoteSurPlaceALaVitesseDeRotation()
        {
            MobilityRules r = Rules();
            var w = new World();
            int v = w.Add(T70, 100.5, 100.5, yawDeg: 0);
            w.Movement.SetDestination(v, At(60.5, 100.5));
            double perTick = D(r.TurnRate(Mobility.Tracked)) / Tps;
            double before = Yaw(w, v);
            for (int t = 0; t < 10; t++)
            {
                w.Run(1);
                Assert.That(D(w.Movement.SpeedOf(v)), Is.EqualTo(0), "à l'arrêt tant que le cap est loin");
                Assert.That(Math.Abs(AngleDiff(Yaw(w, v), before)), Is.EqualTo(perTick).Within(1e-6));
                before = Yaw(w, v);
            }
            Assert.That(D(w.Movement.PositionOf(v).X), Is.EqualTo(100.5).Within(1e-9));
            Assert.That(w.RunUntilArrived(v, 60 * Tps), Is.GreaterThan(0));
        }

        [Test]
        public void Braquage_UnCamionNeTournePasALArretEtRespecteSonRayon()
        {
            MobilityRules r = Rules();
            double radius = D(r.TurnRadius(Mobility.Wheeled));
            var w = new World();
            int v = w.Add(Blitz, 200.5, 200.5, yawDeg: 0);
            w.Movement.SetDestination(v, At(170.5, 200.5));
            double yaw = Yaw(w, v);
            for (int t = 0; t < 120 * Tps && w.Movement.HasDestination(v); t++)
            {
                double speedBefore = D(w.Movement.SpeedOf(v));
                w.Run(1);
                double turn = Math.Abs(AngleDiff(Yaw(w, v), yaw));
                double speed = Math.Max(speedBefore, D(w.Movement.SpeedOf(v)));
                Assert.That(turn, Is.LessThanOrEqualTo((speed / radius / Tps) + 1e-6), $"tick {t} : virage plus serré que le rayon");
                Assert.That(turn, Is.LessThanOrEqualTo((D(r.TurnRate(Mobility.Wheeled)) / Tps) + 1e-6));
                yaw = Yaw(w, v);
            }
            Assert.That(w.Movement.HasDestination(v), Is.False, "arrivé derrière lui");
        }

        [Test]
        public void JamaisDeRotationInfinie_ToutesLesDestinationsSontAtteintes()
        {
            foreach (string id in new[] { T70, Blitz, HalfTrack, M42 })
            {
                var w = new World(capacity: 4);
                int v = w.Add(id, 256.5, 256.5);
                var pick = Pcg32.ForStream(11, "ia");
                double slowest = D(Vehicles()[Vehicles().IndexOf(id)].OffroadSpeedKmh) / 3.6;
                for (int k = 0; k < 40; k++)
                {
                    FVec2 here = w.Movement.PositionOf(v);
                    // Une destination sur deux toute proche (2 à 10 m), souvent dans le cercle de braquage.
                    double range = k % 2 == 0 ? 2 + (pick.NextInt(0, 800) / 100.0) : 20 + pick.NextInt(0, 60);
                    double angle = pick.NextInt(0, 360) * Math.PI / 180;
                    double x = Math.Clamp(D(here.X) + (range * Math.Cos(angle)), 20, 490);
                    double y = Math.Clamp(D(here.Y) + (range * Math.Sin(angle)), 20, 490);
                    w.Movement.SetDestination(v, At(x, y));
                    int bound = (int)(((range / slowest) + 40) * Tps);
                    Assert.That(w.RunUntilArrived(v, bound), Is.GreaterThan(0), $"{id}, destination {k} à {range:F1} m");
                }
                w.Run(20 * Tps);
                Assert.That(w.Movement.SpeedOf(v), Is.EqualTo(Fix.Zero), $"{id} arrêté une fois arrivé");
                double yaw = Yaw(w, v);
                w.Run(Tps);
                Assert.That(Yaw(w, v), Is.EqualTo(yaw), $"{id} ne tourne plus une fois arrivé");
            }
        }

        [Test]
        public void Carburant_ConsommeParKilometreSelonLeTerrain()
        {
            MobilityRules r = Rules();
            int type = Vehicles().IndexOf(Blitz);
            foreach (GroundType ground in new[] { GroundType.Road, GroundType.Grass })
            {
                var w = new World(ground);
                int v = w.Add(Blitz, 10.5, 100.5);
                Fix full = w.Movement.FuelOf(v);
                Assert.That(full, Is.EqualTo(r.FuelCapacityLitres(type)), "plein au départ");
                w.Movement.SetDestination(v, At(500, 100.5));
                for (int t = 0; t < 600 * Tps && D(w.Movement.PositionOf(v).X) < 410.5; t++)
                {
                    w.Run(1);
                }
                double km = (D(w.Movement.PositionOf(v).X) - 10.5) / 1000;
                double used = D(full) - D(w.Movement.FuelOf(v));
                double rate = D(r.FuelLitresPerKm(type, offroad: ground != GroundType.Road));
                Assert.That(used, Is.EqualTo(km * rate).Within(km * rate * 1e-3), ground.ToString());
            }
        }

        [Test]
        public void Carburant_ReservoirVide_LeVehiculeSArrete()
        {
            var w = new World(GroundType.Road);
            int v = w.Add(Blitz, 10.5, 100.5);
            w.Movement.SetFuel(v, F(0.01));
            w.Movement.SetDestination(v, At(500, 100.5));
            w.Run(120 * Tps);
            Assert.That(w.Movement.IsOutOfFuel(v), Is.True);
            Assert.That(w.Movement.SpeedOf(v), Is.EqualTo(Fix.Zero));
            Assert.That(D(w.Movement.PositionOf(v).X), Is.LessThan(10.5 + 0.01 / 0.27 * 1000 + 50), "quelques dizaines de mètres au plus");
            FVec2 stopped = w.Movement.PositionOf(v);
            w.Run(Tps);
            Assert.That(w.Movement.PositionOf(v), Is.EqualTo(stopped));
        }

        [Test]
        public void Embourbement_FrequenceSelonLaDistanceEnBoue_JamaisSurHerbe()
        {
            MobilityRules r = Rules();
            const int Runs = 300;
            const double Metres = 60;
            int Bogged(GroundType ground)
            {
                int count = 0;
                for (int s = 0; s < Runs; s++)
                {
                    var w = new World(ground) { Rng = Pcg32.ForStream((ulong)s, "mouvement") };
                    int v = w.Add(Blitz, 20.5, 100.5);
                    w.Movement.SetDestination(v, At(20.5 + Metres, 100.5));
                    for (int t = 0; t < 200 * Tps && w.Movement.HasDestination(v); t++)
                    {
                        w.Run(1);
                        if (w.Movement.IsBogged(v))
                        {
                            count++;
                            break;
                        }
                    }
                }
                return count;
            }
            Assert.That(Bogged(GroundType.Grass), Is.Zero);
            double p = D(r.BogChancePer100M(Mobility.Wheeled));
            double expected = 1 - Math.Exp(-p * Metres / 100);
            double observed = Bogged(GroundType.Mud) / (double)Runs;
            Assert.That(observed, Is.EqualTo(expected).Within(4 * Math.Sqrt(expected * (1 - expected) / Runs)), $"attendu {expected:F3}");
        }

        [Test]
        public void Embourbement_ImmobiliseLaDureePrevuePuisRepart()
        {
            MobilityRules r = Rules(t => Replace(t, "\"bog_chance_per_100m\": 0.15", "\"bog_chance_per_100m\": 1"));
            var w = new World(GroundType.Mud, rules: r);
            int v = w.Add(Blitz, 20.5, 100.5);
            w.Movement.SetDestination(v, At(400, 100.5));
            int t = 0;
            while (!w.Movement.IsBogged(v) && t++ < 600 * Tps)
            {
                w.Run(1);
            }
            Assert.That(w.Movement.IsBogged(v), Is.True);
            Assert.That(w.Movement.SpeedOf(v), Is.EqualTo(Fix.Zero));
            FVec2 stuck = w.Movement.PositionOf(v);
            w.Run(r.BogStuckTicks - 1);
            Assert.That(w.Movement.IsBogged(v), Is.True);
            Assert.That(w.Movement.PositionOf(v), Is.EqualTo(stuck));
            w.Run(1);
            Assert.That(w.Movement.IsBogged(v), Is.False);
            w.Run(Tps);
            Assert.That(D(w.Movement.PositionOf(v).X), Is.GreaterThan(D(stuck.X)), "repart");
        }

        private static World Obstacle(string prop, string vehicle, MobilityRules? rules = null)
        {
            var w = new World(rules: rules, place: p => p.Add(Props().IndexOf(prop), At(130.5, 100.5), Fix.Zero));
            int v = w.Add(vehicle, 110.5, 100.5);
            w.Movement.SetDestination(v, At(160.5, 100.5));
            w.RunUntilArrived(v, 60 * Tps);
            return w;
        }

        [Test]
        public void Ecrasement_UnCharEcraseUneClotureEtPasse()
        {
            World w = Obstacle("prop.wooden_fence", T70);
            Assert.That(w.PropLayer.IsDestroyed(0), Is.True, "clôture écrasée");
            Assert.That(w.Movement.HasDestination(0), Is.False, "arrivé de l'autre côté");
            Assert.That(w.Layers.BlockersAt(130, 100) & BlockerFlags.Movement, Is.EqualTo(BlockerFlags.None), "calques dérivés recalculés");
        }

        [Test]
        public void Ecrasement_UnMurDePierreArreteLeChar()
        {
            World w = Obstacle("prop.stone_wall_low", T70);
            Assert.That(w.PropLayer.IsDestroyed(0), Is.False);
            Assert.That(w.Movement.HasDestination(0), Is.True);
            Assert.That(D(w.Movement.PositionOf(0).X), Is.LessThan(130), "arrêté devant le mur");
            Assert.That(w.Movement.BlockedTicksOf(0), Is.GreaterThan(0));
            Assert.That(w.Movement.SpeedOf(0), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void Ecrasement_TropLegerPourEcraser_Arrete()
        {
            World w = Obstacle("prop.wooden_fence", T70, Rules(t => Replace(t, "\"min_mass_t\": 3", "\"min_mass_t\": 10")));
            Assert.That(w.PropLayer.IsDestroyed(0), Is.False, "9,2 t sous le seuil de 10 t");
            Assert.That(D(w.Movement.PositionOf(0).X), Is.LessThan(130));
        }

        [Test]
        public void Immobilise_ChenillesDetruites_NeBougePlus()
        {
            DamageRules wreck = DamageRules(t => Replace(t, "\"hit_damage\": {\"min\": 40, \"max\": 100}", "\"hit_damage\": {\"min\": 1000, \"max\": 1000}"));
            var w = new World(damage: wreck);
            int v = w.Add(PanzerIv, 100.5, 100.5);
            var shot = new ShotResult(ShotOutcome.Penetrated, (Fix)500, Fix.One, (Fix)80, Fix.One, (Fix)30, (Fix)2, 1, 0);
            w.Damage.ApplyShot(v, shot, new[] { 5 }, Array.Empty<int>(), Pcg32.ForStream(1, "tir"));
            Assert.That(w.Damage.IsImmobilized(v), Is.True, "chenilles (rang 5) détruites");
            w.Movement.SetDestination(v, At(200, 100.5));
            w.Run(10 * Tps);
            Assert.That(w.Movement.PositionOf(v), Is.EqualTo(At(100.5, 100.5)));
            Assert.That(w.Movement.SpeedOf(v), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void PieceTractee_PousseeABras_LentementSansCarburant()
        {
            var w = new World(GroundType.Road);
            int gun = w.Add(M42, 100.5, 100.5);
            w.Movement.SetDestination(gun, At(200, 100.5));
            w.Run(30 * Tps);
            Assert.That(D(w.Movement.SpeedOf(gun)), Is.EqualTo(Kmh(4)).Within(1e-3), "vitesse à bras sur route");
            Assert.That(w.Movement.FuelOf(gun), Is.EqualTo(Fix.Zero));
            Assert.That(w.Movement.IsOutOfFuel(gun), Is.False, "pas de carburant à manquer");
        }

        [Test]
        public void Remorquage_LaPieceSuitAuBoutDeLaBarre_EtAlourditLeTracteur()
        {
            MobilityRules r = Rules();
            double Speed1s(bool towing, out World world, out int truck, out int gun)
            {
                var w = new World(GroundType.Road);
                truck = w.Add(HalfTrack, 100.5, 100.5);
                gun = w.Add(M42, 95.0, 100.5);
                if (towing)
                {
                    Assert.That(w.Damage.Hitch(truck, gun, w.Movement.PoseOf(truck), w.Movement.PoseOf(gun)), Is.True);
                }
                w.Movement.SetDestination(truck, At(400, 100.5));
                w.Run(Tps);
                world = w;
                return D(w.Movement.SpeedOf(truck));
            }
            double alone = Speed1s(false, out _, out _, out _);
            double towing = Speed1s(true, out World tw, out int t, out int g);
            Assert.That(towing, Is.LessThan(alone), "masse remorquée comprise dans le rapport puissance-masse");
            tw.Run(30 * Tps);
            double truckHalf = D(Geometries()[Geometries().IndexOf("geometry.ger.sdkfz_251_1_c")].HullSize.X) / 2;
            double gunHalf = D(Geometries()[Geometries().IndexOf("geometry.sov.m42_45mm")].HullSize.X) / 2;
            FVec2 tp = tw.Movement.PositionOf(t), gp = tw.Movement.PositionOf(g);
            double hitchX = D(tp.X) - truckHalf;
            double gap = Math.Sqrt(Math.Pow(hitchX - D(gp.X), 2) + Math.Pow(D(tp.Y) - D(gp.Y), 2));
            Assert.That(gap, Is.EqualTo(gunHalf + D(r.TowBarMetres)).Within(1e-3), "au bout de la barre");
            Assert.That(D(gp.X), Is.GreaterThan(150), "la pièce a suivi");
            Assert.That(Math.Abs(AngleDiff(Yaw(tw, g), 0)), Is.LessThan(0.01), "alignée derrière le tracteur");
        }

        private static World Moving40()
        {
            var w = new World(capacity: 40, paint: m =>
            {
                for (int y = 0; y < 512; y++)
                {
                    for (int x = 200; x < 260; x++)
                    {
                        m.SetGround(x, y, GroundType.Mud);
                    }
                }
            });
            string[] ids = { PanzerIv, T70, Blitz, HalfTrack, "vehicle.ger.sdkfz_222" };
            for (int i = 0; i < 40; i++)
            {
                int v = w.Add(ids[i % ids.Length], 30.5 + ((i % 4) * 8), 20.5 + (i * 12), yawDeg: (i * 37) % 360);
                w.Movement.SetDestination(v, At(480.5, 500.5 - (i * 12)));
            }
            return w;
        }

        [Test]
        public void Step_40VehiculesEnMouvement_SousDeuxMillisecondesParTick()
        {
            World w = Moving40();
            w.Run(Tps);
            var watch = Stopwatch.StartNew();
            w.Run(400);
            watch.Stop();
            double msPerTick = watch.Elapsed.TotalMilliseconds / 400;
            TestContext.WriteLine($"40 véhicules : {msPerTick:F3} ms par tick");
            Assert.That(msPerTick, Is.LessThan(2.0));
        }

        [Test]
        public void Step_ZeroAllocationParTick()
        {
            World w = Moving40();
            w.Run(Tps);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(200);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Snapshot_RepriseIdentique_EtDeterministe()
        {
            World a = Moving40();
            a.Run(150);
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            a.Damage.Save(writer);
            a.Movement.Save(writer);
            writer.Complete();
            Pcg32State rng = a.Rng.Save();
            a.Run(300);

            World b = Moving40();
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            b.Damage.Load(reader);
            b.Movement.Load(reader);
            reader.ReadEnd();
            b.Rng.Restore(rng);
            b.Run(300);
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()), "reprise depuis le snapshot");

            World c = Moving40();
            c.Run(450);
            Assert.That(c.Hash(), Is.EqualTo(a.Hash()), "même graine, même hash");
        }
    }
}
