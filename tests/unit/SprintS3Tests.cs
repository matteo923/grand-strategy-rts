// Clôture du sprint S3 : tests d'acceptation du sprint, écrits depuis la spécification (roadmap, ch. 6, S3), sur la
// simulation d'infanterie complète (navigation, formations, ordres, mouvement) et la carte de la démo (vallonné, graine
// 1933), là où les tests des tickets mesurent chaque système seul sur carte plate.
// « 300 soldats en mouvement : tick sous 1,5 ms ; 100 % des chemins trouvés sur 1 000 paires aléatoires (voir
// NavigationTests) ; aucun chevauchement durable supérieur à 0,3 m ; hash identique sur deux exécutions. »
// Objectif : « 40 soldats en 4 escouades […] traversent la carte en contournant les obstacles ».
// S3_TICKS règle la durée des scénarios de 300 soldats (300 ticks = 15 s par défaut dans tools/check, 2 400 dans
// tools/test-sprint-s3.sh) ; le chrono joue toujours au moins 600 ticks (attente des champs de flux comprise).
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Core.Data;
using Core.Math;
using Core.Sim;
using NUnit.Framework;
using Sim.Tactical.Debug;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SprintS3Tests
    {
        private const int TicksPerSecond = 20;

        private static GeneratedMap? _generated;
        private static OverlayScene? _scene;

        private static int Ticks()
        {
            string? env = Environment.GetEnvironmentVariable("S3_TICKS");
            return env != null && int.TryParse(env, out int n) && n >= 200 ? n : 300;
        }

        private static double Meters(Fix f) => f.Raw / 4294967296.0;

        private static double Distance(FVec2 a, FVec2 b) => Math.Sqrt(Meters(FVec2.DistanceSquared(a, b)));

        /// <summary>Carte de la démo (TerrainDemo : vallonné, graine 1933), générée une fois pour la classe.</summary>
        private static OverlayScene Scene(out GeneratedMap generated)
        {
            if (_scene == null)
            {
                DataRegistry<RegionProfile> profiles = RegionProfile.Load(new StrictJsonReader(),
                    NavigationTests.RepoFile("data", "base", "map", "region_profiles.json"), "p.json");
                DataRegistry<PropDefinition> props = PropDefinition.Load(new StrictJsonReader(),
                    NavigationTests.RepoFile("data", "base", "props", "props.json"), "props.json");
                DebugOverlayStyle style = DebugOverlayStyle.Load(new StrictJsonReader(),
                    NavigationTests.RepoFile("data", "base", "render", "debug_overlays.json"), "debug_overlays.json");
                _generated = MapGenerator.Generate(profiles[profiles.IndexOf("region_profile.hilly")], 1933);
                _scene = new OverlayScene(_generated, props, style);
            }
            generated = _generated!;
            return _scene;
        }

        private sealed class World
        {
            private int _sequence;

            public World(int capacity)
            {
                OverlayScene scene = Scene(out GeneratedMap generated);
                Movement = NavigationTests.Movement();
                Sim = new InfantrySimulation(scene.Map, scene.Layers, generated.Woods, Movement, capacity,
                    NavigationTests.Rules(), FormationTests.Rules(), OrderTests.Rules(), generated.Houses.ToArray());
                Runner = new SimRunner(Sim, new CommandQueue(), TicksPerSecond);
            }

            public MovementRules Movement { get; }

            public InfantrySimulation Sim { get; }

            public SimRunner Runner { get; }

            public int Seq => _sequence++;

            public long Next => Sim.CurrentTick + 1;

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Runner.Step();
                }
            }

            /// <summary>Cellule franchissable la plus proche de (x, y), en carrés concentriques.</summary>
            public FVec2 FreeCell(int x, int y)
            {
                for (int r = 0; r < 64; r++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r && Sim.IsPassableCell(x + dx, y + dy))
                            {
                                return NavigationTests.Cell(x + dx, y + dy);
                            }
                        }
                    }
                }
                throw new InvalidOperationException($"aucune cellule libre près de ({x}, {y})");
            }

            public int LeaderOf(int squad)
            {
                for (int i = 0; i < Sim.Soldiers.Count; i++)
                {
                    if (Sim.Soldiers.SquadOf(i) == squad && !Sim.Soldiers.IsDead(i))
                    {
                        return i;
                    }
                }
                return -1;
            }

            /// <summary>Formation puis ordre de déplacement au chef de l'escouade (les membres suivent leurs emplacements).</summary>
            public void Order(int squad, FormationShape shape, FVec2 goal, Gait gait)
            {
                Runner.Queue.Enqueue(SquadFormations.Order(Next, 0, Seq, squad, shape));
                Runner.Queue.Enqueue(InfantryCommands.Move(Next, 0, Seq, Sim.Soldiers.UidOf(LeaderOf(squad)), goal, gait));
            }

            public ulong Hash() => Sim.Hash();
        }

        private static readonly FormationShape[] Shapes =
        {
            FormationShape.Line, FormationShape.Column, FormationShape.Wedge, FormationShape.Echelon, FormationShape.Dispersed,
        };

        /// <summary>
        /// 300 soldats en 30 escouades de 10 (chef, mitrailleur, 8 fusiliers), en deux blocs face à face de part et d'autre
        /// du centre de la carte ; chaque escouade traverse vers la place symétrique de l'autre bloc (les blocs se croisent),
        /// une sur deux à la course. <paramref name="formed"/> : les cinq formes en rotation, ordre au chef ; sinon chaque
        /// soldat reçoit son propre <c>Move</c> (groupes de plus de 8 : champs de flux).
        /// </summary>
        private static World Moving300(bool formed)
        {
            var w = new World(300);
            int leader = w.Movement.RoleIndexOf("role.squad_leader");
            int heavy = w.Movement.RoleIndexOf("role.machine_gunner");
            int rifle = w.Movement.RoleIndexOf("role.rifleman");
            var goals = new FVec2[300];
            for (int q = 0; q < 30; q++)
            {
                bool west = q < 15;
                int k = q % 15;
                int x = (west ? 150 : 362) + (k % 3 - 1) * 24, y = 180 + (k / 3) * 36;
                int gx = (west ? 362 : 150) + (k % 3 - 1) * 24;
                for (int m = 0; m < 10; m++)
                {
                    int dx = (m % 5) * 2 - 4, dy = (m / 5) * 2;
                    FVec2 at = w.FreeCell(x + dx, y + dy);
                    int s = w.Sim.Soldiers.Add(1, q, m == 0 ? leader : m == 1 ? heavy : rifle, at, Fix.Zero, 100);
                    goals[s] = w.FreeCell(gx + dx, y + dy);
                }
            }
            for (int s = 0; s < 300; s++)
            {
                int q = w.Sim.Soldiers.SquadOf(s);
                Gait gait = q % 2 == 0 ? Gait.Walk : Gait.Run;
                if (!formed)
                {
                    w.Runner.Queue.Enqueue(InfantryCommands.Move(w.Next, 0, w.Seq, w.Sim.Soldiers.UidOf(s), goals[s], gait));
                }
                else if (w.LeaderOf(q) == s)
                {
                    w.Order(q, Shapes[q % Shapes.Length], goals[s], gait);
                }
            }
            return w;
        }

        /// <summary>Soldats en route : un ordre en cours ou une destination (l'attente d'un chemin ou d'un champ de flux compte).</summary>
        private static int MovingCount(World w)
        {
            int n = 0;
            for (int i = 0; i < w.Sim.Soldiers.Count; i++)
            {
                n += w.Sim.Movement.HasDestination(i) || w.Sim.Orders.CurrentOf(i) != OrderKind.None ? 1 : 0;
            }
            return n;
        }

        /// <summary>Soldats qui ont bougé de plus de 1 cm depuis <paramref name="before"/>.</summary>
        private static int Walked(World w, FVec2[] before)
        {
            int n = 0;
            for (int i = 0; i < w.Sim.Soldiers.Count; i++)
            {
                n += Distance(before[i], w.Sim.Soldiers.PositionOf(i)) > 0.01 ? 1 : 0;
                before[i] = w.Sim.Soldiers.PositionOf(i);
            }
            return n;
        }

        // Le budget vaut pour la configuration livrée (Release) : tools/check compile en Debug (Fix non optimisé, environ
        // six fois plus lent), où la mesure est seulement affichée ; tools/test-sprint-s3.sh lance ce test en Release.
        private static bool Optimized =>
            !(typeof(InfantrySimulation).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled ?? false);

        [Test]
        public void Tick_300SoldatsEnMouvement_SousUneMillisecondeEtDemie()
        {
            // Meilleure de trois exécutions complètes en Release (le bruit de la machine ne fait que ralentir), comme
            // tools/perf.py ; une seule en Debug. La file de chemins saturée des premiers ticks reste dans la mesure.
            int ticks = Math.Max(600, Ticks());
            double best = double.MaxValue;
            int moving = 0;
            for (int r = 0; r < (Optimized ? 3 : 1); r++)
            {
                World w = Moving300(formed: false);
                w.Run(5); // chauffe (JIT)
                var before = new FVec2[300];
                var watch = Stopwatch.StartNew();
                for (int t = 0; t < ticks; t++)
                {
                    if (t == ticks - TicksPerSecond * 5)
                    {
                        Walked(w, before); // départ des 5 dernières secondes
                    }
                    w.Run(1);
                }
                watch.Stop();
                moving = Walked(w, before);
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds / ticks);
            }
            TestContext.WriteLine($"300 soldats, simulation complète ({(Optimized ? "Release" : "Debug")}) : {best:F3} ms par tick "
                + $"sur {ticks} ticks ; {moving} ont bougé pendant les 5 dernières secondes");
            Assert.That(moving, Is.GreaterThanOrEqualTo(270), "au moins 90 % des soldats encore en mouvement à la fin de la mesure");
            if (Optimized)
            {
                Assert.That(best, Is.LessThan(1.5));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Chevauchement_300SoldatsQuiSeCroisent_AucunDurableDePlusDe03m(bool formed)
        {
            World w = Moving300(formed);
            int n = w.Sim.Soldiers.Count;
            // Chevauchement > 0,3 m ⇔ distance entre centres < diamètre − 0,3 m (comparée au carré, en mètres).
            double limit = Math.Max(0, 2 * Meters(w.Movement.SeparationRadius) - 0.3), limit2 = limit * limit;
            var run = new int[n * n];
            var x = new double[n];
            var y = new double[n];
            int longest = 0;
            int ticks = Ticks();
            for (int t = 0; t < ticks; t++)
            {
                w.Run(1);
                for (int i = 0; i < n; i++)
                {
                    x[i] = Meters(w.Sim.Soldiers.PositionOf(i).X);
                    y[i] = Meters(w.Sim.Soldiers.PositionOf(i).Y);
                }
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        int p = i * n + j;
                        double dx = x[i] - x[j], dy = y[i] - y[j];
                        run[p] = dx * dx + dy * dy < limit2 ? run[p] + 1 : 0;
                        longest = Math.Max(longest, run[p]);
                    }
                }
            }
            TestContext.WriteLine($"plus long chevauchement > 0,3 m : {longest} ticks sur {ticks}");
            Assert.That(longest, Is.LessThanOrEqualTo(TicksPerSecond), "chevauchement > 0,3 m pendant plus d'une seconde");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Hash_300Soldats_DeuxExecutionsEtSnapshotEnCours_Identiques(bool formed)
        {
            int ticks = Ticks();
            World a = Moving300(formed);
            a.Run(ticks);
            World b = Moving300(formed);
            b.Run(ticks / 2);
            var ms = new MemoryStream();
            b.Sim.Save(ms);
            var c = new World(300); // monde vide : tout son état vient du snapshot pris en pleine marche
            ms.Position = 0;
            c.Sim.Load(ms);
            b.Run(ticks - ticks / 2);
            c.Run(ticks - ticks / 2);
            TestContext.WriteLine($"hash final S3 (formation {formed}) : {a.Hash():x16}");
            Assert.That(b.Hash(), Is.EqualTo(a.Hash()));
            Assert.That(c.Hash(), Is.EqualTo(a.Hash()));
        }

        // Rouge à la clôture de S3 (soldats coincés, aucun état « débloquer ») : vert depuis T-S3-08 (glissement le long des
        // obstacles, nouveau chemin après stuck_ticks de pas refusé, chemin de déblocage suivi point par point).
        [TestCase(false)]
        [TestCase(true)]
        public void Demo_40SoldatsEn4Escouades_TraversentLaCarteEnContournantLesObstacles(bool formed)
        {
            var w = new World(40);
            InfantryDemoSetup setup = InfantryDemoSetup.Load(new StrictJsonReader(),
                NavigationTests.RepoFile("data", "base", "units", "infantry_demo.json"), "infantry_demo.json", w.Movement);
            int center = Scene(out _).Map.Width / 2; // comme la démo : au centre de la carte
            Assert.That(setup.Spawn(w.Sim, center, center), Is.EqualTo(40));
            Assert.That(setup.Squads, Is.EqualTo(4));
            var goals = new FVec2[4];
            for (int s = 0; s < 4; s++)
            {
                goals[s] = w.FreeCell(456, 226 + s * 20); // 200 m vers l'est, jusqu'au bord de la carte
                if (formed)
                {
                    w.Order(s, Shapes[s], goals[s], Gait.Walk);
                }
            }
            for (int i = 0; i < 40 && !formed; i++)
            {
                // Sans formation : chacun son but, à 2 m d'écart autour de celui de l'escouade (pas dix sur un même point).
                int m = i % setup.SoldiersPerSquad;
                FVec2 g = goals[w.Sim.Soldiers.SquadOf(i)];
                FVec2 own = w.FreeCell((int)(g.X.Raw >> 32) - 4 + (m % 5) * 2, (int)(g.Y.Raw >> 32) + (m / 5) * 2);
                w.Runner.Queue.Enqueue(InfantryCommands.Move(w.Next, 0, w.Seq, w.Sim.Soldiers.UidOf(i), own, Gait.Walk));
            }
            // Borne du test, pas un chrono : ~250 m de chemin (détour par le nord) à ~1,1 m/s (chef à 0,9 × le mitrailleur), plus
            // les attentes de la formation ; 600 s (T-S3-08, au lieu des 300 s de la clôture, sans base).
            int limit = 600 * TicksPerSecond, t = 0, offGround = 0;
            for (; t < limit && (t < 40 || MovingCount(w) > 0); t++)
            {
                w.Run(1);
                for (int i = 0; i < 40; i++)
                {
                    FVec2 p = w.Sim.Soldiers.PositionOf(i);
                    offGround += w.Sim.IsPassableCell((int)(p.X.Raw >> 32), (int)(p.Y.Raw >> 32)) ? 0 : 1;
                }
            }
            for (int i = 0; i < 40; i++)
            {
                if (w.Sim.Orders.CurrentOf(i) != OrderKind.None || w.Sim.Movement.HasDestination(i))
                {
                    FVec2 p = w.Sim.Soldiers.PositionOf(i);
                    TestContext.WriteLine($"  en route : soldat {i} (escouade {w.Sim.Soldiers.SquadOf(i)}) en ({Meters(p.X):F1}, {Meters(p.Y):F1}), "
                        + $"ordre {w.Sim.Orders.CurrentOf(i)}, vitesse {Distance(default, w.Sim.Soldiers.VelocityOf(i)):F2} m/tick");
                }
            }
            // Arrivée : sans formation, chacun à 12 m (cohésion) du but de son escouade ; en formation, le chef à son but et
            // chaque membre à son emplacement (une colonne de 10 s'étire au-delà de 12 m : la cohésion de T-S3-04 se mesure entre
            // un soldat et son emplacement, T-S3-08 corrige le critère de la clôture).
            double worst = 0;
            for (int i = 0; i < 40; i++)
            {
                int s = w.Sim.Soldiers.SquadOf(i);
                FVec2 target = !formed || w.LeaderOf(s) == i ? goals[s] : w.Sim.Formations.SlotOf(i);
                worst = Math.Max(worst, Distance(w.Sim.Soldiers.PositionOf(i), target));
            }
            TestContext.WriteLine($"traversée de 200 m en {t / (double)TicksPerSecond:F1} s ; {MovingCount(w)} encore en route ; "
                + $"plus loin de son but{(formed ? " ou de son emplacement" : " d'escouade")} : {worst:F1} m");
            Assert.That(offGround, Is.Zero, "un soldat s'est tenu dans une cellule infranchissable");
            Assert.That(MovingCount(w), Is.Zero, "tous arrêtés avant 600 s");
            Assert.That(worst, Is.LessThanOrEqualTo(formed ? 1.0 : 12.0), formed ? "chef au but, membres à leur emplacement" : "chacun à 12 m du but de son escouade");
        }
    }
}
