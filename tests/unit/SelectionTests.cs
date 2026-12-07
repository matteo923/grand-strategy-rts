// T-S3-06 : tests d'acceptation de la sélection et de l'interface, écrits depuis la spécification du ticket : sélection au
// cadre, double-clic pour le même type, groupes Ctrl+1 à Ctrl+9, clic droit pour ordonner, tracé des chemins, aperçu du
// trajet. Logique pure de Game.Presentation.Selection (sans UnityEngine), branchée sur la vraie simulation de T-S3-05.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Selection;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class SelectionTests
    {
        private static readonly IJsonReader Reader = new StrictJsonReader();

        // Projection de test : 10 pixels par mètre, sans rotation.
        private const float PxPerMetre = 10f;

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

        private static SelectionSettings Settings()
        {
            string path = Path.Combine(Root(), "data", SelectionSettings.DataPath);
            return SelectionSettings.Load(Reader.Parse(File.ReadAllText(path), path), SelectionSettings.DefaultId);
        }

        private static Fix F(double v) => Fix.FromRaw((long)Math.Round(v * 4294967296.0));

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static FVec2 At(double x, double y) => new FVec2(F(x), F(y));

        private sealed class World
        {
            private readonly CommandQueue _queue = new CommandQueue();
            private int _sequence;

            public World(bool house = false, bool wall = false)
            {
                var map = new TacticalMap(512, 512);
                map.Grounds.Fill(GroundType.Grass);
                if (wall)
                {
                    // Mur infranchissable (eau profonde) en x = 100, de y = 60 à 140 : le chemin doit le contourner.
                    for (int y = 60; y <= 140; y++)
                    {
                        map.Grounds[(y * 512) + 100] = GroundType.DeepWater;
                    }
                }
                if (house)
                {
                    Buildings = new BuildingLayer(BuildingDefinition.Load(Reader, PropDataTests.Buildings, "buildings.json"), 2);
                    House = Buildings.Add(0, At(200, 200), Fix.Zero); // x 200..208, y 200..206
                }
                Movement = MovementRules.Load(Reader, RepoFile("data", "base", "units", "movement.json"), "movement.json",
                    RepoFile("data", "base", "units", "roles.json"), "roles.json");
                Soldiers = new Soldiers(64);
                var layers = new DerivedLayers(map, null, Buildings);
                Move = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), Movement);
                Grid = new NavGrid(map, layers, Array.Empty<byte>(), Movement);
                Nav = new Navigator(Soldiers, Move, Grid,
                    NavigationRules.Load(Reader, RepoFile("data", "base", "units", "navigation.json"), "navigation.json"));
                Form = new Formations(Soldiers, Move, Grid, Movement,
                    FormationRules.Load(Reader, RepoFile("data", "base", "units", "formations.json"), "formations.json"), 8);
                Orders = new Orders(Soldiers, Move, Nav, Form, Grid, Buildings,
                    OrderRules.Load(Reader, RepoFile("data", "base", "units", "orders.json"), "orders.json"));
                Screen = new ScreenPositions(64);
                Selection = new SelectionModel(Soldiers, Screen, Settings());
                Planner = new OrderPlanner(Soldiers, Form, Grid, Buildings, Settings());
            }

            public BuildingLayer? Buildings { get; }
            public int House { get; } = -1;
            public MovementRules Movement { get; }
            public Soldiers Soldiers { get; }
            public SoldierMovement Move { get; }
            public NavGrid Grid { get; }
            public Navigator Nav { get; }
            public Formations Form { get; }
            public Orders Orders { get; }
            public ScreenPositions Screen { get; }
            public SelectionModel Selection { get; }
            public OrderPlanner Planner { get; }
            public long Tick { get; private set; }

            public int Add(double x, double y, string role = "role.rifleman")
            {
                int s = Soldiers.Add(1, 0, Movement.RoleIndexOf(role), At(x, y), Fix.Zero, 100);
                Project();
                return s;
            }

            public int[] Squad(double x, double y, int members)
            {
                var ids = new int[members + 1];
                ids[0] = Add(x, y, "role.squad_leader");
                for (int k = 1; k <= members; k++)
                {
                    ids[k] = Add(x - k, y);
                }
                Form.Create(ids, FormationKind.Line);
                return ids;
            }

            /// <summary>Projette chaque soldat vivant à l'écran (10 px/m), visible ; ce que fera la vue Unity à chaque image.</summary>
            public void Project()
            {
                for (int s = 0; s < Soldiers.Count; s++)
                {
                    FVec2 p = Soldiers.PositionOf(s);
                    Screen.Set(s, (float)D(p.X) * PxPerMetre, (float)D(p.Y) * PxPerMetre, true);
                }
            }

            public void Submit(ReadOnlySpan<Order> orders)
            {
                foreach (Order o in orders)
                {
                    _queue.Enqueue(o.ToCommand(Tick, 0, _sequence++));
                }
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Orders.Apply(_queue.TakeTick(Tick));
                    Nav.Step();
                    Form.Step();
                    Orders.Step();
                    Move.Step();
                    Tick++;
                }
                Project();
            }
        }

        private static float Px(double metres) => (float)metres * PxPerMetre;

        private static void Drag(SelectionModel sel, double x0, double y0, double x1, double y1, float time, bool additive = false)
        {
            sel.PointerDown(Px(x0), Px(y0));
            sel.PointerMove(Px(x1), Px(y1));
            sel.PointerUp(Px(x1), Px(y1), time, additive);
        }

        private static void Click(SelectionModel sel, double x, double y, float time, bool additive = false)
        {
            sel.PointerDown(Px(x), Px(y));
            sel.PointerUp(Px(x), Px(y), time, additive);
        }

        [Test]
        public void Settings_ValeursLues()
        {
            SelectionSettings s = Settings();
            Assert.That(s.DragThresholdPx, Is.GreaterThan(0f));
            Assert.That(s.DoubleClickSeconds, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(s.DoubleClickPx, Is.GreaterThan(0f));
            Assert.That(s.PickRadiusPx, Is.GreaterThan(0f));
            Assert.That(s.RetreatEdgeInset, Is.GreaterThan(Fix.Zero));
            Assert.That(SelectionModel.GroupCount, Is.EqualTo(9), "groupes Ctrl+1 à Ctrl+9");
        }

        [Test]
        public void Cadre_SelectionneLesSoldatsVivantsEtVisiblesDuCadre()
        {
            var w = new World();
            int a = w.Add(10, 10), b = w.Add(12, 14), c = w.Add(30, 30), dead = w.Add(11, 11), hidden = w.Add(13, 12);
            w.Soldiers.ApplyDamage(dead, 1000);
            w.Screen.Set(hidden, Px(13), Px(12), false);

            w.Selection.PointerDown(Px(5), Px(5));
            w.Selection.PointerMove(Px(20), Px(20));
            Assert.That(w.Selection.IsDragging, Is.True, "cadre tracé pendant le glissé");
            w.Selection.PointerUp(Px(20), Px(20), 1f, false);

            Assert.That(w.Selection.IsDragging, Is.False);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a, b }));
            Assert.That(w.Selection.IsSelected(c), Is.False);

            // Cadre tracé dans l'autre sens, avec Maj : ajout à la sélection courante.
            Drag(w.Selection, 35, 35, 25, 25, 2f, additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a, b, c }));

            // Nouveau cadre sans Maj : remplace.
            Drag(w.Selection, 25, 25, 35, 35, 3f);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { c }));
        }

        [Test]
        public void Clic_SousLeSeuilDeGlisse_PrendLeSoldatLePlusProche()
        {
            var w = new World();
            int a = w.Add(10, 10), b = w.Add(11, 10);
            w.Selection.PointerDown(Px(10.9), Px(10));
            w.Selection.PointerMove(Px(10.9) + 1f, Px(10)); // 1 px : sous le seuil, ce n'est pas un cadre
            Assert.That(w.Selection.IsDragging, Is.False);
            w.Selection.PointerUp(Px(10.9) + 1f, Px(10), 1f, false);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { b }));
            Assert.That(w.Selection.Pick(Px(10.1), Px(10)), Is.EqualTo(a));
            Assert.That(w.Selection.Pick(Px(50), Px(50)), Is.EqualTo(-1), "rien sous le curseur");
        }

        [Test]
        public void Clic_DansLeVide_VideLaSelection_SaufAvecMaj()
        {
            var w = new World();
            int a = w.Add(10, 10), b = w.Add(20, 10);
            Click(w.Selection, 10, 10, 1f);
            Click(w.Selection, 50, 50, 3f, additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a }), "Maj dans le vide : rien ne change");
            Click(w.Selection, 20, 10, 5f, additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a, b }), "Maj + clic : ajout");
            Click(w.Selection, 10, 10, 7f, additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { b }), "Maj + clic sur un sélectionné : retrait");
            Click(w.Selection, 50, 50, 9f);
            Assert.That(w.Selection.Selected.Length, Is.Zero);
        }

        [Test]
        public void DoubleClic_SelectionneLesSoldatsVisiblesDuMemeType()
        {
            var w = new World();
            int r1 = w.Add(10, 10), r2 = w.Add(40, 10), mg = w.Add(20, 10, "role.machine_gunner"), r3 = w.Add(60, 60);
            int rDead = w.Add(70, 70), rHidden = w.Add(80, 80);
            w.Soldiers.ApplyDamage(rDead, 1000);
            w.Screen.Set(rHidden, Px(80), Px(80), false);
            float dc = Settings().DoubleClickSeconds;

            Click(w.Selection, 10, 10, 1f);
            Click(w.Selection, 10, 10, 1f + (dc * 0.5f));
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { r1, r2, r3 }), "tous les fusiliers visibles et vivants");
            Assert.That(w.Selection.IsSelected(mg), Is.False);

            // Trop lent : deux clics simples.
            Click(w.Selection, 20, 10, 10f);
            Click(w.Selection, 20, 10, 10f + (dc * 2f));
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { mg }));

            // Deuxième clic sur un autre soldat : clic simple.
            Click(w.Selection, 10, 10, 20f);
            Click(w.Selection, 40, 10, 20f + (dc * 0.5f));
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { r2 }));

            // Double-clic avec Maj : ajout du type à la sélection.
            Click(w.Selection, 20, 10, 30f, additive: true);
            Click(w.Selection, 20, 10, 30f + (dc * 0.5f), additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { r2, mg }));
        }

        [Test]
        public void Groupes_Ctrl1aCtrl9_AssigneEtRappelle()
        {
            var w = new World();
            int a = w.Add(10, 10), b = w.Add(20, 10), c = w.Add(30, 10);
            Click(w.Selection, 10, 10, 1f);
            Click(w.Selection, 20, 10, 3f, additive: true);
            w.Selection.AssignGroup(1);
            Click(w.Selection, 30, 10, 5f);
            w.Selection.AssignGroup(9);
            Assert.That(w.Selection.GroupSize(1), Is.EqualTo(2));
            Assert.That(w.Selection.GroupSize(9), Is.EqualTo(1));
            Assert.That(w.Selection.GroupSize(5), Is.Zero);

            w.Selection.RecallGroup(1, additive: false);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a, b }));
            w.Selection.RecallGroup(9, additive: true);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { a, b, c }));

            // Réassigner remplace ; un groupe vide rappelé vide la sélection (sans Maj).
            Click(w.Selection, 30, 10, 7f);
            w.Selection.AssignGroup(1);
            w.Selection.RecallGroup(1, additive: false);
            Assert.That(w.Selection.Selected.ToArray(), Is.EqualTo(new[] { c }));
            w.Selection.RecallGroup(5, additive: false);
            Assert.That(w.Selection.Selected.Length, Is.Zero);

            // Un mort quitte la sélection et les groupes.
            w.Selection.RecallGroup(9, additive: false);
            w.Soldiers.ApplyDamage(c, 1000);
            w.Selection.PruneDead();
            Assert.That(w.Selection.Selected.Length, Is.Zero);
            Assert.That(w.Selection.GroupSize(9), Is.Zero);

            Assert.Throws<ArgumentOutOfRangeException>(() => w.Selection.AssignGroup(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Selection.RecallGroup(10, false));
        }

        [Test]
        public void ClicDroit_UnOrdreParUnite_AuChefDeChaqueFormation()
        {
            var w = new World();
            int[] s1 = w.Squad(20, 20, 4), s2 = w.Squad(20, 30, 4);
            int lone = w.Add(40, 40);
            Drag(w.Selection, 10, 10, 45, 45, 1f);
            Assert.That(w.Selection.Selected.Length, Is.EqualTo(11));

            var orders = new Order[16];
            int n = w.Planner.RightClick(w.Selection.Selected, At(100, 100), -1, OrderKind.Move, false, orders);
            Assert.That(n, Is.EqualTo(3), "deux escouades et un isolé");
            Assert.That(orders[0], Is.EqualTo(Order.Move(w.Soldiers.UidOf(s1[0]), At(100, 100), false)));
            Assert.That(orders[1], Is.EqualTo(Order.Move(w.Soldiers.UidOf(s2[0]), At(100, 100), false)));
            Assert.That(orders[2], Is.EqualTo(Order.Move(w.Soldiers.UidOf(lone), At(100, 100), false)));

            // Un seul membre sélectionné : l'ordre va au chef de sa formation ; Maj : en file.
            Click(w.Selection, 18, 20, 5f);
            n = w.Planner.RightClick(w.Selection.Selected, At(60, 60), -1, OrderKind.Move, true, orders);
            Assert.That(n, Is.EqualTo(1));
            Assert.That(orders[0], Is.EqualTo(Order.Move(w.Soldiers.UidOf(s1[0]), At(60, 60), true)));

            // Rien de sélectionné, ou point hors carte : aucun ordre.
            w.Selection.Clear();
            Assert.That(w.Planner.RightClick(w.Selection.Selected, At(60, 60), -1, OrderKind.Move, false, orders), Is.Zero);
            Click(w.Selection, 40, 40, 9f);
            Assert.That(w.Planner.RightClick(w.Selection.Selected, At(-1, 60), -1, OrderKind.Move, false, orders), Is.Zero);
        }

        [Test]
        public void ClicDroit_VerbesArmes_Batiment_Soldat()
        {
            var w = new World(house: true);
            int[] squad = w.Squad(150, 150, 3);
            int other = w.Add(170, 150);
            int leaderUid = w.Soldiers.UidOf(squad[0]);
            Drag(w.Selection, 140, 140, 155, 155, 1f);
            var orders = new Order[8];

            w.Planner.RightClick(w.Selection.Selected, At(160, 150), -1, OrderKind.MoveFast, false, orders);
            Assert.That(orders[0], Is.EqualTo(Order.MoveFast(leaderUid, At(160, 150), false)));
            w.Planner.RightClick(w.Selection.Selected, At(160, 150), -1, OrderKind.Sneak, false, orders);
            Assert.That(orders[0], Is.EqualTo(Order.Sneak(leaderUid, At(160, 150), false)));

            // Face : angle du chef vers le point, dans [0, 2 pi) (plein sud : 3 pi / 2).
            w.Planner.RightClick(w.Selection.Selected, At(150, 100), -1, OrderKind.Face, false, orders);
            Assert.That(orders[0].Kind, Is.EqualTo(OrderKind.Face));
            Assert.That(D(Fix.FromRaw(orders[0].B)), Is.EqualTo(3 * Math.PI / 2).Within(1e-3));

            // Clic droit sur un bâtiment : garnison, quel que soit le verbe armé.
            Assert.That(w.Planner.BuildingAt(At(204, 203)), Is.EqualTo(w.House));
            Assert.That(w.Planner.BuildingAt(At(199, 203)), Is.EqualTo(-1));
            w.Planner.RightClick(w.Selection.Selected, At(204, 203), -1, OrderKind.Move, false, orders);
            Assert.That(orders[0], Is.EqualTo(Order.Garrison(leaderUid, w.House, false)));

            // Sur un soldat d'une autre unité : suivre ; sur un soldat de la sélection : simple déplacement.
            w.Planner.RightClick(w.Selection.Selected, At(170, 150), other, OrderKind.Move, false, orders);
            Assert.That(orders[0], Is.EqualTo(Order.Follow(leaderUid, w.Soldiers.UidOf(other), false)));
            w.Planner.RightClick(w.Selection.Selected, At(149, 150), squad[1], OrderKind.Move, false, orders);
            Assert.That(orders[0], Is.EqualTo(Order.Move(leaderUid, At(149, 150), false)));
        }

        [Test]
        public void OrdresImmediats_HoldEtRetraiteVersLeBordLePlusProche()
        {
            var w = new World();
            int a = w.Add(30, 200), b = w.Add(480, 260);
            Drag(w.Selection, 0, 0, 511, 511, 1f);
            var orders = new Order[4];
            Fix inset = Settings().RetreatEdgeInset;

            int n = w.Planner.Immediate(w.Selection.Selected, OrderKind.Retreat, false, orders);
            Assert.That(n, Is.EqualTo(2));
            Assert.That(orders[0], Is.EqualTo(Order.Retreat(w.Soldiers.UidOf(a), new FVec2(inset, F(200)))));
            Assert.That(orders[1], Is.EqualTo(Order.Retreat(w.Soldiers.UidOf(b), new FVec2((Fix)512 - inset, F(260)))));

            n = w.Planner.Immediate(w.Selection.Selected, OrderKind.Hold, true, orders);
            Assert.That(n, Is.EqualTo(2));
            Assert.That(orders[1], Is.EqualTo(Order.Hold(w.Soldiers.UidOf(b), true)));
            Assert.Throws<ArgumentException>(() => w.Planner.Immediate(w.Selection.Selected, OrderKind.Move, false, orders));
        }

        [Test]
        public void ClicDroit_DeBoutEnBout_LEscouadeArriveAuTickSuivantLOrdre()
        {
            var w = new World();
            int[] squad = w.Squad(20, 20, 4);
            Drag(w.Selection, 10, 10, 25, 25, 1f);
            var orders = new Order[8];
            int n = w.Planner.RightClick(w.Selection.Selected, At(60, 20), -1, OrderKind.Move, false, orders);
            w.Submit(orders.AsSpan(0, n));
            w.Run(1);
            Assert.That(w.Orders.CurrentOrderOf(squad[2]), Is.EqualTo(OrderKind.Move), "ordre appliqué au tick suivant");
            w.Run(20 * 60);
            Assert.That(D(w.Soldiers.PositionOf(squad[0]).X), Is.EqualTo(60).Within(1.0), "le chef est arrivé");
            Assert.That(w.Orders.CurrentOrderOf(squad[0]), Is.EqualTo(OrderKind.None));
        }

        [Test]
        public void Trace_PointsDePassageRestants_ContournentLeMur()
        {
            var w = new World(wall: true);
            int s = w.Add(80, 100);
            var orders = new Order[1];
            Click(w.Selection, 80, 100, 1f);
            w.Submit(orders.AsSpan(0, w.Planner.RightClick(w.Selection.Selected, At(120, 100), -1, OrderKind.Move, false, orders)));
            var route = new FVec2[64];

            Assert.That(PathTrace.Route(w.Soldiers, w.Nav, s, route), Is.EqualTo(1), "sans chemin : la position seule");
            for (int t = 0; t < 400 && w.Nav.StatusOf(s) != PathStatus.Found; t++)
            {
                w.Run(1);
            }
            w.Run(40);
            int n = PathTrace.Route(w.Soldiers, w.Nav, s, route);
            Assert.That(n, Is.GreaterThanOrEqualTo(3), "position + détour + but");
            Assert.That(route[0], Is.EqualTo(w.Soldiers.PositionOf(s)), "le tracé part du soldat");
            Assert.That(route[n - 1], Is.EqualTo(At(120, 100)), "et finit au but");
            bool detour = false;
            for (int k = 1; k < n - 1; k++)
            {
                detour |= D(route[k].Y) < 60 || D(route[k].Y) > 140;
            }
            Assert.That(detour, Is.True, "un point de passage contourne le mur");
            // Seuls les points restants : la longueur du tracé décroît pendant la marche.
            w.Run(20 * 45); // ~60 m : le premier virage est passé
            Assert.That(PathTrace.Route(w.Soldiers, w.Nav, s, route), Is.LessThan(n));
            Assert.That(PathTrace.PreviewStart(w.Soldiers, w.Nav, s, queued: true), Is.EqualTo(At(120, 100)),
                "aperçu avec Maj : depuis la fin du trajet en cours");
            Assert.That(PathTrace.PreviewStart(w.Soldiers, w.Nav, s, queued: false), Is.EqualTo(w.Soldiers.PositionOf(s)));

            w.Run(20 * 60);
            Assert.That(PathTrace.Route(w.Soldiers, w.Nav, s, route), Is.EqualTo(1), "arrivé : plus de tracé");
        }

        [Test]
        public void Apercu_ButAtteignableOuNon()
        {
            var w = new World(wall: true);
            Assert.That(PathTrace.IsReachable(w.Grid, At(50, 50)), Is.True);
            Assert.That(PathTrace.IsReachable(w.Grid, At(100.5, 100)), Is.False, "cellule d'eau profonde");
            Assert.That(PathTrace.IsReachable(w.Grid, At(-0.5, 10)), Is.False, "hors carte");
            Assert.That(PathTrace.IsReachable(w.Grid, At(512, 10)), Is.False, "hors carte");
        }

        [Test]
        public void Executants_UnParUnite_SansDoublonNiMort()
        {
            var w = new World();
            int[] squad = w.Squad(20, 20, 3);
            int lone = w.Add(40, 40), dead = w.Add(41, 41);
            w.Soldiers.ApplyDamage(dead, 1000);
            Drag(w.Selection, 10, 10, 45, 45, 1f);
            var exec = new int[8];
            int n = w.Planner.Executors(w.Selection.Selected, exec);
            Assert.That(exec.AsSpan(0, n).ToArray(), Is.EqualTo(new[] { squad[0], lone }));
            // Chef tué : le suivant prend le commandement.
            w.Soldiers.ApplyDamage(squad[0], 1000);
            n = w.Planner.Executors(new[] { squad[2] }, exec);
            Assert.That(exec.AsSpan(0, n).ToArray(), Is.EqualTo(new[] { squad[1] }));
        }

        [Test]
        public void Isolement_LogiquePureSansUnityEngine()
        {
            string dir = Path.Combine(Root(), "unity", "Assets", "Game.Presentation", "Selection");
            Assert.That(File.Exists(Path.Combine(dir, "Game.Presentation.Selection.asmdef")), Is.True);
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                if (Path.GetFileName(file) == "SelectionController.cs")
                {
                    continue; // seul composant Unity
                }
                Assert.That(File.ReadAllText(file), Does.Not.Match(@"using\s+UnityEngine|UnityEngine\."), file);
            }
        }
    }
}
