// T-S3-04 : tests d'acceptation des formations, écrits depuis la spécification du ticket : ligne, colonne, coin, échelon,
// dispersion ; emplacements calculés autour du chef ; vitesse réglée sur le plus lent ; cohésion maximale de 12 m ; passage
// automatique en colonne sur un pont ou une route étroite. Piège du sprint : les formations qui s'étirent sur les ponts.
// Critère du sprint : hash identique sur deux exécutions (et après un snapshot).
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class FormationTests
    {
        private const int TicksPerSecond = 20;

        internal static FormationRules Rules(string? text = null) => FormationRules.Load(new StrictJsonReader(),
            text ?? NavigationTests.RepoFile("data", "base", "units", "formations.json"), "formations.json");

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(FVec2.DistanceSquared(a, b).Raw / 4294967296.0);

        private static double Meters(Fix f) => f.Raw / 4294967296.0;

        private sealed class World
        {
            private int _sequence;

            public World(TacticalMap map)
            {
                MovementRules movement = NavigationTests.Movement();
                Movement = movement;
                Rules = FormationTests.Rules();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), movement, 64,
                    NavigationTests.Rules(), Rules);
                Runner = new SimRunner(Sim, new CommandQueue(), TicksPerSecond);
            }

            public MovementRules Movement { get; }

            public FormationRules Rules { get; }

            public InfantrySimulation Sim { get; }

            public SimRunner Runner { get; }

            public int Add(int squad, int x, int y, string role = "role.rifleman") =>
                Sim.Soldiers.Add(1, squad, Movement.RoleIndexOf(role), Cell(x, y), Fix.Zero, 100);

            public void Formation(int squad, FormationShape shape) =>
                Runner.Queue.Enqueue(SquadFormations.Order(Sim.CurrentTick, 0, _sequence++, squad, shape));

            public void Move(int soldier, FVec2 goal, Gait gait = Gait.Walk) =>
                Runner.Queue.Enqueue(InfantryCommands.Move(Sim.CurrentTick, 0, _sequence++, Sim.Soldiers.UidOf(soldier), goal, gait));

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Runner.Step();
                }
            }
        }

        // Escouade 0 de cinq soldats posée en tas au sud, chef (indice 0) au centre.
        private static World Squad(TacticalMap map, int count = 5)
        {
            var w = new World(map);
            for (int k = 0; k < count; k++)
            {
                w.Add(0, 256 - k, 150);
            }
            return w;
        }

        [Test]
        public void Rules_Donnees_CinqFormesEtCohesionDeDouzeMetres()
        {
            FormationRules rules = Rules();
            Assert.That(Meters(rules.CohesionMax), Is.EqualTo(12.0), "roadmap ch. 6 : cohésion maximale de 12 m");
            foreach (FormationShape shape in new[] { FormationShape.Line, FormationShape.Column, FormationShape.Wedge,
                         FormationShape.Echelon, FormationShape.Dispersed })
            {
                Assert.That(rules.Spacing(shape), Is.GreaterThan(Fix.Zero), shape.ToString());
            }
            Assert.That(rules.NarrowPassageWidth, Is.GreaterThan(5), "un pont ou une route de 4 à 5 m est étroit");
        }

        [Test]
        public void Rules_CleInconnueOuFormeManquante_Refusees()
        {
            string text = NavigationTests.RepoFile("data", "base", "units", "formations.json");
            Assert.Throws<JsonDataException>(() => Rules(text.Replace("\"certainty\"", "\"inconnue\": 1, \"certainty\"")));
            Assert.Throws<JsonDataException>(() => Rules(text.Replace("{\"shape\": \"echelon\", \"spacing_m\": 2.0},", "")));
        }

        [TestCase(FormationShape.Line)]
        [TestCase(FormationShape.Column)]
        [TestCase(FormationShape.Wedge)]
        [TestCase(FormationShape.Echelon)]
        [TestCase(FormationShape.Dispersed)]
        public void Formation_ArriveeVersLeNord_ChacunASonEmplacementAutourDuChef(FormationShape shape)
        {
            World w = Squad(NavigationTests.Grass());
            w.Formation(0, shape);
            w.Move(0, Cell(256, 220));
            w.Run(TicksPerSecond * 90);
            FVec2 leader = w.Sim.Soldiers.PositionOf(0);
            Assert.That(Distance(leader, Cell(256, 220)), Is.LessThan(0.01), "le chef est arrivé");
            Fix spacing = w.Rules.Spacing(shape);
            for (int k = 1; k < 5; k++)
            {
                // Marche vers le nord : avant = +Y, droite = +X ; l'emplacement est donc chef + décalage local.
                FVec2 expected = leader + SquadFormations.SlotOffset(shape, k, spacing);
                Assert.That(Distance(w.Sim.Soldiers.PositionOf(k), expected), Is.LessThan(0.05), $"{shape}, rang {k}");
            }
        }

        [Test]
        public void SlotOffset_Formes_GeometrieAttendue()
        {
            Fix s = (Fix)2;
            Assert.That(SquadFormations.SlotOffset(FormationShape.Line, 0, s), Is.EqualTo(FVec2.Zero), "le chef est au centre");
            Assert.That(SquadFormations.SlotOffset(FormationShape.Line, 1, s), Is.EqualTo(new FVec2((Fix)2, Fix.Zero)));
            Assert.That(SquadFormations.SlotOffset(FormationShape.Line, 2, s), Is.EqualTo(new FVec2((Fix)(-2), Fix.Zero)));
            Assert.That(SquadFormations.SlotOffset(FormationShape.Column, 3, s), Is.EqualTo(new FVec2(Fix.Zero, (Fix)(-6))));
            Assert.That(SquadFormations.SlotOffset(FormationShape.Wedge, 4, s), Is.EqualTo(new FVec2((Fix)(-4), (Fix)(-4))));
            Assert.That(SquadFormations.SlotOffset(FormationShape.Echelon, 2, s), Is.EqualTo(new FVec2((Fix)4, (Fix)(-4))));
            for (int a = 0; a < 10; a++)
            {
                for (int b = a + 1; b < 10; b++)
                {
                    FVec2 pa = SquadFormations.SlotOffset(FormationShape.Dispersed, a, s);
                    FVec2 pb = SquadFormations.SlotOffset(FormationShape.Dispersed, b, s);
                    Assert.That(Distance(pa, pb), Is.GreaterThanOrEqualTo(2.0 - 1e-6), $"dispersion : rangs {a} et {b}");
                }
            }
        }

        [Test]
        public void Ordre_DonneAUnMembre_TouteLEscouadeSuitLeChef()
        {
            World w = Squad(NavigationTests.Grass());
            w.Formation(0, FormationShape.Column);
            w.Move(3, Cell(256, 200)); // ordre donné à un simple membre : il va au chef
            w.Run(TicksPerSecond * 60);
            Assert.That(Distance(w.Sim.Soldiers.PositionOf(0), Cell(256, 200)), Is.LessThan(0.01));
            for (int k = 1; k < 5; k++)
            {
                Assert.That(Distance(w.Sim.Soldiers.PositionOf(k), Cell(256, 200)), Is.LessThan(12.0), $"rang {k}");
            }
        }

        [Test]
        public void Vitesse_UnMitrailleurDansLEscouade_LeChefMarcheASonPas()
        {
            var w = new World(NavigationTests.Grass());
            w.Add(0, 200, 250);
            w.Add(0, 199, 250);
            w.Add(0, 198, 250, "role.machine_gunner");
            w.Add(0, 197, 250);
            w.Formation(0, FormationShape.Column);
            w.Move(0, Cell(400, 250));
            w.Run(TicksPerSecond * 5); // mise en colonne
            FVec2 start = w.Sim.Soldiers.PositionOf(0);
            w.Run(TicksPerSecond * 20);
            double travelled = Distance(w.Sim.Soldiers.PositionOf(0), start);
            double gunner = 1.4 * 0.95 * 0.9 * 20; // marche × herbe × rôle lourd (movement.json), 20 s
            double rifleman = 1.4 * 0.95 * 20;
            Assert.That(travelled, Is.LessThanOrEqualTo(gunner + 0.2), "réglé sur le plus lent");
            Assert.That(travelled, Is.GreaterThan(gunner * 0.8), "sans traîner (marge de leader_speed_fraction)");
            Assert.That(travelled, Is.LessThan(rifleman - 1.0));
        }

        [Test]
        public void Cohesion_MembreAPlusDeDouzeMetres_LeChefAttendPuisToutLeMondeArrive()
        {
            var w = new World(NavigationTests.Grass());
            w.Add(0, 200, 250);
            w.Add(0, 199, 250);
            w.Add(0, 170, 250); // trente mètres derrière
            w.Formation(0, FormationShape.Column);
            w.Move(0, Cell(260, 250));
            w.Run(3);
            FVec2 waiting = w.Sim.Soldiers.PositionOf(0);
            int lagging = 0;
            for (int t = 0; t < TicksPerSecond * 30; t++)
            {
                w.Run(1);
                if (Distance(w.Sim.Soldiers.PositionOf(2), w.Sim.Formations!.SlotOf(2)) > Meters(w.Rules.CohesionMax) + 0.1)
                {
                    lagging++;
                    Assert.That(Distance(w.Sim.Soldiers.PositionOf(0), waiting), Is.LessThan(0.5), $"tick {t} : le chef attend");
                }
                else
                {
                    waiting = w.Sim.Soldiers.PositionOf(0);
                }
            }
            Assert.That(lagging, Is.GreaterThan(TicksPerSecond), "le retardataire a bien été attendu");
            w.Run(TicksPerSecond * 60);
            Assert.That(Distance(w.Sim.Soldiers.PositionOf(0), Cell(260, 250)), Is.LessThan(0.01));
            Assert.That(Distance(w.Sim.Soldiers.PositionOf(2), w.Sim.Formations!.SlotOf(2)), Is.LessThan(0.5));
        }

        // Rivière d'eau profonde de 20 m d'est en ouest, franchie par un pont (route) de 4 m de large.
        private static TacticalMap River()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 0, 240, 511, 259);
            for (int y = 240; y < 260; y++)
            {
                for (int x = 254; x < 258; x++)
                {
                    map.Grounds[y * map.Width + x] = GroundType.Road;
                }
            }
            return map;
        }

        [Test]
        public void Pont_LigneQuiTraverse_PasseEnColonneSansSEtirerEtTousArrivent()
        {
            World w = Squad(River(), 8);
            w.Formation(0, FormationShape.Line);
            w.Move(0, Cell(256, 320));
            bool column = false;
            for (int t = 0; t < TicksPerSecond * 150; t++)
            {
                w.Run(1);
                FVec2 leader = w.Sim.Soldiers.PositionOf(0);
                if (leader.Y > (Fix)242 && leader.Y < (Fix)258)
                {
                    Assert.That(w.Sim.Formations!.EffectiveShapeOf(0), Is.EqualTo(FormationShape.Column), $"tick {t} : chef sur le pont");
                    column = true;
                }
                if (leader.Y > (Fix)300)
                {
                    Assert.That(w.Sim.Formations!.EffectiveShapeOf(0), Is.EqualTo(FormationShape.Line), "ligne reprise après le pont");
                }
            }
            Assert.That(column, Is.True, "le chef est passé sur le pont");
            Assert.That(w.Sim.Formations!.ShapeOf(0), Is.EqualTo(FormationShape.Line), "la formation choisie ne change pas");
            for (int k = 0; k < 8; k++)
            {
                Assert.That(w.Sim.Soldiers.PositionOf(k).Y, Is.GreaterThan((Fix)300), $"soldat {k} a traversé");
            }
        }

        [Test]
        public void RouteEtroite_EntreDeuxObstacles_Colonne_TerrainOuvert_Ligne()
        {
            TacticalMap map = NavigationTests.Grass();
            NavigationTests.Wall(map, 0, 200, 252, 280); // chemin creux de 3 m entre deux obstacles
            NavigationTests.Wall(map, 256, 200, 511, 280);
            World w = Squad(map);
            w.Formation(0, FormationShape.Wedge);
            w.Run(2);
            Assert.That(w.Sim.Formations!.EffectiveShapeOf(0), Is.EqualTo(FormationShape.Wedge), "terrain ouvert");
            w.Move(0, Cell(254, 300));
            bool column = false;
            for (int t = 0; t < TicksPerSecond * 120; t++)
            {
                w.Run(1);
                FVec2 leader = w.Sim.Soldiers.PositionOf(0);
                if (leader.Y > (Fix)205 && leader.Y < (Fix)275)
                {
                    Assert.That(w.Sim.Formations!.EffectiveShapeOf(0), Is.EqualTo(FormationShape.Column), $"tick {t}");
                    column = true;
                }
            }
            Assert.That(column, Is.True);
            for (int k = 0; k < 5; k++)
            {
                Assert.That(w.Sim.Soldiers.PositionOf(k).Y, Is.GreaterThan((Fix)280), $"soldat {k} est sorti du chemin");
            }
        }

        [Test]
        public void Ordre_FormationInvalide_IgnoreSansException()
        {
            World w = Squad(NavigationTests.Grass());
            var invalid = new[]
            {
                new Command(0, 0, 0, SquadFormations.OrderType, -1, (long)FormationShape.Line, 0, 0),  // escouade négative
                new Command(0, 0, 1, SquadFormations.OrderType, 999999, (long)FormationShape.Line, 0, 0), // hors capacité
                new Command(0, 0, 2, SquadFormations.OrderType, 0, 42, 0, 0),                         // forme inconnue
            };
            Assert.DoesNotThrow(() => w.Sim.Tick(invalid));
            Assert.That(w.Sim.Formations!.ShapeOf(0), Is.EqualTo(FormationShape.None));
        }

        [Test]
        public void Formation_Retiree_ChacunResteSurPlace()
        {
            World w = Squad(NavigationTests.Grass());
            w.Formation(0, FormationShape.Line);
            w.Move(0, Cell(256, 200));
            w.Run(TicksPerSecond * 10);
            w.Formation(0, FormationShape.None);
            w.Run(1);
            FVec2[] at = new FVec2[5];
            for (int k = 1; k < 5; k++)
            {
                at[k] = w.Sim.Soldiers.PositionOf(k);
            }
            w.Run(TicksPerSecond * 5);
            for (int k = 1; k < 5; k++)
            {
                Assert.That(Distance(w.Sim.Soldiers.PositionOf(k), at[k]), Is.LessThan(0.5), $"rang {k} ne suit plus");
            }
        }

        private static ulong[] Play(int saveAt)
        {
            World w = Squad(River(), 10);
            for (int k = 0; k < 4; k++)
            {
                w.Add(1, 300 + k, 150);
            }
            w.Formation(0, FormationShape.Wedge);
            w.Formation(1, FormationShape.Dispersed);
            w.Move(0, Cell(256, 300));
            w.Move(11, Cell(320, 200), Gait.Run);
            var hashes = new ulong[600];
            for (int t = 0; t < hashes.Length; t++)
            {
                if (t == saveAt)
                {
                    var ms = new MemoryStream();
                    w.Sim.Save(ms);
                    ms.Position = 0;
                    w.Sim.Load(ms);
                }
                w.Runner.Step();
                hashes[t] = w.Sim.Hash();
            }
            return hashes;
        }

        [Test]
        public void Hash_DeuxExecutions_IdentiquesEtApresSnapshot()
        {
            ulong[] reference = Play(-1);
            Assert.That(Play(-1), Is.EqualTo(reference));
            Assert.That(Play(250), Is.EqualTo(reference), "snapshot au milieu de la marche");
        }

        [Test]
        public void Tick_FormationEnMarche_AucuneAllocation()
        {
            World w = Squad(NavigationTests.Grass(), 10);
            w.Formation(0, FormationShape.Wedge);
            w.Move(0, Cell(256, 450));
            w.Run(TicksPerSecond * 10);
            long before = GC.GetAllocatedBytesForCurrentThread();
            w.Run(100);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }
    }
}
