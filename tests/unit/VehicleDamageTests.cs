// T-S5-04 : tests d'acceptation des dégâts, écrits depuis la spécification du ticket et la roadmap (S5) : composants avec
// points de vie, équipage individualisé, munitions touchées qui explosent avec 0,2 à 0,5 de probabilité selon le rangement,
// réservoir ou moteur qui prend feu avec 0,3, abandon quand deux membres sont hors de combat ou que le commandant ou le tireur
// est tué, réparation en 30 à 90 s par une équipe, remorquage, véhicule abandonné capturé par l'ennemi.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;

namespace Tests.Unit
{
    [TestFixture]
    public class VehicleDamageTests
    {
        private const string PanzerIv = "vehicle.ger.panzer_iv_f2";
        private const string T70 = "vehicle.sov.t_70";
        private const string M42 = "vehicle.sov.m42_45mm";
        private const string Blitz = "vehicle.ger.opel_blitz";

        // Rangs dans vehicles.json (Pz IV : moteur, transmission, réservoir, munitions, canon, chenilles, radio ;
        // commandant, tireur, chargeur, pilote, radio).
        private const int Engine = 0, FuelTank = 2, Ammo = 3, Gun = 4, Tracks = 5;
        private const int Commander = 0, Gunner = 1, Loader = 2, Driver = 3, Radio = 4;

        private static string Root()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            return dir!.FullName;
        }

        private static string RepoFile(params string[] parts) => File.ReadAllText(Path.Combine(Root(), Path.Combine(parts)));

        private static DataRegistry<VehicleDefinition>? _vehicles;

