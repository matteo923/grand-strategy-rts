// T-S4-07 : tests d'acceptation des grenades, mitrailleuses et tireurs d'élite, écrits depuis la roadmap (S4) avant le code :
// « Jet en arc à portée de 25 m ; mitrailleuse qui doit se déployer en 2 s ; tireur d'élite à temps de visée long et bonus de
// camouflage. » Explosion de grenade : suppression supp × (1 − d / rayon), moral « explosion proche − 2 » (formules du sprint).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class SpecialWeaponsTests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const string Mg = "weapon.ger.mg34";
        private const string Sniper = "weapon.sov.mosin_pu";
        private const string Grenade = "weapon.ger.stielhandgranate_24";

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static WeaponDefinition Weapon(string id)
        {
            DataRegistry<WeaponDefinition> w = FireControlTests.Weapons();
            return w[w.IndexOf(id)];
        }

        private static string WeaponsText => NavigationTests.RepoFile("data", "base", "weapons", "weapons.json");

        [Test]
        public void Data_MatchRoadmap()
        {
            WeaponDefinition g = Weapon(Grenade);
            Assert.That(g.ThrowRange, Is.EqualTo((Fix)25), "jet à 25 m");
            Assert.That(g.BlastRadius, Is.GreaterThan(Fix.Zero).And.LessThan(g.ThrowRange));
            Assert.That(g.FlightTicks, Is.GreaterThan(0));
            foreach (string mg in new[] { Mg, "weapon.gbr.bren", "weapon.sov.maxim_1910" })
            {
                Assert.That(Weapon(mg).DeployTicks, Is.EqualTo(2 * 20), $"{mg} : mise en batterie en 2 s");
            }
            WeaponDefinition s = Weapon(Sniper);
            Assert.That(s.AimFactor, Is.GreaterThan(Fix.One), "temps de visée long");
            Assert.That(s.Concealment, Is.LessThan(Fix.One).And.GreaterThan(Fix.Zero), "bonus de camouflage");
            WeaponDefinition k = Weapon(Kar);
            Assert.That(k.DeployTicks, Is.Zero);
            Assert.That(k.AimFactor, Is.EqualTo(Fix.One));
            Assert.That(k.Concealment, Is.EqualTo(Fix.One));
            Assert.That(k.ThrowRange, Is.EqualTo(Fix.Zero), "un fusil ne se lance pas");
        }

        [Test]
        public void Data_Invalid_Throws()
        {
            var reader = new StrictJsonReader();
            Assert.Throws<JsonDataException>(() => WeaponDefinition.Load(reader, WeaponsText.Replace("\"throw_range_m\": 25, ", ""), "w.json"),
                "grenade sans portée de jet");
            Assert.Throws<JsonDataException>(() => WeaponDefinition.Load(reader, WeaponsText.Replace("\"concealment\": 0.5", "\"concealment\": 1.5"), "w.json"));
            Assert.Throws<JsonDataException>(() => WeaponDefinition.Load(reader, WeaponsText.Replace("\"aim_factor\": 3", "\"aim_factor\": 0.5"), "w.json"));
            Assert.Throws<JsonDataException>(() => WeaponDefinition.Load(reader,
                WeaponsText.Replace("\"rate_rpm\": 15,", "\"rate_rpm\": 15, \"blast_radius_m\": 5,"), "w.json"), "rayon d'explosion hors grenade");
        }

        [Test]
        public void MachineGun_MustDeployTwoSeconds_BeforeFiring()
        {
            long First(string weapon)
            {
                var w = new World();
                int s = w.Add(Cell(100, 100), 0, weapon);
                w.Add(Cell(100, 120), 1, Kar, FireMode.HoldFire);
                Assert.That(w.Fire.IsDeployed(s), Is.EqualTo(weapon != Mg), "une MG neuve n'est pas en batterie");
                return w.RunUntilShot(s, 20 * 10);
            }
            long rifle = First(Kar), mg = First(Mg);
            Assert.That(rifle, Is.LessThan(40), "le fusil tire avant 2 s (repérage, visée)");
            Assert.That(mg, Is.EqualTo(40), "la MG tire au premier tick après 2 s de mise en batterie");
        }

        [Test]
        public void MachineGun_Moving_NeverFires_ThenRedeploysTwoSecondsAfterStopping()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Mg);
            w.Add(Cell(100, 125), 1, Kar, FireMode.HoldFire);
            w.Movement.SetDestination(s, Cell(140, 100), Gait.Walk);
            w.Run(20 * 5);
            Assert.That(w.Fire.TargetOf(s), Is.GreaterThanOrEqualTo(0), "il a une cible");
            Assert.That(w.Fire.ShotsOf(s), Is.Zero, "une MG en marche ne tire pas");
            Assert.That(w.Fire.IsDeployed(s), Is.False);
            w.Movement.Stop(s);
            long stop = w.Tick;
            long shot = w.RunUntilShot(s, 20 * 10);
            Assert.That(shot - stop, Is.EqualTo(40), "2 s après l'arrêt");
            Assert.That(w.Fire.IsDeployed(s), Is.True);
            w.Movement.SetDestination(s, Cell(100, 100), Gait.Walk);
            w.Run(2);
            Assert.That(w.Fire.IsDeployed(s), Is.False, "bouger replie la MG");
        }

        [Test]
        public void Sniper_AimsLonger_ThanRifleman()
        {
            CombatRules rules = FireControlTests.Rules();
            long First(string weapon)
            {
                var w = new World();
                int s = w.Add(Cell(100, 100), 0, weapon);
                w.Add(Cell(100, 180), 1, Kar, FireMode.HoldFire);
                int expected = weapon == Sniper ? rules.AimTicks(50) * 3 : rules.AimTicks(50);
                Assert.That(w.Fire.AimTicksOf(s), Is.EqualTo(expected), "visée × aim_factor");
                return w.RunUntilShot(s, 20 * 20);
            }
            long a = First(Kar), b = First(Sniper);
            Assert.That(b - a, Is.GreaterThanOrEqualTo(rules.AimTicks(50) * 2), "le tireur d'élite tire bien après le fusilier");
        }

        [Test]
        public void Sniper_Camouflage_SlowsSpotting()
        {
            var w = new World();
            int observer = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire);
            int rifle = w.Add(Cell(95, 200), 1, Kar, FireMode.HoldFire);
            int sniper = w.Add(Cell(105, 200), 1, Sniper, FireMode.HoldFire);
            Assert.That(w.Vision.ConcealmentOf(sniper), Is.EqualTo(Weapon(Sniper).Concealment), "posé par l'arme");
            Assert.That(w.Vision.ConcealmentOf(rifle), Is.EqualTo(Fix.One));
            w.Run(20);
            double gr = D(w.Vision.Gauge(observer, rifle)), gs = D(w.Vision.Gauge(observer, sniper));
            Assert.That(gr, Is.GreaterThan(0));
            Assert.That(gs / gr, Is.EqualTo(D(Weapon(Sniper).Concealment)).Within(0.02), "jauge de repérage × camouflage");
            w.Fire.SetWeapon(sniper, -1);
            Assert.That(w.Vision.ConcealmentOf(sniper), Is.EqualTo(Fix.One), "sans arme : plus de camouflage");
        }

        [Test]
        public void Grenade_ThrownOnlyWithin25m_InArc()
        {
            var w = new World();
            int near = w.Add(Cell(100, 100), 0, Kar, FireMode.FireAtWill, grenades: 2);
            int far = w.Add(Cell(200, 100), 0, Kar, FireMode.FireAtWill, grenades: 2);
            w.Add(Cell(100, 120), 1, Kar, FireMode.HoldFire);
            w.Add(Cell(200, 130), 1, Kar, FireMode.HoldFire);
            Assert.That(w.Fire.GrenadesOf(near), Is.EqualTo(2));
            int flight = Weapon(Grenade).FlightTicks;
            long thrown = -1;
            for (int t = 0; t < 20 * 10 && thrown < 0; t++)
            {
                w.Run(1);
                thrown = w.Fire.Grenades.InFlight(near) ? w.Tick - 1 : -1;
            }
            Assert.That(thrown, Is.GreaterThanOrEqualTo(0), "lancée sur une cible à 20 m");
            Assert.That(w.Fire.GrenadesOf(near), Is.EqualTo(1));
            Assert.That(w.Fire.Grenades.LandingTickOf(near), Is.EqualTo(thrown + flight));
            FVec2 from = w.Fire.Grenades.OriginOf(near), to = w.Fire.Grenades.LandingPointOf(near);
            Fix d = (to - from).Length;
            Assert.That(w.Fire.Grenades.HeightAt(near, thrown), Is.EqualTo(Fix.Zero), "part du sol (hauteur relative)");
            Assert.That(D(w.Fire.Grenades.HeightAt(near, thrown + (flight / 2))), Is.EqualTo(D(d) / 4).Within(0.05), "arc à 45° : sommet à d / 4");
            w.Run(flight);
            Assert.That(w.Fire.Grenades.InFlight(near), Is.False, "explosée à la chute");
            Assert.That(w.Fire.Grenades.LastExplosionTickOf(near), Is.EqualTo(thrown + flight));
            w.Run(20 * 20);
            Assert.That(w.Fire.GrenadesOf(far), Is.EqualTo(2), "cible à 30 m : hors de portée de jet");
            Assert.That(w.Fire.ShotsOf(far), Is.GreaterThan(0), "il tire au fusil");
        }

        [Test]
        public void Grenade_Order_RefusedBeyondRange_OrWithoutGrenade()
        {
            var w = new World();
            int s = w.Add(Cell(100, 100), 0, Kar, FireMode.HoldFire, grenades: 1);
            Assert.That(w.Fire.Throw(s, Cell(100, 127), w.Tick), Is.False, "27 m : trop loin");
            Assert.That(w.Fire.Throw(s, Cell(100, 120), w.Tick), Is.True);
            Assert.That(w.Fire.Throw(s, Cell(100, 115), w.Tick), Is.False, "une grenade déjà en vol");
            w.Run(20 * 30);
            Assert.That(w.Fire.Throw(s, Cell(100, 115), w.Tick), Is.False, "plus de grenade");
        }

        [Test]
        public void Grenade_Explosion_FallsOffWithDistance_AndIgnoresCover()
        {
            WeaponDefinition g = Weapon(Grenade);
            int radius = (int)g.BlastRadius;
            int Hits(bool cover, int offset, int seeds)
            {
                int hit = 0;
                for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                {
                    var w = new World(seed, capacity: 4, cover: cover);
                    int s = w.Add(Cell(100, 100), 0, null, FireMode.HoldFire, grenades: 1);
                    int v = w.Add(Cell(100 + offset, 120), 1, Kar, FireMode.HoldFire); // à offset m du point visé
                    if (cover)
                    {
                        w.Cover!.AddTerrain(Cell(100 + offset, 119), Fix.Pi * Fix.FromRatio(3, 2), CoverLevel.Heavy); // face au lanceur
                    }
                    Assert.That(w.Fire.Throw(s, Cell(100, 120), w.Tick), Is.True);
                    w.Run(g.FlightTicks + 1);
                    hit += w.Soldiers.IsDead(v) || w.Fire.Casualties!.WoundOf(v) != WoundStatus.None ? 1 : 0;
                }
                return hit;
            }
            int open = Hits(false, 0, 120);
            Assert.That(open / 120.0, Is.EqualTo(D(g.BaseHitChance((Fix)20))).Within(0.12), "au point visé : touché chaque fois que la grenade y tombe (P_base(20 m))");
            Assert.That(Hits(true, 0, 40), Is.EqualTo(Hits(false, 0, 40)), "jet en arc : l'abri face au lanceur ne protège pas");
            Assert.That(Hits(false, radius + 2, 40), Is.Zero, "hors du rayon d'explosion : rien");
            Assert.That(Hits(false, radius / 2, 120), Is.LessThan(open), "moins près du bord");
        }

        [Test]
        public void Grenade_Explosion_SuppressesAndShakesMorale()
        {
            var w = new World(morale: true);
            int s = w.Add(Cell(100, 100), 0, null, FireMode.HoldFire, grenades: 1);
            int v = w.Add(Cell(100, 116), 1, null, FireMode.HoldFire); // l'un des deux à 4 m au plus du point de chute
            int u = w.Add(Cell(100, 124), 1, null, FireMode.HoldFire);
            int far = w.Add(Cell(140, 120), 2, null, FireMode.HoldFire);
            w.Morale!.SetMorale(1, (Fix)80);
            w.Morale.SetMorale(2, (Fix)80);
            Assert.That(w.Fire.Throw(s, Cell(100, 120), w.Tick), Is.True);
            w.Run(Weapon(Grenade).FlightTicks + 1);
            bool dead = w.Soldiers.IsDead(v) || w.Soldiers.IsDead(u);
            Assert.That(dead || w.Morale.SuppressionOf(v) + w.Morale.SuppressionOf(u) > Fix.Zero, Is.True, "suppression de l'explosion");
            Assert.That(w.Morale.MoraleOf(1), Is.LessThanOrEqualTo(w.Morale.MoraleOf(2) - (Fix)2), "explosion proche : − 2 au moins");
            Assert.That(w.Morale.MoraleOf(2), Is.GreaterThanOrEqualTo((Fix)80), "escouade loin de l'explosion : aucune perte");
            Assert.That(w.Morale.SuppressionOf(far), Is.EqualTo(Fix.Zero));
        }

        [Test]
        public void HashSnapshotAndAllocation_IncludeNewState()
        {
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            InfantrySimulation Make()
            {
                TacticalMap map = NavigationTests.Grass();
                var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 8,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: weapons,
                    seed: 9, morale: MoraleTests.Rules(), wounds: WoundTests.Rules());
                string[] arms = { Mg, Sniper, Kar, Kar };
                for (int k = 0; k < 4; k++)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        int i = sim.Soldiers.Add(1, side, 0, Cell(100 + (k * 3), 100 + (side * 20)), Fix.Zero, 100);
                        sim.Visibility!.SetSide(i, side);
                        sim.Fire!.SetWeapon(i, weapons.IndexOf(arms[k]));
                        sim.Fire.SetGrenades(i, weapons.IndexOf(Grenade), 2);
                    }
                }
                return sim;
            }
            InfantrySimulation a = Make();
            ulong before = a.Hash();
            Assert.That(a.Fire!.Throw(0, Cell(100, 118), a.CurrentTick), Is.True);
            Assert.That(a.Hash(), Is.Not.EqualTo(before), "grenade dans le hash");
            for (int t = 0; t < 13; t++)
            {
                a.Tick(ReadOnlySpan<Command>.Empty);
            }
            var stream = new MemoryStream();
            a.Save(stream);
            InfantrySimulation b = Make();
            stream.Position = 0;
            b.Load(stream);
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()));
            Assert.That(b.Fire!.Grenades.InFlight(0), Is.True);
            Assert.That(b.Visibility!.ConcealmentOf(2), Is.EqualTo(Weapon(Sniper).Concealment));
            for (int t = 0; t < 400; t++)
            {
                a.Tick(ReadOnlySpan<Command>.Empty);
                b.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()), "même suite après rechargement");
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 200; t++)
            {
                a.Tick(ReadOnlySpan<Command>.Empty);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - bytes, Is.Zero);
        }

        [Test]
        public void Demo_ArmsGrenadesAndOneSniperPerSide()
        {
            TacticalMap map = NavigationTests.Grass();
            MovementRules movement = NavigationTests.Movement();
            DataRegistry<WeaponDefinition> weapons = FireControlTests.Weapons();
            InfantryDemoSetup setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", movement);
            var sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement,
                setup.Total + setup.Squads, orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(),
                combat: FireControlTests.Rules(), weapons: weapons, seed: 3, morale: MoraleTests.Rules(), wounds: WoundTests.Rules());
            setup.Spawn(sim, 256, 256, setup.SideGap);
            setup.DeployMedics(sim);
            setup.Arm(sim, weapons);
            int[] snipers = new int[2];
            int grenadiers = 0;
            int sniper = weapons.IndexOf(setup.SniperWeapon);
            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                Assert.That(sim.Visibility!.SideOf(i), Is.EqualTo(setup.SideOf(sim.Soldiers.SquadOf(i))));
                snipers[sim.Visibility.SideOf(i)] += sim.Fire!.WeaponOf(i) == sniper ? 1 : 0;
                grenadiers += sim.Fire.GrenadesOf(i) > 0 ? 1 : 0;
                if (sim.Fire.GrenadesOf(i) > 0)
                {
                    Assert.That(sim.Soldiers.RoleOf(i), Is.EqualTo(setup.RiflemanRole), "les fusiliers portent les grenades");
                    Assert.That(sim.Fire.GrenadesOf(i), Is.EqualTo(setup.GrenadesPerRifleman));
                }
            }
            Assert.That(snipers, Is.EqualTo(new[] { 1, 1 }), "un tireur d'élite par camp");
            Assert.That(grenadiers, Is.GreaterThan(0));
            for (int t = 0; t < 30 * 20; t++)
            {
                sim.Tick(ReadOnlySpan<Command>.Empty);
            }
        }

        /// <summary>Monde de tir sur herbe avec blessures (et moral à la demande), escouade = camp sauf mention.</summary>
        private sealed class World
        {
            private static readonly TacticalMap SharedMap = NavigationTests.Grass();
            private static readonly DerivedLayers SharedLayers = new DerivedLayers(SharedMap, null, null);

            public World(ulong seed = 7, int capacity = 16, bool cover = false, bool morale = false)
            {
                TacticalMap map = SharedMap; // carte et calques jamais modifiés : partagés (coût des tests)
                DerivedLayers layers = SharedLayers;
                Soldiers = new Soldiers(capacity);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), NavigationTests.Movement());
                Vision = new Visibility(Soldiers, map, layers, VisibilityTests.Rules(), 2);
                Registry = FireControlTests.Weapons();
                CombatRules rules = FireControlTests.Rules();
                Cover = cover ? new CoverPoints(rules, map.Width, map.Height, 8) : null;
                Fire = new FireControl(Soldiers, Movement, Vision, rules, Registry, seed, Cover,
                    morale ? MoraleTests.Rules() : null, wounds: WoundTests.Rules());
            }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Visibility Vision { get; }

            public DataRegistry<WeaponDefinition> Registry { get; }

            public CoverPoints? Cover { get; }

            public FireControl Fire { get; }

            public Morale? Morale => Fire.Morale;

            public long Tick { get; private set; }

            /// <summary>Soldat du camp <paramref name="side"/> (camp 2 : escouade 2 du camp 1).</summary>
            public int Add(FVec2 at, int side, string? weapon, FireMode mode = FireMode.FireAtWill, int grenades = 0)
            {
                int i = Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Vision.SetSide(i, Math.Min(side, 1));
                Fire.SetWeapon(i, weapon == null ? -1 : Registry.IndexOf(weapon));
                Fire.SetMode(i, mode, FVec2.Zero);
                if (grenades > 0)
                {
                    Fire.SetGrenades(i, Registry.IndexOf(Grenade), grenades);
                }
                return i;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Movement.Step();
                    Vision.Step(Tick);
                    Fire.Step(Tick);
                    Tick++;
                }
            }

            /// <summary>Joue jusqu'au premier coup du soldat ; rend le tick de ce coup (échec au-delà de <paramref name="max"/> ticks).</summary>
            public long RunUntilShot(int soldier, int max)
            {
                for (int t = 0; t < max && Fire.ShotsOf(soldier) == 0; t++)
                {
                    Run(1);
                }
                Assert.That(Fire.ShotsOf(soldier), Is.GreaterThan(0), "aucun coup tiré");
                return Fire.LastShotTickOf(soldier);
            }
        }
    }
}
