// T-S3-04 : tests d'acceptation des formations, écrits depuis la spécification du ticket : ligne, colonne, coin, échelon,
// dispersion ; emplacements calculés autour du chef ; vitesse réglée sur le plus lent ; cohésion maximale de 12 m ;
// passage automatique en colonne sur un pont ou une route étroite. Piège du sprint : les formations qui s'étirent sur
// les ponts. Critère du sprint repris : hash identique sur deux exécutions (et après snapshot).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class FormationTests
    {
        private const double Tolerance = 1e-6;

        private static readonly IJsonReader Reader = new StrictJsonReader();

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

        private static FormationRules Rules() =>
            FormationRules.Load(Reader, RepoFile("data", "base", "units", "formations.json"), "formations.json");

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static FVec2 At(double x, double y) =>
            new FVec2(Fix.FromRaw((long)Math.Round(x * 4294967296.0)), Fix.FromRaw((long)Math.Round(y * 4294967296.0)));

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(Math.Pow(D(a.X) - D(b.X), 2) + Math.Pow(D(a.Y) - D(b.Y), 2));

        private static TacticalMap Open()
        {
            var map = new TacticalMap(512, 512);
            map.Grounds.Fill(GroundType.Grass);
            return map;
        }

        /// <summary>Rivière infranchissable (eau profonde) de x = 100 à 139, franchie par un pont de 3 m (y = 250 à 252).</summary>
        private static TacticalMap River()
        {
            TacticalMap map = Open();
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 100; x < 140; x++)
                {
                    map.SetGround(x, y, y >= 250 && y <= 252 ? GroundType.Road : GroundType.DeepWater);
                }
            }
            return map;
        }

        private sealed class World
        {
            public World(TacticalMap map, int capacity)
            {
                Map = map;
                Movement = MovementRules.Load(Reader, RepoFile("data", "base", "units", "movement.json"), "movement.json",
                    RepoFile("data", "base", "units", "roles.json"), "roles.json");
                Soldiers = new Soldiers(capacity);
                Layers = new DerivedLayers(map, null, null);
                Move = new SoldierMovement(Soldiers, map, Layers, Array.Empty<byte>(), Movement);
                Grid = new NavGrid(map, Layers, Array.Empty<byte>(), Movement);
                Nav = new Navigator(Soldiers, Move, Grid,
                    NavigationRules.Load(Reader, RepoFile("data", "base", "units", "navigation.json"), "navigation.json"));
                Form = new Formations(Soldiers, Move, Grid, Movement, Rules(), 16);
            }

            public TacticalMap Map { get; }

            public MovementRules Movement { get; }

            public Soldiers Soldiers { get; }

            public DerivedLayers Layers { get; }

            public SoldierMovement Move { get; }

            public NavGrid Grid { get; }

            public Navigator Nav { get; }

            public Formations Form { get; }

            public int Add(double x, double y, string role = "role.rifleman", double facing = 0) =>
                Soldiers.Add(1, 0, Movement.RoleIndexOf(role), At(x, y), Fix.FromRaw((long)Math.Round(facing * 4294967296.0)), 100);

            /// <summary>Escouade : chef en (x, y) puis <paramref name="members"/> membres en file derrière lui, à 1 m.</summary>
            public int[] Squad(double x, double y, int members, string memberRole = "role.rifleman")
            {
                var ids = new int[members + 1];
                ids[0] = Add(x, y, "role.squad_leader");
                for (int k = 1; k <= members; k++)
                {
                    ids[k] = Add(x - k, y, memberRole);
                }
                return ids;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Nav.Step();
                    Form.Step();
                    Move.Step();
                }
            }

            public ulong Hash()
            {
                var h = new StateHasher();
                Soldiers.WriteHash(h);
                Move.WriteHash(h);
                Form.WriteHash(h);
                return h.Digest();
            }
        }

        private static void AssertAt(FVec2 actual, double x, double y, string what)
        {
            Assert.That(D(actual.X), Is.EqualTo(x).Within(1e-3), what + " (x)");
            Assert.That(D(actual.Y), Is.EqualTo(y).Within(1e-3), what + " (y)");
        }

        [Test]
        public void Rules_ValeursDuTicket()
        {
            FormationRules rules = Rules();
            Assert.That(D(rules.MaxCohesion), Is.EqualTo(12).Within(Tolerance), "cohésion maximale de 12 m");
            foreach (FormationKind kind in new[] { FormationKind.Line, FormationKind.Column, FormationKind.Wedge,
                FormationKind.Echelon, FormationKind.Dispersed })
            {
                Assert.That(rules.Spacing(kind), Is.GreaterThan(Fix.Zero), kind.ToString());
            }
            Assert.That(rules.Spacing(FormationKind.Dispersed), Is.GreaterThan(rules.Spacing(FormationKind.Line)));
        }

        [Test]
        public void Rules_FormationAbsente_Refusee()
        {
            string text = RepoFile("data", "base", "units", "formations.json").Replace("{\"kind\": \"wedge\", \"spacing_m\": 2.0},", "");
            Assert.Throws<JsonDataException>(() => FormationRules.Load(Reader, text, "f.json"));
        }

        // Chef en (100,5 ; 100,5) tourné vers l'est (+x) : la gauche est +y. Espacement de 2 m (ligne, colonne, coin, échelon).
        [TestCase(FormationKind.Line, 100.5, 102.5, 100.5, 98.5, 100.5, 104.5)]
        [TestCase(FormationKind.Column, 98.5, 100.5, 96.5, 100.5, 94.5, 100.5)]
        [TestCase(FormationKind.Wedge, 98.5, 102.5, 98.5, 98.5, 96.5, 104.5)]
        [TestCase(FormationKind.Echelon, 98.5, 98.5, 96.5, 96.5, 94.5, 94.5)]
        public void Emplacements_AutourDuChef(FormationKind kind, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            var w = new World(Open(), 8);
            int f = w.Form.Create(w.Squad(100.5, 100.5, 3), kind);
            Assert.That(w.Form.LeaderOf(f), Is.EqualTo(0));
            AssertAt(w.Form.SlotOf(f, 0), 100.5, 100.5, "le chef est son propre emplacement");
            AssertAt(w.Form.SlotOf(f, 1), x1, y1, "rang 1");
            AssertAt(w.Form.SlotOf(f, 2), x2, y2, "rang 2");
            AssertAt(w.Form.SlotOf(f, 3), x3, y3, "rang 3");
        }

        [Test]
        public void Emplacements_TournentAvecLeChef()
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 2);
            w.Soldiers.SetFacing(squad[0], Fix.HalfPi); // vers le nord (+y) : la gauche est -x
            int f = w.Form.Create(squad, FormationKind.Line);
            AssertAt(w.Form.SlotOf(f, 1), 98.5, 100.5, "rang 1 à gauche");
            AssertAt(w.Form.SlotOf(f, 2), 102.5, 100.5, "rang 2 à droite");
        }

        [Test]
        public void Dispersion_PlusEspaceeQueLaLigne()
        {
            var w = new World(Open(), 16);
            int line = w.Form.Create(w.Squad(100.5, 100.5, 5), FormationKind.Line);
            int dispersed = w.Form.Create(w.Squad(300.5, 100.5, 5), FormationKind.Dispersed);
            Assert.That(MinGap(w, dispersed, 6), Is.GreaterThan(MinGap(w, line, 6) * 1.5));
        }

        private static double MinGap(World w, int f, int n)
        {
            double min = double.MaxValue;
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    min = Math.Min(min, Distance(w.Form.SlotOf(f, a), w.Form.SlotOf(f, b)));
                }
            }
            return min;
        }

        [TestCase(FormationKind.Line)]
        [TestCase(FormationKind.Column)]
        [TestCase(FormationKind.Wedge)]
        [TestCase(FormationKind.Echelon)]
        [TestCase(FormationKind.Dispersed)]
        public void Cohesion_QuinzeMembres_EmplacementsA12mAuPlus(FormationKind kind)
        {
            var w = new World(Open(), 16);
            int f = w.Form.Create(w.Squad(200.5, 200.5, 15), kind);
            double far = 0;
            for (int rank = 1; rank <= 15; rank++)
            {
                double d = Distance(w.Form.SlotOf(f, rank), At(200.5, 200.5));
                far = Math.Max(far, d);
                Assert.That(d, Is.LessThanOrEqualTo(12 + 1e-3), $"rang {rank}");
            }
            Assert.That(far, Is.GreaterThan(6), "les emplacements ne sont pas tous tassés sur le chef");
            Assert.That(MinGap(w, f, 16), Is.GreaterThanOrEqualTo(0.8 - 1e-3), "resserrés, mais pas au point de se chevaucher");
        }

        [Test]
        public void Membres_RejoignentLeursEmplacements()
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 4);
            int f = w.Form.Create(squad, FormationKind.Wedge);
            w.Run(200);
            for (int rank = 1; rank <= 4; rank++)
            {
                Assert.That(Distance(w.Soldiers.PositionOf(squad[rank]), w.Form.SlotOf(f, rank)), Is.LessThan(0.5), $"rang {rank}");
            }
        }

        [TestCase(false, 1.4 * 0.95 * 5)]
        [TestCase(true, 1.4 * 0.95 * 0.9 * 5)]
        public void Vitesse_RegleeSurLePlusLent(bool machineGunner, double expected)
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 3, machineGunner ? "role.machine_gunner" : "role.rifleman");
            int f = w.Form.Create(squad, FormationKind.Column);
            w.Run(1); // membres déjà en place derrière le chef
            w.Move.SetDestination(squad[0], At(300.5, 100.5), Gait.Walk);
            w.Run(100); // 5 s
            Assert.That(D(w.Soldiers.PositionOf(squad[0]).X) - 100.5, Is.EqualTo(expected).Within(0.01));
            Assert.That(w.Form.IsHolding(f), Is.False);
        }

        [Test]
        public void Cohesion_LeChefAttendUnMembreAPlusDe12m()
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 2);
            w.Soldiers.SetPosition(squad[2], At(70.5, 100.5)); // 30 m derrière
            int f = w.Form.Create(squad, FormationKind.Column);
            w.Move.SetDestination(squad[0], At(300.5, 100.5), Gait.Walk);
            w.Run(10);
            Assert.That(w.Form.IsHolding(f), Is.True);
            AssertAt(w.Soldiers.PositionOf(squad[0]), 100.5, 100.5, "le chef attend");
            Assert.That(w.Move.GaitOf(squad[2]), Is.EqualTo(Gait.Run), "le retardataire court");
            w.Run(400);
            Assert.That(w.Form.IsHolding(f), Is.False);
            Assert.That(D(w.Soldiers.PositionOf(squad[0]).X), Is.GreaterThan(110), "le chef repart");
            Assert.That(Distance(w.Soldiers.PositionOf(squad[2]), w.Soldiers.PositionOf(squad[0])), Is.LessThanOrEqualTo(12));
        }

        [Test]
        public void Chef_Mort_LeSuivantPrendLaTete()
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 3);
            int f = w.Form.Create(squad, FormationKind.Line);
            w.Soldiers.ApplyDamage(squad[0], 1000);
            w.Run(1);
            Assert.That(w.Form.LeaderOf(f), Is.EqualTo(squad[1]));
            Assert.That(w.Form.MemberCount(f), Is.EqualTo(3), "les morts ne comptent plus");
        }

        [Test]
        public void Create_SoldatDejaEnFormation_Refuse()
        {
            var w = new World(Open(), 8);
            int[] squad = w.Squad(100.5, 100.5, 3);
            w.Form.Create(squad, FormationKind.Line);
            Assert.Throws<ArgumentException>(() => w.Form.Create(new[] { squad[2] }, FormationKind.Line));
            int extra = w.Add(200.5, 100.5);
            Assert.Throws<ArgumentException>(() => w.Form.Create(new[] { extra, extra }, FormationKind.Line), "doublon");
        }

        [Test]
        public void Pont_PassageAutomatiqueEnColonne()
        {
            var w = new World(River(), 8);
            int[] squad = w.Squad(120.5, 251.5, 4);
            int f = w.Form.Create(squad, FormationKind.Line);
            w.Run(1);
            Assert.That(w.Form.KindOf(f), Is.EqualTo(FormationKind.Line), "la formation choisie reste la ligne");
            Assert.That(w.Form.EffectiveKindOf(f), Is.EqualTo(FormationKind.Column), "sur le pont : colonne");
            for (int rank = 1; rank <= 4; rank++)
            {
                FVec2 slot = w.Form.SlotOf(f, rank);
                Assert.That(D(slot.Y), Is.InRange(250.0, 253.0), $"rang {rank} sur le pont, pas dans l'eau");
            }
            var open = new World(River(), 8);
            int g = open.Form.Create(open.Squad(60.5, 251.5, 4), FormationKind.Line);
            open.Run(1);
            Assert.That(open.Form.EffectiveKindOf(g), Is.EqualTo(FormationKind.Line), "en terrain ouvert : la ligne");
        }

        [Test]
        public void Pont_EscouadeTraverseEnColonnePuisReprendLaLigne()
        {
            var w = new World(River(), 16);
            int[] squad = w.Squad(70.5, 251.5, 8);
            int f = w.Form.Create(squad, FormationKind.Line);
            w.Run(60); // mise en ligne
            w.Nav.RequestPath(squad[0], At(180.5, 251.5), Gait.Walk);
            bool column = false;
            for (int t = 0; t < 3000 && !(w.Nav.StatusOf(squad[0]) == PathStatus.Found && !w.Move.HasDestination(squad[0])); t++)
            {
                w.Run(1);
                column |= w.Form.EffectiveKindOf(f) == FormationKind.Column;
            }
            w.Run(200);
            Assert.That(column, Is.True, "colonne sur le pont");
            Assert.That(w.Form.EffectiveKindOf(f), Is.EqualTo(FormationKind.Line), "ligne reprise après le pont");
            AssertAt(w.Soldiers.PositionOf(squad[0]), 180.5, 251.5, "chef arrivé");
            for (int k = 1; k < squad.Length; k++)
            {
                FVec2 p = w.Soldiers.PositionOf(squad[k]);
                Assert.That(D(p.X), Is.GreaterThan(140), $"membre {k} passé");
                Assert.That(Distance(p, w.Form.SlotOf(f, k)), Is.LessThan(1), $"membre {k} à son emplacement");
            }
        }

        [Test]
        public void Hash_IdentiqueSurDeuxExecutionsEtApresSnapshot()
        {
            ulong Play(bool snapshot)
            {
                var w = new World(River(), 16);
                int[] squad = w.Squad(70.5, 251.5, 8);
                w.Form.Create(squad, FormationKind.Wedge);
                w.Nav.RequestPath(squad[0], At(180.5, 251.5), Gait.Walk);
                w.Run(150);
                if (snapshot)
                {
                    var ms = new MemoryStream();
                    var writer = new SnapshotWriter(ms, 1);
                    w.Form.Save(writer);
                    writer.Complete();
                    ms.Position = 0;
                    var reader = new SnapshotReader(ms);
                    var copy = new Formations(w.Soldiers, w.Move, w.Grid, w.Movement, Rules(), 16);
                    copy.Load(reader);
                    reader.ReadEnd();
                    Assert.That(Hash(copy, w), Is.EqualTo(w.Hash()), "même état après relecture");
                }
                w.Run(150);
                return w.Hash();
            }

            ulong Hash(Formations form, World w)
            {
                var h = new StateHasher();
                w.Soldiers.WriteHash(h);
                w.Move.WriteHash(h);
                form.WriteHash(h);
                return h.Digest();
            }

            Assert.That(Play(false), Is.EqualTo(Play(false)));
            Assert.That(Play(true), Is.EqualTo(Play(false)));
        }

        [Test]
        public void Step_ZeroAllocation()
        {
            var w = new World(River(), 16);
            int[] squad = w.Squad(70.5, 251.5, 8);
            w.Form.Create(squad, FormationKind.Dispersed);
            w.Move.SetDestination(squad[0], At(130.5, 251.5), Gait.Walk);
            w.Form.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 200; t++)
            {
                w.Form.Step();
                w.Move.Step();
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }
    }
}