        private static DataRegistry<VehicleDefinition> Vehicles() => _vehicles ??=
            VehicleDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "vehicles.json"), "vehicles.json");

        private static DamageRules Rules(Func<string, string>? edit = null)
        {
            string text = RepoFile("data", "base", "vehicles", "damage.json");
            return DamageRules.Load(new StrictJsonReader(), edit == null ? text : edit(text), "damage.json", Vehicles());
        }

        private static string Replace(string text, string from, string to)
        {
            Assert.That(text, Does.Contain(from));
            return text.Replace(from, to);
        }

        private static Func<string, string> Kill(string chance) => t => Replace(t, "\"crew_kill_chance\": 0.5", "\"crew_kill_chance\": " + chance);

        private static Func<string, string> Wreck => t => Replace(t, "\"hit_damage\": {\"min\": 40, \"max\": 100}", "\"hit_damage\": {\"min\": 1000, \"max\": 1000}");

        private static VehicleDamage World(DamageRules rules, out DataRegistry<VehicleDefinition> vehicles)
        {
            vehicles = Vehicles();
            return new VehicleDamage(vehicles, rules, 8);
        }

        private static int Add(VehicleDamage d, DataRegistry<VehicleDefinition> v, string id, int side) => d.Add(v.IndexOf(id), side);

        private static ShotResult Pen(int components, int crew) =>
            new ShotResult(ShotOutcome.Penetrated, (Fix)500, Fix.One, (Fix)80, Fix.One, (Fix)30, (Fix)2, components, crew);

        private static void Hit(VehicleDamage d, int v, int[] components, int[] crew, Pcg32 rng) =>
            d.ApplyShot(v, Pen(components.Length, crew.Length), components, crew, rng);

        private static Pcg32 Rng(ulong seed) => Pcg32.ForStream(seed, "tir");

        private static VehiclePose At(int x) => new VehiclePose(new FVec3((Fix)x, Fix.Zero, Fix.Zero), Fix.Zero, Fix.Zero);

        private static void Run(VehicleDamage d, int ticks, VehiclePose[] poses, FVec2[] troops, int[] sides)
        {
            for (int i = 0; i < ticks; i++)
            {
                d.Step(poses, troops, sides);
            }
        }

        private static ulong Hash(VehicleDamage d)
        {
            var h = new StateHasher();
            d.WriteHash(h);
            return h.Digest();
        }

        // ---- Règles ----

        [Test]
        public void Rules_DonneesLivrees_ValeursDeLaRoadmap()
        {
            DamageRules r = Rules();
            DataRegistry<VehicleDefinition> v = Vehicles();
            Assert.That(r.FireChance, Is.EqualTo(Fix.FromRatio(3, 10)));
            for (int i = 0; i < v.Count; i++)
            {
                Fix p = r.AmmoExplosionChance(i);
                Assert.That(p == Fix.Zero || (p >= Fix.FromRatio(2, 10) && p <= Fix.FromRatio(5, 10)), v[i].Id);
            }
            Assert.That(r.AmmoExplosionChance(v.IndexOf(M42)), Is.EqualTo(Fix.FromRatio(2, 10)));
            Assert.That(r.AmmoExplosionChance(v.IndexOf(PanzerIv)), Is.EqualTo(Fix.FromRatio(5, 10)));
            foreach (ComponentKind k in Enum.GetValues(typeof(ComponentKind)))
            {
                Assert.That(r.RepairTicks(k), Is.InRange(30 * SoldierMovement.TicksPerSecond, 90 * SoldierMovement.TicksPerSecond), k.ToString());
                Assert.That(r.ComponentHitPoints(k), Is.GreaterThan(0));
            }
            Assert.That(r.AbandonOutOfAction, Is.EqualTo(2));
            Assert.That(r.AbandonKeyRoles, Is.EqualTo(CrewRole.Commander | CrewRole.Gunner));
        }

        [TestCase("\"hit_damage\": {\"min\": 40, \"max\": 100}", "\"hit_damage\": {\"min\": 100, \"max\": 40}")]
        [TestCase("{\"vehicle\": \"vehicle.sov.t_70\", \"stowage\": \"exposed\"}", "{\"vehicle\": \"vehicle.sov.inconnu\", \"stowage\": \"exposed\"}")]
        [TestCase("{\"vehicle\": \"vehicle.sov.t_70\", \"stowage\": \"exposed\"}", "{\"vehicle\": \"vehicle.ger.panzer_iv_f2\", \"stowage\": \"exposed\"}")]
        [TestCase("\"crew_kill_chance\": 0.5", "\"crew_kill_chance\": 1.5")]
        public void Rules_Incoherentes_Refusees(string from, string to)
        {
            Assert.Throws<JsonDataException>(() => Rules(t => Replace(t, from, to)));
        }

        // ---- État initial et tir sans effet ----

        [Test]
        public void Add_VehiculeNeuf_IntactEtEquipe()
        {
            DamageRules r = Rules();
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed));
            Assert.That(d.ComponentHitPointsOf(pz, Engine), Is.EqualTo(r.ComponentHitPoints(ComponentKind.Engine)));
            for (int s = 0; s < 5; s++)
            {
                Assert.That(d.CrewStatusOf(pz, s), Is.EqualTo(CrewStatus.Active));
            }
            Assert.That(d.IsImmobilized(pz), Is.False);
            Assert.That(d.CanFireMainGun(pz), Is.True);
            Assert.That(d.IsImmobilized(Add(d, v, M42, 1)), Is.True, "pièce tractée : immobile seule");
        }

        [TestCase(ShotOutcome.Ricochet)]
        [TestCase(ShotOutcome.Stopped)]
        public void ApplyShot_NonPerce_AucunDegatNiTirage(ShotOutcome outcome)
        {
            VehicleDamage d = World(Rules(), out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            ulong before = Hash(d);
            Pcg32 rng = Rng(1);
            var shot = new ShotResult(outcome, (Fix)500, Fix.One, (Fix)30, Fix.One, (Fix)80, Fix.FromRatio(1, 2), 0, 0);
            d.ApplyShot(pz, shot, new[] { Engine }, new[] { Commander }, rng);
            Assert.That(Hash(d), Is.EqualTo(before));
            Assert.That(rng.Save(), Is.EqualTo(Rng(1).Save()));
        }

        // ---- Composants ----

        [Test]
        public void ApplyShot_Composant_PerdEntreMinEtMaxPointsDeVie()
        {
            DamageRules r = Rules();
            for (ulong seed = 0; seed < 50; seed++)
            {
                VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
                int pz = Add(d, v, PanzerIv, 0);
                Hit(d, pz, new[] { Gun }, Array.Empty<int>(), Rng(seed));
                int lost = r.ComponentHitPoints(ComponentKind.MainGun) - d.ComponentHitPointsOf(pz, Gun);
                Assert.That(lost, Is.InRange(Math.Min(r.MinHitDamage, r.ComponentHitPoints(ComponentKind.MainGun)),
                    Math.Min(r.MaxHitDamage, r.ComponentHitPoints(ComponentKind.MainGun))));
            }
        }

        [Test]
        public void ApplyShot_ChenillesEtCanonDetruits_ImmobileEtSansTir()
        {
            VehicleDamage d = World(Rules(Wreck), out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Hit(d, pz, new[] { Tracks, Gun }, Array.Empty<int>(), Rng(3));
            Assert.That(d.IsComponentDestroyed(pz, Tracks) && d.IsComponentDestroyed(pz, Gun), Is.True);
            Assert.That(d.IsImmobilized(pz), Is.True);
            Assert.That(d.CanFireMainGun(pz), Is.False);
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed), "un char immobilisé garde son équipage");
        }

        // ---- Explosion et incendie ----

        [Test]
        public void ApplyShot_MunitionsTouchees_ExplosionSelonLeRangement()
        {
            DamageRules r = Rules();
            const int Trials = 4000;
            foreach (string id in new[] { PanzerIv, M42 })
            {
                int exploded = 0;
                for (ulong seed = 0; seed < Trials; seed++)
                {
                    VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
                    int x = Add(d, v, id, 0);
                    int ammo = id == M42 ? 0 : Ammo;
                    Hit(d, x, new[] { ammo }, Array.Empty<int>(), Rng(seed));
                    exploded += d.HasExploded(x) ? 1 : 0;
                }
                double expected = id == M42 ? 0.2 : 0.5;
                Assert.That(exploded / (double)Trials, Is.EqualTo(expected).Within(0.03), id);
            }
        }

        [Test]
        public void ApplyShot_Explosion_DetruitEtTueLEquipage()
        {
            VehicleDamage d = World(Rules(t => Replace(t, "\"exposed\": 0.5", "\"exposed\": 1")), out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Hit(d, pz, new[] { Ammo, Engine }, Array.Empty<int>(), Rng(4));
            Assert.That(d.HasExploded(pz), Is.True);
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Destroyed));
            for (int s = 0; s < 5; s++)
            {
                Assert.That(d.CrewStatusOf(pz, s), Is.EqualTo(CrewStatus.Dead));
            }
            Assert.That(d.ComponentHitPointsOf(pz, Engine), Is.EqualTo(Rules().ComponentHitPoints(ComponentKind.Engine)),
                "l'explosion arrête la résolution : le moteur n'est pas touché ensuite");
        }

        [Test]
        public void ApplyShot_MoteurOuReservoir_IncendieAvecTroisDixiemes()
        {
            DamageRules r = Rules();
            const int Trials = 4000;
            foreach (int part in new[] { Engine, FuelTank })
            {
                int burning = 0;
                for (ulong seed = 0; seed < Trials; seed++)
                {
                    VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
                    int pz = Add(d, v, PanzerIv, 0);
                    Hit(d, pz, new[] { part }, Array.Empty<int>(), Rng(seed));
                    burning += d.IsBurning(pz) ? 1 : 0;
                }
                Assert.That(burning / (double)Trials, Is.EqualTo(0.3).Within(0.03), part.ToString());
            }
        }

        [Test]
        public void Incendie_EquipageEvacue_PuisEpave()
        {
            DamageRules r = Rules(t => Replace(t, "\"fire_chance\": 0.3", "\"fire_chance\": 1"));
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Hit(d, pz, new[] { Engine }, Array.Empty<int>(), Rng(5));
            Assert.That(d.IsBurning(pz), Is.True);
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Abandoned));
            Assert.That(d.CrewStatusOf(pz, Driver), Is.EqualTo(CrewStatus.BailedOut));
            var poses = new[] { At(0) };
            Run(d, r.FireBurnOutTicks - 1, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Abandoned));
            Run(d, 1, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Destroyed));
            Assert.That(d.IsBurning(pz), Is.False);
        }

        // ---- Équipage et abandon ----

        [Test]
        public void Abandon_DeuxMembresHorsDeCombat()
        {
            VehicleDamage d = World(Rules(Kill("0")), out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Hit(d, pz, Array.Empty<int>(), new[] { Radio }, Rng(6));
            Assert.That(d.CrewStatusOf(pz, Radio), Is.EqualTo(CrewStatus.Wounded));
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Crewed), "un seul blessé : l'équipage reste");
            Hit(d, pz, Array.Empty<int>(), new[] { Loader }, Rng(7));
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Abandoned));
            Assert.That(d.CrewStatusOf(pz, Commander), Is.EqualTo(CrewStatus.BailedOut));
            Assert.That(d.CrewStatusOf(pz, Radio), Is.EqualTo(CrewStatus.Wounded));
        }

        [TestCase(PanzerIv, Commander, true)]
        [TestCase(PanzerIv, Gunner, true)]
        [TestCase(PanzerIv, Loader, false)]
        [TestCase(PanzerIv, Driver, false)]
        [TestCase(T70, 0, true)]
        [TestCase(Blitz, 0, true)]
        public void Abandon_UnSeulTue_SelonLaFonction(string id, int station, bool abandoned)
        {
            VehicleDamage d = World(Rules(Kill("1")), out DataRegistry<VehicleDefinition> v);
            int x = Add(d, v, id, 0);
            Hit(d, x, Array.Empty<int>(), new[] { station }, Rng(8));
            Assert.That(d.CrewStatusOf(x, station), Is.EqualTo(CrewStatus.Dead));
            Assert.That(d.ConditionOf(x), Is.EqualTo(abandoned ? VehicleCondition.Abandoned : VehicleCondition.Crewed));
            if (id == PanzerIv && station == Driver)
            {
                Assert.That(d.IsImmobilized(x), Is.True, "sans pilote, le char ne roule plus");
            }
        }

        // ---- Réparation ----

        [Test]
        public void Reparation_ParLEquipage_DansLaDureeDuComposant()
        {
            DamageRules r = Rules(Wreck);
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            Assert.That(d.BeginRepair(pz, false), Is.False, "rien à réparer");
            Hit(d, pz, new[] { Tracks }, Array.Empty<int>(), Rng(9));
            Assert.That(d.BeginRepair(pz, false), Is.True);
            int ticks = r.RepairTicks(ComponentKind.Tracks);
            var poses = new[] { At(0) };
            Run(d, ticks - 1, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Assert.That(d.IsComponentDestroyed(pz, Tracks), Is.True);
            Run(d, 1, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Assert.That(d.ComponentHitPointsOf(pz, Tracks), Is.EqualTo(Rules().ComponentHitPoints(ComponentKind.Tracks)));
            Assert.That(d.IsImmobilized(pz), Is.False);
        }

        [Test]
        public void Reparation_SansEquipeValide_Refusee_AvecEquipeExterieure_Acceptee()
        {
            DamageRules r = Rules(t => Kill("0")(Wreck(t)));
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int t70 = Add(d, v, T70, 0);
            Hit(d, t70, new[] { 5 }, new[] { 1 }, Rng(10)); // chenilles, pilote blessé : un seul valide
            Assert.That(d.ConditionOf(t70), Is.EqualTo(VehicleCondition.Crewed));
            Assert.That(d.BeginRepair(t70, false), Is.False);
            Assert.That(d.BeginRepair(t70, true), Is.True);
            int pz = Add(d, v, PanzerIv, 0);
            Hit(d, pz, new[] { Tracks }, new[] { Loader, Radio }, Rng(11));
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Abandoned));
            Assert.That(d.BeginRepair(pz, false), Is.False, "abandonné : plus d'équipage");
            Assert.That(d.BeginRepair(pz, true), Is.True);
        }

        // ---- Remorquage ----

        [Test]
        public void Remorquage_AttelageSelonEtatEtDistance()
        {
            DamageRules r = Rules(Wreck);
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int truck = Add(d, v, Blitz, 1);
            int gun = Add(d, v, M42, 1);
            int pz = Add(d, v, PanzerIv, 0);
            int pz2 = Add(d, v, PanzerIv, 0);
            Assert.That(d.Hitch(truck, gun, At(0), At(100)), Is.False, "trop loin");
            Assert.That(d.Hitch(truck, gun, At(0), At(5)), Is.True);
            Assert.That(d.TowerOf(gun), Is.EqualTo(truck));
            Assert.That(d.Hitch(pz, pz2, At(0), At(5)), Is.False, "un char mobile ne se remorque pas");
            Hit(d, pz2, new[] { Tracks }, Array.Empty<int>(), Rng(12));
            Assert.That(d.Hitch(pz, pz2, At(0), At(5)), Is.True);
            d.Unhitch(pz2);
            Assert.That(d.TowerOf(pz2), Is.EqualTo(-1));
            Assert.That(d.Hitch(pz2, pz, At(0), At(5)), Is.False, "un tracteur immobilisé ne remorque pas");
        }

        // ---- Capture ----

        [Test]
        public void Capture_VehiculeAbandonne_ParLaSeulePresenceEnnemie()
        {
            DamageRules r = Rules(Kill("1"));
            VehicleDamage d = World(r, out DataRegistry<VehicleDefinition> v);
            int pz = Add(d, v, PanzerIv, 0);
            int crewed = Add(d, v, PanzerIv, 0);
            Hit(d, pz, Array.Empty<int>(), new[] { Commander }, Rng(13));
            Assert.That(d.ConditionOf(pz), Is.EqualTo(VehicleCondition.Abandoned));
            var poses = new[] { At(0), At(3) };
            var near = new FVec2((Fix)5, Fix.Zero);
            var far = new FVec2(r.CaptureRadiusM + (Fix)1, Fix.Zero);

            Run(d, r.CaptureTicks * 2, poses, new[] { far }, new[] { 1 });
            Assert.That(d.SideOf(pz), Is.EqualTo(0), "ennemi hors du rayon");
            Run(d, r.CaptureTicks * 2, poses, new[] { near, near }, new[] { 1, 0 });
            Assert.That(d.SideOf(pz), Is.EqualTo(0), "propriétaire présent");
            Run(d, r.CaptureTicks - 1, poses, new[] { near }, new[] { 1 });
            Assert.That(d.SideOf(pz), Is.EqualTo(0));
            Run(d, 1, poses, new[] { near }, new[] { 1 });
            Assert.That(d.SideOf(pz), Is.EqualTo(1));
            Assert.That(d.SideOf(crewed), Is.EqualTo(0), "un véhicule équipé n'est jamais capturé");
        }

        // ---- De bout en bout : ResolveShot puis ApplyShot ----

        [Test]
        public void ResolveShotPuisApplyShot_TirDeFlancPerce_DegatsSurLeT70()
        {
            DataRegistry<VehicleDefinition> v = Vehicles();
            DataRegistry<VehicleGeometry> geometries = VehicleGeometry.Load(new StrictJsonReader(),
                RepoFile("data", "base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", v);
            VehicleGeometry g = geometries[0];
            for (int i = 0; i < geometries.Count; i++)
            {
                g = geometries[i].VehicleId == T70 ? geometries[i] : g;
            }
            DataRegistry<ShellDefinition> shells = ShellDefinition.Load(new StrictJsonReader(), RepoFile("data", "base", "weapons", "shells.json"), "shells.json");
            ShellDefinition shell = shells[shells.IndexOf("shell.ger.pzgr39_kwk40_l43")];
            BallisticsRules ballistics = BallisticsRules.Load(new StrictJsonReader(), RepoFile("data", "base", "vehicles", "ballistics.json"), "ballistics.json");
            var pose = new VehiclePose(new FVec3((Fix)1000, (Fix)1000, Fix.Zero), Fix.Zero, Fix.Zero);
            FVec3 aim = pose.Position + new FVec3(Fix.Zero, Fix.Zero, g.HullSize.Z / (Fix)3);
            FVec3 shooter = aim + new FVec3(Fix.Zero, (Fix)500, Fix.Zero);
            Assert.That(VehicleHitTest.Raycast(v[v.IndexOf(T70)], g, pose, shooter, aim - (shooter - aim), out ArmorHit hit), Is.True);

            VehicleDamage d = new VehicleDamage(v, Rules(), 1);
            int t70 = Add(d, v, T70, 1);
            ulong intact = Hash(d);
            var components = new int[ballistics.MaxComponentHits];
            var crew = new int[ballistics.MaxCrewHits];
            Pcg32 rng = Rng(16);
            ShotResult shot = Ballistics.ResolveShot(shell, shooter, g, pose, hit, ballistics, rng, components, crew);
            Assert.That(shot.Outcome, Is.EqualTo(ShotOutcome.Penetrated), "75 mm long à 500 m contre le flanc d'un char léger");
            d.ApplyShot(t70, shot, components, crew, rng);
            Assert.That(Hash(d), Is.Not.EqualTo(intact));
        }

        // ---- Déterminisme et coût ----

        [Test]
        public void SaveLoad_MemeHash_EtMemeSuite()
        {
            DamageRules r = Rules();
            VehicleDamage a = World(r, out DataRegistry<VehicleDefinition> v);
            int pz = Add(a, v, PanzerIv, 0);
            Add(a, v, Blitz, 1);
            Hit(a, pz, new[] { Engine, Tracks }, new[] { Radio, Loader }, Rng(14));
            a.BeginRepair(pz, true);
            var poses = new[] { At(0), At(4) };
            Run(a, 37, poses, new[] { new FVec2(Fix.One, Fix.One) }, new[] { 1 });
            var stream = new MemoryStream();
            var writer = new SnapshotWriter(stream, 1);
            a.Save(writer);
            writer.Complete();
            var b = new VehicleDamage(v, r, 8);
            stream.Position = 0;
            var reader = new SnapshotReader(stream);
            b.Load(reader);
            reader.ReadEnd();
            Assert.That(Hash(b), Is.EqualTo(Hash(a)));
            Run(a, 2000, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Run(b, 2000, poses, Array.Empty<FVec2>(), Array.Empty<int>());
            Assert.That(Hash(b), Is.EqualTo(Hash(a)));
        }

        [Test]
        public void ApplyShotEtStep_AllouentRien()
        {
            VehicleDamage d = World(Rules(), out DataRegistry<VehicleDefinition> v);
            for (int i = 0; i < 8; i++)
            {
                Add(d, v, PanzerIv, i % 2);
            }
            var poses = new VehiclePose[8];
            var troops = new[] { FVec2.Zero };
            var sides = new[] { 1 };
            int[] components = { Tracks, Gun }, crew = { Radio };
            Pcg32 rng = Rng(15);
            ShotResult shot = Pen(2, 1);
            d.ApplyShot(0, shot, components, crew, rng);
            d.Step(poses, troops, sides);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
            {
                d.ApplyShot(i % 8, shot, components, crew, rng);
                d.Step(poses, troops, sides);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
