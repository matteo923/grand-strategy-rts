// Clôture du sprint S5 : tests d'acceptation du sprint écrits depuis la spécification (roadmap, ch. 6, S5), en complément des
// tests des tickets (golden de BallisticsTests, tir de flanc, VehicleDuelBenchTests, VehicleMovementTests).
// « Les cas de référence de pénétration donnent exactement les résultats attendus. Un char moyen à canon long bat un char léger
//   à 500 m dans au moins 90 % des duels. Un tir de flanc perce à chaque fois que P(d) dépasse l'épaisseur effective.
//   40 véhicules en mouvement : tick sous 2 ms. »
// Objectif : « Un char moyen affronte un char léger et un canon antichar ; chaque tir est résolu par face de blindage, angle,
//   distance et type d'obus, avec un modèle de dégâts par composants et par membre d'équipage. »
// Ici : l'objectif de bout en bout (un Panzer IV contre un T-70 et un M-42, toute la chaîne IA, mouvement, tir, dégâts), le tick
// de 40 véhicules avec toute la chaîne (le test de T-S5-05 ne mesure que le mouvement) et le tir de flanc à la lettre, au tirage
// nominal U = 1 (lecture de T-S5-03 : « dès que P(d) × U_min dépasse T_eff × K », dans BallisticsTests).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class SprintS5Tests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string M42 = "vehicle.sov.m42_45mm";
        private const int Tps = SoldierMovement.TicksPerSecond;

        private static string Data(params string[] parts) => NavigationTests.RepoFile(parts);

        private static DataRegistry<VehicleDefinition>? _vehicles;
        private static DataRegistry<VehicleGeometry>? _geometries;
        private static DataRegistry<ShellDefinition>? _shells;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), Data("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DataRegistry<VehicleGeometry> Geometries() => _geometries ??=
            VehicleGeometry.Load(new StrictJsonReader(), Data("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", Vehicles());

        private static DataRegistry<ShellDefinition> Shells() => _shells ??=
            ShellDefinition.Load(new StrictJsonReader(), Data("data", "base", "weapons", "shells.json"), "shells.json");

        private static BallisticsRules Ballistics() =>
            BallisticsRules.Load(new StrictJsonReader(), Data("data", "base", "vehicles", "ballistics.json"), "ballistics.json");

        private static VehicleGeometry GeometryOf(string vehicleId)
        {
            DataRegistry<VehicleGeometry> g = Geometries();
            for (int i = 0; i < g.Count; i++)
            {
                if (g[i].VehicleId == vehicleId)
                {
                    return g[i];
                }
            }
            throw new AssertionException("géométrie absente : " + vehicleId);
        }

        /// <summary>Toute la chaîne des véhicules, dans l'ordre de <see cref="VehicleDuel"/> : IA, mouvement, tir, dégâts.</summary>
        private sealed class Battlefield
        {
            private readonly Pcg32 _moveRng;
            private readonly Pcg32 _fireRng;
            private readonly VehiclePose[] _poses;

            public Battlefield(int capacity, ulong seed, int size = 512)
            {
                Map = new TacticalMap(size, size);
                Map.Grounds.Fill(GroundType.Grass);
                var layers = new DerivedLayers(Map, null, null);
                DataRegistry<VehicleDefinition> v = Vehicles();
                var reader = new StrictJsonReader();
                Rules = Ballistics();
                var mobility = MobilityRules.Load(reader, Data("data", "base", "vehicles", "mobility.json"), "mobility.json", v);
                Damage = new VehicleDamage(v, DamageRules.Load(reader, Data("data", "base", "vehicles", "damage.json"), "damage.json", v), capacity);
                Movement = new VehicleMovement(v, Geometries(), mobility, Damage, Map, layers, null);
                Fix radius = Fix.Zero;
                for (int g = 0; g < Geometries().Count; g++)
                {
                    radius = Fix.Max(radius, Geometries()[g].BoundingRadius);
                }
                Gunnery = new VehicleGunnery(v, Geometries(), Shells(), Rules,
                    GunneryRules.Load(reader, Data("data", "base", "vehicles", "gunnery.json"), "gunnery.json", v),
                    Damage, Movement, new VehicleGrid(capacity, (size / 16) + 1, (size / 16) + 1, (Fix)16, radius));
                AI = new VehicleAI(v, Shells(), Rules, VehicleAIRules.Load(reader, Data("data", "base", "vehicles", "vehicle_ai.json"), "vehicle_ai.json"),
                    mobility, Damage, Movement, Gunnery, Map, layers);
                _moveRng = Pcg32.ForStream(seed, "mouvement");
                _fireRng = Pcg32.ForStream(seed, "tir");
                _poses = new VehiclePose[capacity];
            }

            public TacticalMap Map { get; }

            public BallisticsRules Rules { get; }

            public VehicleDamage Damage { get; }

            public VehicleMovement Movement { get; }

            public VehicleGunnery Gunnery { get; }

            public VehicleAI AI { get; }

            public int Add(string id, int side, int x, int y, int yawDeg, int training)
            {
                int v = Damage.Add(Vehicles().IndexOf(id), side);
                Movement.Place(v, new FVec2((Fix)x, (Fix)y), (Fix)yawDeg * Fix.Pi / (Fix)180);
                if (training >= 0)
                {
                    Gunnery.Arm(v, training);
                }
                return v;
            }

            public void Step()
            {
                AI.Step();
                Movement.Step(_moveRng);
                Gunnery.Step(_fireRng);
                for (int v = 0; v < Damage.Count; v++)
                {
                    _poses[v] = Movement.PoseOf(v);
                }
                Damage.Step(_poses.AsSpan(0, Damage.Count), ReadOnlySpan<FVec2>.Empty, ReadOnlySpan<int>.Empty);
            }

            public bool SideCanFire(int side)
            {
                for (int v = 0; v < Damage.Count; v++)
                {
                    if (Damage.SideOf(v) == side && Damage.CanFireMainGun(v))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        // ---- Objectif : char moyen contre char léger et canon antichar ----

        [Test]
        public void Objectif_CharMoyenContreCharLegerEtCanonAntichar_ChaqueTirResoluParFaceAngleDistanceObus()
        {
            int faces = 0, consistent = 0, checkedShots = 0, penetrated = 0, stopped = 0, winsPz = 0;
            int componentsLost = 0, crewLost = 0;
            var sides = new HashSet<string>();
            var shellsFired = new HashSet<string>();
            const int games = 6;
            for (ulong seed = 0; seed < games; seed++)
            {
                var b = new Battlefield(3, seed, 1024);
                int pz = b.Add(PanzerIv, 0, 262, 512, 0, 50);
                int t70 = b.Add(T70, 1, 762, 482, 180, 50);
                int m42 = b.Add(M42, 1, 762, 542, 180, 50);
                var fullHp = new int[3][];
                foreach (int v in new[] { pz, t70, m42 })
                {
                    int count = Vehicles()[b.Damage.TypeOf(v)].Components.Count;
                    fullHp[v] = Enumerable.Range(0, count).Select(c => b.Damage.ComponentHitPointsOf(v, c)).ToArray();
                }
                var shots = new int[3];
                int tick = 0;
                for (; tick < 300 * Tps && b.SideCanFire(0) && b.SideCanFire(1); tick++)
                {
                    b.Step();
                    for (int v = 0; v < 3; v++)
                    {
                        if (b.Gunnery.ShotsFiredOf(v) == shots[v])
                        {
                            continue;
                        }
                        shots[v] = b.Gunnery.ShotsFiredOf(v);
                        GunShot shot = b.Gunnery.LastShotOf(v);
                        string shellId = GunneryRules.MainGun(Vehicles()[b.Damage.TypeOf(v)]).AmmoShell(shot.Shell);
                        ShellDefinition shell = Shells()[Shells().IndexOf(shellId)];
                        shellsFired.Add(shell.Id);
                        if (shot.Vehicle < 0)
                        {
                            continue;
                        }
                        Assert.That(b.Damage.SideOf(shot.Vehicle), Is.Not.EqualTo(b.Damage.SideOf(v)), "jamais de tir sur un ami");
                        // Face, angle et distance recalculés depuis le tracé : la jauge pure (T-S5-09) dit 1 ou 0 → issue imposée.
                        VehicleDefinition def = Vehicles()[b.Damage.TypeOf(shot.Vehicle)];
                        FVec3 dir = (shot.To - shot.From).Normalized();
                        if (!VehicleHitTest.Raycast(def, GeometryOf(def.Id), b.Gunnery.PoseOf(shot.Vehicle), shot.From, shot.To + dir, out ArmorHit hit)
                            || (hit.Point - shot.To).LengthSquared > Fix.FromRatio(1, 10000))
                        {
                            continue; // tourelle de la cible tournée après le coup, dans le même tick : face non recalculable.
                        }
                        faces++;
                        sides.Add($"{hit.Part}.{hit.Side}");
                        Fix chance = Sim.Tactical.Vehicles.Ballistics.EstimatePenetrationChance(shell, shot.From, hit, b.Rules);
                        bool pierced = shot.Outcome == ShotOutcome.Penetrated;
                        penetrated += pierced ? 1 : 0;
                        stopped += pierced ? 0 : 1;
                        if (chance == Fix.One || chance == Fix.Zero)
                        {
                            checkedShots++;
                            consistent += pierced == (chance == Fix.One) ? 1 : 0;
                        }
                    }
                }
                Assert.That(tick, Is.LessThan(300 * Tps), $"graine {seed} : la bataille se termine");
                winsPz += b.SideCanFire(0) ? 1 : 0;
                foreach (int v in new[] { pz, t70, m42 })
                {
                    VehicleDefinition def = Vehicles()[b.Damage.TypeOf(v)];
                    for (int c = 0; c < def.Components.Count; c++)
                    {
                        componentsLost += b.Damage.ComponentHitPointsOf(v, c) < fullHp[v][c] ? 1 : 0;
                    }
                    for (int s = 0; s < def.Crew.Count; s++)
                    {
                        CrewStatus st = b.Damage.CrewStatusOf(v, s);
                        crewLost += st == CrewStatus.Wounded || st == CrewStatus.Dead ? 1 : 0;
                    }
                }
            }
            TestContext.Progress.WriteLine($"S5 objectif : {games} batailles Panzer IV contre T-70 + M-42, Panzer IV debout {winsPz} fois ; "
                + $"{faces} coups au but recalculés ({penetrated} percés, {stopped} arrêtés ou ricochets) sur les faces {string.Join(", ", sides.OrderBy(s => s))} ; "
                + $"obus {string.Join(", ", shellsFired.OrderBy(s => s))} ; issue imposée par la jauge respectée {consistent}/{checkedShots} ; "
                + $"{componentsLost} composants endommagés, {crewLost} équipiers blessés ou tués");
            Assert.That(checkedShots, Is.GreaterThan(0));
            Assert.That(consistent, Is.EqualTo(checkedShots), "issue = face, angle, distance et obus quand le tirage U n'y peut rien");
            Assert.That(penetrated, Is.GreaterThan(0), "des faces percées");
            Assert.That(stopped, Is.GreaterThan(0), "des faces qui tiennent");
            Assert.That(sides.Count, Is.GreaterThanOrEqualTo(2), "plusieurs faces touchées");
            Assert.That(componentsLost, Is.GreaterThan(0), "dégâts par composant");
            Assert.That(crewLost, Is.GreaterThan(0), "pertes par membre d'équipage");
        }

        // ---- Critère 3, à la lettre au tirage nominal ----

        [Test]
        public void Sprint_TirDeFlanc_AuTirageNominal_PerceSiEtSeulementSiPdDepasseTeff()
        {
            BallisticsRules rules = Ballistics();
            int pierced = 0, held = 0;
            foreach (string vehicleId in new[] { T70, PanzerIv })
            {
                VehicleDefinition v = Vehicles()[Vehicles().IndexOf(vehicleId)];
                ArmorFace face = v.Armor(VehiclePart.Hull, ArmorSide.Side);
                for (int s = 0; s < Shells().Count; s++)
                {
                    ShellDefinition shell = Shells()[s];
                    for (int range = 100; range <= 2000; range += 50)
                    {
                        for (int deg = 0; deg <= 60; deg += 5)
                        {
                            Fix cos = Sim.Tactical.Vehicles.Ballistics.CosOfDegrees((Fix)deg + face.SlopeDeg);
                            ShotResult r = Sim.Tactical.Vehicles.Ballistics.Penetrate(shell, (Fix)range, cos, face, rules, Fix.One);
                            Fix resisted = r.EffectiveThicknessMm * rules.MaterialFactor(face.Material);
                            if (r.Outcome == ShotOutcome.Ricochet || r.PenetrationMm == resisted)
                            {
                                continue;
                            }
                            bool exceeds = r.PenetrationMm > resisted;
                            Assert.That(r.Outcome == ShotOutcome.Penetrated, Is.EqualTo(exceeds),
                                $"{shell.Id} contre le flanc du {vehicleId} à {range} m, {deg}° : P(d) {r.PenetrationMm} mm, T_eff × K {resisted} mm");
                            Fix chance = Sim.Tactical.Vehicles.Ballistics.EstimatePenetrationChance(shell, (Fix)range, cos, face, rules);
                            if (r.PenetrationMm * rules.RollMin > resisted)
                            {
                                Assert.That(chance, Is.EqualTo(Fix.One), "P(d) × U_min > T_eff × K : percée certaine");
                            }
                            pierced += exceeds ? 1 : 0;
                            held += exceeds ? 0 : 1;
                        }
                    }
                }
            }
            TestContext.Progress.WriteLine($"S5 critère 3 (U = 1) : {pierced} tirs de flanc où P(d) > T_eff × K, tous percés ; {held} en deçà, aucun percé");
            Assert.That(pierced, Is.GreaterThan(0));
            Assert.That(held, Is.GreaterThan(0));
        }

        // ---- Critère 4 : 40 véhicules, toute la chaîne ----

        private static Battlefield Forty()
        {
            var b = new Battlefield(40, 3);
            string[] blue = { PanzerIv, PanzerIv, "vehicle.ger.sdkfz_222", "vehicle.ger.sdkfz_251_1_c", "vehicle.ger.opel_blitz" };
            string[] red = { T70, T70, M42, T70, M42 };
            for (int i = 0; i < 20; i++)
            {
                string id = blue[i % blue.Length];
                int a = b.Add(id, 0, 30, 20 + (i * 24), 0, i % blue.Length < 3 ? 50 : -1);
                int d = b.Add(red[i % red.Length], 1, 480, 20 + (i * 24), 180, 50);
                b.AI.MoveTo(a, new FVec2((Fix)380, (Fix)(500 - (i * 24))));
                if (Vehicles()[b.Damage.TypeOf(d)].HasEngine)
                {
                    b.AI.MoveTo(d, new FVec2((Fix)130, (Fix)(20 + (i * 24))));
                }
            }
            return b;
        }

        [Test]
        public void Sprint_40VehiculesEnMouvement_ToutesLaChaine_TickSousDeuxMillisecondes()
        {
            Battlefield b = Forty();
            for (int t = 0; t < Tps; t++)
            {
                b.Step();
            }
            const int ticks = 400;
            var each = new double[ticks];
            var watch = new Stopwatch();
            long movingTicks = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < ticks; t++)
            {
                watch.Restart();
                b.Step();
                each[t] = watch.Elapsed.TotalMilliseconds;
                for (int v = 0; v < 40; v++)
                {
                    movingTicks += b.Movement.SpeedOf(v) != Fix.Zero ? 1 : 0;
                }
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            int shots = 0;
            for (int v = 0; v < 40; v++)
            {
                shots += b.Gunnery.ShotsFiredOf(v);
            }
            double mean = each.Average();
            double p99 = each.OrderBy(x => x).ElementAt(ticks * 99 / 100);
            // Le budget vaut pour la configuration livrée (Release, comme SprintS3Tests) : tools/check compile en Debug, où la
            // mesure est seulement affichée (runner CI lent) ; tools/test-sprint-s5.sh lance ce test en Release.
            bool optimized = !(typeof(VehicleMovement).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled ?? false);
            string config = optimized ? "Release" : "Debug";
            TestContext.Progress.WriteLine($"S5 critère 4 ({config}) : 40 véhicules, IA + mouvement + tir + dégâts : {mean:F3} ms par tick en moyenne, "
                + $"99e centile {p99:F3} ms, pire {each.Max():F3} ms ; {movingTicks / (double)ticks:F1} véhicules en mouvement en moyenne, {shots} coups tirés");
            Assert.That(allocated, Is.Zero, "aucune allocation par tick");
            Assert.That(movingTicks, Is.GreaterThanOrEqualTo(20L * ticks), "au moins 20 véhicules en mouvement en moyenne");
            Assert.That(shots, Is.GreaterThan(0), "les canons tirent pendant la mesure");
            if (optimized)
            {
                Assert.That(mean, Is.LessThan(2.0), "tick moyen sous 2 ms (Release)");
            }
        }
    }
}
