using System.Collections.Generic;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Terrain;
using Sim.Tactical.Combat;
using Sim.Tactical.Debug;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Démo jouable de S3 (T-S3-07 partie a) : pose l'infanterie de <c>data/base/units/infantry_demo.json</c> au centre de
    /// la carte de <see cref="TerrainDemo"/>, fait tourner <see cref="InfantrySimulation"/> à 20 ticks/s par
    /// <see cref="SimRunner"/>, et l'affiche en boîtes colorées par escouade, interpolées entre deux ticks.
    /// Commandes : clic gauche glissé = sélection au cadre ; clic gauche sur un soldat = son escouade ; Maj = ajoute à la
    /// sélection ; clic droit = « aller à » (marche), double clic droit = course ; la formation garde ses écarts.
    /// Sélection (T-S3-06, <see cref="UnitSelection"/>) : double clic gauche = même rôle à l'écran ; Ctrl+1 à 9 enregistre un
    /// groupe, 1 à 9 le rappelle (Maj = ajout) ; tracé du chemin des sélectionnés, aperçu du trajet du premier jusqu'au curseur.
    /// Alt+1 à 5 : formation des escouades sélectionnées (ligne, colonne, coin, échelon, dispersion, T-S3-04) ; Alt+0 : aucune.
    /// Ordres (T-S3-05) : Ctrl + clic droit = Sneak (accroupi), Alt + clic droit = Face, Maj + clic droit = mis en file ;
    /// H = Hold, G = Garrison dans la maison sous le curseur, R = Retreat au point de départ, F = Follow le soldat sous le
    /// curseur. Un soldat accroupi (Sneak, garnison) est dessiné plus bas.
    /// Les ordres passent par des <see cref="Command"/> horodatées au tick courant (le prochain joué, T-S6-04 : en pause, joué à la reprise) : rien ici n'écrit l'état de simulation.
    /// Vue des soldats (T-S3-07) : capsules orientées, <see cref="TickClock"/> et <see cref="TickInterpolator"/> (60 images/s
    /// pour 20 ticks/s), <see cref="SoldierAnimator"/> (pas, course penchée, postures en fondu, chute puis corps gris).
    /// Visibilité (T-S4-02) : la première moitié des escouades est le camp 0 (le joueur), l'autre le camp 1 ; un soldat du
    /// camp 1 que le camp 0 ne repère pas (jauge non pleine, maintien de 3 s écoulé) est dessiné assombri.
    /// Tir (T-S4-03) : les deux camps sont écartés de <c>side_gap_m</c> (100 m) et armés selon le rôle ; ils se repèrent, visent
    /// et tirent seuls (à volonté). Chaque coup tiré trace un trait jaune du tireur à sa cible pendant quelques images ; un
    /// soldat tué tombe (gris), un blessé grave s'arrête. Modes de tir des sélectionnés : J à volonté, K riposte seulement,
    /// L ne pas tirer, O couvrir le secteur vers le curseur.
    /// </summary>
    [RequireComponent(typeof(TerrainDemo))]
    public sealed partial class SoldierDemoView : MonoBehaviour
    {
        // Ergonomie de la souris : présentation, pas des valeurs de jeu.
        private const float DragThresholdPx = 4f;
        private const float PickRadiusPx = 24f;
        private const float DoubleClickSeconds = 0.3f;
        private const float RayStepM = 0.5f;
        private const float RayMaxM = 3000f;
        private const int MaxTicksPerFrame = 5;
        private const float PathPieceM = 2f;
        private const ulong CombatSeed = 1; // graine du flux « tir » de la démo

        private InfantrySimulation _sim;
        private SimRunner _runner;
        private Sim.Tactical.Map.TacticalMap _map;
        private Vector3[] _current;
        private TickClock _clock;
        private TickInterpolator _view;
        private SoldierAnimator _animator;
        private SoldierAnimationSettings _anim;
        private Mesh _capsule;
        private UnitSelection _selection;
        private float[] _screenX;
        private float[] _screenY;
        private bool[] _alive;
        private bool[] _onScreen;
        private int[] _squads;
        private int[] _roles;
        private float _lastLeftClick = -1f;
        private int _lastPicked = -1;
        private FVec2[] _preview;
        private int _previewCount;
        private Vector3 _previewFrom;
        private int _previewCell = -1;
        private int _previewLeader = -1;
        private int _sequence;
        private Style _style;
        private Mesh _box;
        private Material _material;
        private Material _lineMaterial;
        private MaterialPropertyBlock _block;
        private bool _dragging;
        private Vector2 _dragStart;
        private float _lastRightClick = -1f;
        private int[] _houses;
        private FVec2 _retreat;
        private CommandBuffer _record;
        private readonly Dictionary<Color, Material> _byColor = new Dictionary<Color, Material>();

        private void Update()
        {
            if (_sim == null && !TryStart())
            {
                return;
            }
            bool controls = HandleControls(); // T-S6-08 : écran de remappage (F12), coupe ordres et sélection
            HandleSpeed(); // T-S6-04 : pause et ralenti avant de compter les ticks de l'image
            bool direct = HandleDirect(); // T-S6-01 : entrée du tick à venir, avant de jouer les ticks
            int ticks = _clock.Advance(Time.deltaTime);
            for (int t = 0; t < ticks; t++)
            {
                _runner.Step();
                ReadPositions(commit: true);
            }
            ObserveHud(); // T-S6-05 : fil d'événements et mini-carte, après les ticks
            ObserveLegibility(); // T-S6-07 : dernières positions ennemies connues, ligne de vue du trajet
            Animate(Time.deltaTime);
            RefreshUnits(Camera.main);
            if (!direct && !controls)
            {
                HandleSelection();
                HandleGroupsAndFormations();
                HandleOrders();
                HandleOrderKeys();
                HandleFireModeKeys();
                HandleAdvancedOrderKeys(); // T-S6-06
                UpdatePreview(Camera.main);
            }
            FollowControlled();
            Draw((float)_clock.Alpha);
        }

        // T-S3-07 : machine d'états d'animation pilotée par l'état de simulation (lecture seule).
        private void Animate(float dt)
        {
            Soldiers soldiers = _sim.Soldiers;
            float tickSeconds = (float)_clock.TickSeconds;
            for (int i = 0; i < _current.Length; i++)
            {
                _animator.Update(i, soldiers.StateOf(i), soldiers.PostureOf(i), _sim.Movement.GaitOf(i), _view.SpeedOf(i, tickSeconds), dt);
            }
        }

        private bool TryStart()
        {
            DebugOverlayView overlays = GetComponent<DebugOverlayView>();
            TerrainDemo terrain = GetComponent<TerrainDemo>();
            if (overlays == null || overlays.Scene == null || terrain.Generated == null)
            {
                return false; // carte pas encore générée
            }
            OverlayScene scene = overlays.Scene;
            _map = scene.Map;
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            var reader = new StrictJsonReader();
            string movementPath = Path.Combine(data, "base", "units", "movement.json");
            string rolesPath = Path.Combine(data, "base", "units", "roles.json");
            string setupPath = Path.Combine(data, "base", "units", "infantry_demo.json");
            string navigationPath = Path.Combine(data, "base", "units", "navigation.json");
            string formationsPath = Path.Combine(data, "base", "units", "formations.json");
            FormationRules formations = FormationRules.Load(reader, File.ReadAllText(formationsPath), formationsPath);
            NavigationRules navigation = NavigationRules.Load(reader, File.ReadAllText(navigationPath), navigationPath);
            MovementRules rules = MovementRules.Load(reader, File.ReadAllText(movementPath), movementPath,
                File.ReadAllText(rolesPath), rolesPath);
            InfantryDemoSetup setup = InfantryDemoSetup.Load(reader, File.ReadAllText(setupPath), setupPath, rules);
            _style = Style.Load(reader, Path.Combine(data, "base", "render", "soldier_style.json"));
            string ordersPath = Path.Combine(data, "base", "units", "orders.json");
            OrderRules orders = OrderRules.Load(reader, File.ReadAllText(ordersPath), ordersPath);
            string visibilityPath = Path.Combine(data, "base", "units", "visibility.json");
            VisibilityRules visibility = VisibilityRules.Load(reader, File.ReadAllText(visibilityPath), visibilityPath);
            string combatPath = Path.Combine(data, "base", "units", "combat.json");
            CombatRules combat = CombatRules.Load(reader, File.ReadAllText(combatPath), combatPath);
            string weaponsPath = Path.Combine(data, "base", "weapons", "weapons.json");
            Core.Data.DataRegistry<WeaponDefinition> weapons = WeaponDefinition.Load(reader, File.ReadAllText(weaponsPath), weaponsPath);
            string moralePath = Path.Combine(data, "base", "units", "morale.json"); // T-S4-05 : cloués couchés, replis, rupture
            MoraleRules morale = MoraleRules.Load(reader, File.ReadAllText(moralePath), moralePath);
            string woundsPath = Path.Combine(data, "base", "units", "wounds.json"); // T-S4-06 : blessés, médecins, évacuation
            WoundRules wounds = WoundRules.Load(reader, File.ReadAllText(woundsPath), woundsPath, rules);
            _houses = terrain.Generated.Houses.ToArray();
            _retreat = new FVec2((Fix)(_map.Width / 2), (Fix)(_map.Height / 2));
            // T-S4-04 : un point de couverture par arbre de la scène, puis un pli devant chaque soldat du camp 1 (retranché).
            _cover = new CoverPoints(combat, _map.Width, _map.Height, scene.Props.Count + setup.Total, scene.Props);
            _cover.AddProps();
            _sim = new InfantrySimulation(_map, scene.Layers, terrain.Generated.Woods, rules, setup.Total + setup.Squads, navigation,
                formations, orders, _houses, visibility, combat, weapons, CombatSeed, _cover, morale, wounds,
                DirectControlRules.Load(reader, File.ReadAllText(Path.Combine(data, "base", "units", "direct_control.json")),
                    "direct_control.json"), _fireOrderRules = FireOrderRules.Load(reader, File.ReadAllText(Path.Combine(data, "base", "units",
                    "fire_orders.json")), "fire_orders.json")); // T-S6-01 : F11 ; T-S6-06 : V, T, Y, B
            setup.Spawn(_sim, _map.Width / 2, _map.Height / 2, setup.SideGap);
            setup.Entrench(_sim, _cover);
            setup.DeployMedics(_sim); // après Entrench : pas de pli pour les médecins
            setup.Arm(_sim, weapons); // camps, armes par rôle, grenades des fusiliers, un tireur d'élite par camp (T-S4-07)
            setup.SetEvacuationPoints(_sim);
            _runner = new SimRunner(_sim, new CommandQueue(), SoldierMovement.TicksPerSecond);
            int n = _sim.Soldiers.Count;
            _current = new Vector3[n];
            string animationPath = Path.Combine(data, "base", "render", "soldier_animation.json");
            _anim = SoldierAnimationSettings.Load(reader, File.ReadAllText(animationPath), animationPath);
            _clock = new TickClock(SoldierMovement.TicksPerSecond, MaxTicksPerFrame);
            _view = new TickInterpolator(n, _anim.SnapDistanceM);
            _animator = new SoldierAnimator(n, _anim);
            _capsule = CapsuleMesh.Build();
            _selection = new UnitSelection(n);
            _screenX = new float[n];
            _screenY = new float[n];
            _alive = new bool[n];
            _onScreen = new bool[n];
            _squads = new int[n];
            _roles = new int[n];
            _preview = new FVec2[_style.PreviewMaxWaypoints];
            ReadPositions(commit: false);
            _box =SilhouetteMeshes.Box();
            _material = new Material(Shader.Find("GSR/Flat")) { enableInstancing = true };
            _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
            _block = new MaterialPropertyBlock();
            Camera.onPostRender += DrawSelectionBox;
            Camera.onPostRender += DrawBalance; // T-S4-08
            LoadControls(reader, data); // T-S6-08 : actions d'entrée et profil actif, avant toute lecture de touche
            LoadSpeed(reader, data); // T-S6-04
            LoadHud(reader, data, weapons, setup.HitPoints); // T-S6-05 : interface tactique
            LoadLegibility(reader, data); // T-S6-07 : aides de lisibilité
            return true;
        }

        private void OnDestroy()
        {
            Camera.onPostRender -= DrawSelectionBox;
            Camera.onPostRender -= DrawBalance;
            ReleaseSpeed();
        }

        /// <summary>
        /// Capture en mode batch (rien ne tourne en mode édition) : pose l'infanterie, envoie l'escouade 0 vers l'est en coin,
        /// joue <paramref name="ticks"/> ticks, cadre <paramref name="camera"/> sur les soldats et les dessine par un
        /// <see cref="CommandBuffer"/> attaché à la caméra. Rend faux si la carte n'est pas prête.
        /// </summary>
        public bool PrepareCapture(Camera camera, int ticks)
        {
            if (_sim == null && !TryStart())
            {
                return false;
            }
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < _current.Length; i++)
            {
                centroid += _current[i];
            }
            RefreshUnits(null);
            _selection.SelectMatching(0, _squads, _alive, add: false);
            centroid /= Mathf.Max(1, _current.Length);
            _runner.Queue.Enqueue(SquadFormations.Order(_sim.CurrentTick, 0, _sequence++, 0, FormationShape.Wedge)); // T-S3-04 : coin visible
            for (int i = 0; i < _current.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    var target = new FVec2(ToFix(_current[i].x + 15f), ToFix(_current[i].z + 6f));
                    _runner.Queue.Enqueue(InfantryCommands.Move(_sim.CurrentTick, 0, _sequence++, _sim.Soldiers.UidOf(i), target, Gait.Walk));
                }
                else if (_sim.Soldiers.SquadOf(i) == 1)
                {
                    // T-S3-05 : escouade 1 en Sneak vers le nord, accroupie (boîtes basses).
                    var target = new FVec2(ToFix(_current[i].x), ToFix(_current[i].z + 8f));
                    _runner.Queue.Enqueue(InfantryCommands.Sneak(_sim.CurrentTick, 0, _sequence++, _sim.Soldiers.UidOf(i), target));
                }
            }
            for (int t = 0; t < ticks; t++)
            {
                _runner.Step();
                ReadPositions(commit: true);
                Animate((float)_clock.TickSeconds); // T-S3-07 : poses de marche, de course et accroupies
            }
            ComputePreview(Leader(), centroid + new Vector3(-14f, 0f, 12f)); // T-S3-06 : aperçu du trajet visible
            camera.transform.position = centroid + new Vector3(0f, 22f, -26f);
            camera.transform.LookAt(centroid);
            var buffer = new CommandBuffer { name = "Soldats (capture)" };
            _record = buffer;
            Draw(1f);
            _record = null;
            camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, buffer);
            return true;
        }

        // Pose du tick courant : commit = nouveau tick pour l'interpolation, sinon mise en place (aucun mouvement).
        private void ReadPositions(bool commit)
        {
            Soldiers soldiers = _sim.Soldiers;
            for (int i = 0; i < _current.Length; i++)
            {
                FVec2 p = soldiers.PositionOf(i);
                Vector3 g = Ground(ToFloat(p.X), ToFloat(p.Y));
                _current[i] = g;
                float facing = ToFloat(soldiers.FacingOf(i));
                if (commit)
                {
                    _view.Commit(i, g.x, g.y, g.z, facing);
                }
                else
                {
                    _view.Reset(i, g.x, g.y, g.z, facing);
                }
            }
        }

        private Vector3 Ground(float x, float z)
        {
            int cx = Mathf.Clamp((int)x, 0, _map.Width - 1), cz = Mathf.Clamp((int)z, 0, _map.Height - 1);
            return new Vector3(x, _map.GetHeight(cx, cz) / 100f, z);
        }

        private static float ToFloat(Fix f) => f.Raw / 4294967296f;

        private static Fix ToFix(float f) => Fix.FromRaw((long)(f * 4294967296.0));

        // Positions à l'écran, vivants, escouades et rôles de chaque soldat, lus une fois par image pour UnitSelection.
        private void RefreshUnits(Camera camera)
        {
            for (int i = 0; i < _alive.Length; i++)
            {
                _alive[i] = !_sim.Soldiers.IsDead(i);
                _squads[i] = _sim.Soldiers.SquadOf(i);
                _roles[i] = _sim.Soldiers.RoleOf(i);
                Vector3 s = camera == null ? Vector3.zero : camera.WorldToScreenPoint(_current[i] + (Vector3.up * (_style.Height / 2f)));
                _screenX[i] = s.x;
                _screenY[i] = s.y;
                _onScreen[i] = _alive[i] && s.z > 0f && s.x >= 0f && s.y >= 0f && s.x <= Screen.width && s.y <= Screen.height;
            }
            _selection.Prune(_alive);
        }

        // T-S3-06 : glisser = cadre ; clic = escouade du soldat ; double-clic = même rôle à l'écran ; Maj = ajout.
        private void HandleSelection()
        {
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0) && !PointerOverHud()) // T-S6-05 : un clic sur l'interface n'atteint pas la carte
            {
                _dragStart = mouse;
                _dragging = true;
            }
            if (!_dragging || !Input.GetMouseButtonUp(0) || Camera.main == null)
            {
                return;
            }
            _dragging = false;
            bool add = Shift();
            if (Vector2.Distance(mouse, _dragStart) >= DragThresholdPx)
            {
                _selection.SelectBox(_dragStart.x, _dragStart.y, mouse.x, mouse.y, _screenX, _screenY, _onScreen, add);
                return;
            }
            int picked = UnitSelection.Pick(mouse.x, mouse.y, PickRadiusPx, _screenX, _screenY, _onScreen);
            bool twice = picked >= 0 && picked == _lastPicked && Time.unscaledTime - _lastLeftClick < DoubleClickSeconds;
            _lastLeftClick = Time.unscaledTime;
            _lastPicked = picked;
            if (picked < 0)
            {
                if (!add)
                {
                    _selection.Clear();
                }
            }
            else if (twice)
            {
                _selection.SelectMatching(_roles[picked], _roles, _onScreen, add);
            }
            else
            {
                _selection.SelectMatching(_squads[picked], _squads, _alive, add);
            }
        }

        // T-S3-06 : Ctrl+1 à 9 = enregistre le groupe, 1 à 9 = le rappelle (Maj = ajout). Alt+1 à 5 = formation des escouades
        // sélectionnées (T-S3-04, déplacées des chiffres seuls), Alt+0 = aucune.
        private void HandleGroupsAndFormations()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            for (int key = 0; key <= UnitSelection.GroupCount; key++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha0 + key))
                {
                    continue;
                }
                if (alt)
                {
                    if (key <= (int)FormationShape.Dispersed)
                    {
                        SendFormation((FormationShape)key);
                    }
                }
                else if (key > 0 && ctrl)
                {
                    _selection.AssignGroup(key);
                }
                else if (key > 0)
                {
                    _selection.RecallGroup(key, _alive, Shift());
                }
            }
        }

        private void SendFormation(FormationShape shape)
        {
            var squads = new SortedSet<int>();
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    squads.Add(_squads[i]);
                }
            }
            foreach (int squad in squads)
            {
                _runner.Queue.Enqueue(SquadFormations.Order(_sim.CurrentTick, 0, _sequence++, squad, shape));
            }
        }

        private static bool Shift() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // Premier soldat sélectionné vivant (indice croissant) : départ de l'aperçu du trajet ; −1 sans sélection.
        private int Leader()
        {
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    return i;
                }
            }
            return -1;
        }

        // T-S3-06 : aperçu du trajet du premier sélectionné jusqu'au curseur, recalculé quand la cellule visée ou ce soldat
        // change (budget de travail de soldier_style.json : jamais de pic de calcul) ; lecture seule de la simulation.
        private void UpdatePreview(Camera camera)
        {
            int leader = Leader();
            if (leader < 0 || camera == null || !RaycastGround(camera.ScreenPointToRay(Input.mousePosition), out Vector3 hit))
            {
                _previewCount = 0;
                _previewCell = -1;
                return;
            }
            int cell = ((int)hit.z * _map.Width) + (int)hit.x;
            if (cell != _previewCell || leader != _previewLeader)
            {
                ComputePreview(leader, hit);
                _previewCell = cell;
            }
        }

        private void ComputePreview(int leader, Vector3 target)
        {
            _previewLeader = leader;
            _previewCount = 0;
            if (leader < 0)
            {
                return;
            }
            float x = Mathf.Clamp(target.x, 0.5f, _map.Width - 0.5f), z = Mathf.Clamp(target.z, 0.5f, _map.Height - 0.5f);
            int found = _sim.PreviewPath(_sim.Soldiers.PositionOf(leader), new FVec2(ToFix(x), ToFix(z)), _style.PreviewWorkBudget, _preview);
            _previewCount = Mathf.Min(found, _preview.Length);
            _previewFrom = _current[leader];
            ComputePathSight(); // T-S6-07
        }

        private void HandleOrders()
        {
            if (!Input.GetMouseButtonDown(1) || Camera.main == null || PointerOverHud())
            {
                return;
            }
            bool run = Time.unscaledTime - _lastRightClick < DoubleClickSeconds;
            _lastRightClick = Time.unscaledTime;
            if (!RaycastGround(Camera.main.ScreenPointToRay(Input.mousePosition), out Vector3 target))
            {
                return;
            }
            var chosen = new List<int>();
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    chosen.Add(i);
                    centroid += _current[i];
                }
            }
            if (chosen.Count == 0)
            {
                return;
            }
            centroid /= chosen.Count;
            long tick = _sim.CurrentTick; // prochain tick joué, même en pause (T-S6-04)
            bool sneak = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool face = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            foreach (int i in chosen)
            {
                int uid = _sim.Soldiers.UidOf(i);
                float x = Mathf.Clamp(target.x + (_current[i].x - centroid.x), 0.5f, _map.Width - 0.5f);
                float z = Mathf.Clamp(target.z + (_current[i].z - centroid.z), 0.5f, _map.Height - 0.5f);
                var goal = new FVec2(ToFix(x), ToFix(z));
                Send(face ? InfantryCommands.Face(tick, 0, _sequence++, uid, new FVec2(ToFix(target.x), ToFix(target.z)))
                    : sneak ? InfantryCommands.Sneak(tick, 0, _sequence++, uid, goal)
                    : InfantryCommands.Move(tick, 0, _sequence++, uid, goal, run ? Gait.Run : Gait.Walk));
            }
        }

        // T-S3-05 : H = Hold, G = Garrison (maison sous le curseur), R = Retreat (point de départ), F = Follow (soldat sous le curseur).
        private void HandleOrderKeys()
        {
            bool hold = KeyDown(Act.Hold), garrison = KeyDown(Act.Garrison); // T-S6-08 : actions reconfigurables
            bool retreat = KeyDown(Act.Retreat), follow = KeyDown(Act.Follow);
            if (!hold && !garrison && !retreat && !follow)
            {
                return;
            }
            int house = -1, target = -1;
            Camera camera = Camera.main;
            if (garrison && camera != null && RaycastGround(camera.ScreenPointToRay(Input.mousePosition), out Vector3 hit))
            {
                house = NearestHouse(hit);
            }
            if (follow && camera != null)
            {
                target = UnitSelection.Pick(Input.mousePosition.x, Input.mousePosition.y, PickRadiusPx, _screenX, _screenY, _onScreen);
            }
            long tick = _sim.CurrentTick; // T-S6-04 : tick courant
            for (int i = 0; i < _alive.Length; i++)
            {
                if (!_selection.IsSelected(i))
                {
                    continue;
                }
                int uid = _sim.Soldiers.UidOf(i);
                if (hold)
                {
                    Send(InfantryCommands.Hold(tick, 0, _sequence++, uid));
                }
                else if (garrison && house >= 0)
                {
                    Send(InfantryCommands.Garrison(tick, 0, _sequence++, uid, house));
                }
                else if (retreat)
                {
                    Send(InfantryCommands.Retreat(tick, 0, _sequence++, uid, _retreat));
                }
                else if (follow && target >= 0 && target != i)
                {
                    Send(InfantryCommands.Follow(tick, 0, _sequence++, uid, _sim.Soldiers.UidOf(target)));
                }
            }
        }

        // Maj enfoncée : l'ordre est mis en file (T-S3-05).
        private void Send(Command command)
        {
            bool queued = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            _runner.Queue.Enqueue(queued ? InfantryCommands.Queued(command) : command);
        }

        private int NearestHouse(Vector3 p)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int h = 0; h + 3 < _houses.Length; h += 4)
            {
                float dx = Mathf.Max(_houses[h] - p.x, 0f, p.x - (_houses[h] + _houses[h + 2]));
                float dz = Mathf.Max(_houses[h + 1] - p.z, 0f, p.z - (_houses[h + 1] + _houses[h + 3]));
                float d = (dx * dx) + (dz * dz);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = h / 4;
                }
            }
            return best;
        }

        // Marche le long du rayon jusqu'à passer sous le relief (pas de collisionneur : aucun module physique requis).
        private bool RaycastGround(Ray ray, out Vector3 hit)
        {
            for (float t = 0f; t < RayMaxM; t += RayStepM)
            {
                Vector3 p = ray.GetPoint(t);
                if (p.x < 0f || p.z < 0f || p.x >= _map.Width || p.z >= _map.Height)
                {
                    continue;
                }
                if (p.y <= Ground(p.x, p.z).y)
                {
                    hit = p;
                    return true;
                }
            }
            hit = default;
            return false;
        }

        private void Draw(float alpha)
        {
            var size = new Vector3(_style.Width, _style.Height, _style.Width);
            var marker = new Vector3(_style.MarkerSize, 0.05f, _style.MarkerSize);
            for (int i = 0; i < _current.Length; i++)
            {
                _view.Sample(i, alpha, out float x, out float y, out float z, out float facing);
                var p = new Vector3(x, y, z);
                Color squad = _style.SquadColors[_sim.Soldiers.SquadOf(i) % _style.SquadColors.Length];
                if (_sim.Soldiers.IsDead(i))
                {
                    RgbColor d = _anim.DeadColor;
                    DrawSoldier(i, p, facing, Color.Lerp(squad, new Color32(d.R, d.G, d.B, 255), _animator.FallOf(i)), size);
                    continue;
                }
                if (_sim.Visibility.SideOf(i) != 0 && !_sim.Visibility.IsVisibleTo(0, i))
                {
                    continue; // T-S6-07 : ennemi non repéré caché ; sa dernière position connue s'estompe (DrawLegibility)
                }
                DrawSoldier(i, p, facing, _selection.IsSelected(i) ? _style.Selected : squad, size);
                if (_selection.IsSelected(i) && _sim.Navigation.HasGoal(i))
                {
                    // T-S3-06 : tracé du chemin restant (points de passage lissés de T-S3-03), destination au bout.
                    FVec2 d = _sim.Navigation.GoalOf(i);
                    Vector3 goal = Ground(ToFloat(d.X), ToFloat(d.Y)), from = p;
                    for (int k = 0; k < _sim.Navigation.WaypointCount(i); k++)
                    {
                        FVec2 w = _sim.Navigation.Waypoint(i, k);
                        Vector3 to = Ground(ToFloat(w.X), ToFloat(w.Y));
                        DrawPath(from, to, _style.Destination);
                        from = to;
                    }
                    DrawPath(from, goal, _style.Destination); // suivi par champ de flux : segment direct
                    DrawBox(Matrix4x4.TRS(goal, Quaternion.identity, marker), _style.Destination);
                }
            }
            DrawTracers(alpha);
            DrawSuppression(alpha);
            DrawWounds(alpha);
            DrawGrenades(alpha);
            DrawSquadIcons(alpha); // T-S4-08
            DrawCover();
            DrawFireOrders(); // T-S6-06
            DrawLegibility(); // T-S6-07 : marques des ennemis perdus de vue, ligne de vue du trajet
            if (_previewCount > 0)
            {
                // T-S3-06 : aperçu du trajet jusqu'au curseur (avant l'ordre).
                Vector3 from = _previewFrom;
                for (int k = 0; k < _previewCount; k++)
                {
                    Vector3 to = Ground(ToFloat(_preview[k].X), ToFloat(_preview[k].Y));
                    DrawPath(from, to, _style.Preview);
                    from = to;
                }
                DrawBox(Matrix4x4.TRS(from, Quaternion.identity, marker), _style.Preview);
            }
        }

        // Segment au sol, découpé en tronçons qui suivent le relief : boîtes allongées (aussi dans la capture CI).
        private void DrawPath(Vector3 a, Vector3 b, Color color)
        {
            float length = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / PathPieceM));
            Vector3 lift = Vector3.up * _style.PathWidth;
            Vector3 previous = a;
            for (int k = 1; k <= pieces; k++)
            {
                Vector3 flat = Vector3.Lerp(a, b, (float)k / pieces);
                Vector3 next = Ground(flat.x, flat.z);
                Vector3 delta = next - previous;
                if (delta.sqrMagnitude > 1e-6f)
                {
                    var scale = new Vector3(_style.PathWidth, _style.PathWidth, delta.magnitude);
                    DrawBox(Matrix4x4.TRS(((previous + next) * 0.5f) + lift, Quaternion.LookRotation(delta), scale), color);
                }
                previous = next;
            }
        }

        // T-S3-07 : capsule posée sur les pieds, tournée vers l'orientation de la simulation (angle depuis +x vers +z),
        // hauteur de posture, rebond du pas, inclinaison de course, chute à la mort ; repère d'orientation devant la poitrine.
        private void DrawSoldier(int i, Vector3 feet, float facing, Color color, Vector3 size)
        {
            float fall = _animator.FallOf(i);
            float height = size.y * _animator.HeightOf(i);
            var rotation = Quaternion.Euler(_animator.LeanOf(i) + (fall * 90f), 90f - (facing * Mathf.Rad2Deg), 0f);
            Vector3 p = feet + (Vector3.up * _animator.BobOf(i));
            DrawShape(_capsule, Matrix4x4.TRS(p, rotation, new Vector3(size.x, height, size.z)), color);
            if (fall <= 0f)
            {
                Vector3 chest = p + (rotation * new Vector3(0f, height * 0.75f, size.x * 0.5f));
                float m = _anim.FacingMarkerM;
                DrawBox(Matrix4x4.TRS(chest, rotation, new Vector3(m, m, m)), color * 0.5f);
            }
        }

        private void DrawBox(Matrix4x4 matrix, Color color) => DrawShape(_box, matrix, color);

        private void DrawShape(Mesh mesh, Matrix4x4 matrix, Color color)
        {
            if (_record != null)
            {
                _record.DrawMesh(mesh, matrix, MaterialFor(color), 0, 0);
                return;
            }
            _block.SetColor("_Color", color);
            Graphics.DrawMesh(mesh, matrix, _material, 0, null, 0, _block);
        }

        // Capture : un matériau par couleur (un CommandBuffer ne garde pas l'état d'un bloc de propriétés partagé).
        private Material MaterialFor(Color color)
        {
            if (!_byColor.TryGetValue(color, out Material m))
            {
                m = new Material(_material) { color = color };
                _byColor.Add(color, m);
            }
            return m;
        }

        private void DrawSelectionBox(Camera camera)
        {
            if (!_dragging || camera != Camera.main || Vector2.Distance(Input.mousePosition, _dragStart) < DragThresholdPx)
            {
                return;
            }
            Vector2 a = _dragStart, b = Input.mousePosition;
            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.LINES);
            GL.Color(_style.Box);
            Line(a.x, a.y, b.x, a.y);
            Line(b.x, a.y, b.x, b.y);
            Line(b.x, b.y, a.x, b.y);
            Line(a.x, b.y, a.x, a.y);
            GL.End();
            GL.PopMatrix();
        }

        private static void Line(float x0, float y0, float x1, float y1)
        {
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x1, y1, 0f);
        }

        /// <summary>Réglages de <c>data/base/render/soldier_style.json</c>.</summary>
        private sealed class Style
        {
            public float Width;
            public float Height;
            public float MarkerSize;
            public Color[] SquadColors;
            public Color Selected;
            public Color Destination;
            public Color Box;
            public Color Preview;
            public float PathWidth;
            public int PreviewWorkBudget;
            public int PreviewMaxWaypoints;

            public static Style Load(StrictJsonReader reader, string path)
            {
                JsonValue root = reader.Parse(File.ReadAllText(path), path);
                JsonValue squads = root.Get("squad_colors");
                var colors = new Color[squads.Count];
                for (int i = 0; i < colors.Length; i++)
                {
                    colors[i] = Rgb(squads[i]);
                }
                return new Style
                {
                    Width = ToFloat(root.Get("width_m").AsFix()),
                    Height = ToFloat(root.Get("height_m").AsFix()),
                    MarkerSize = ToFloat(root.Get("marker_size_m").AsFix()),
                    SquadColors = colors,
                    Selected = Rgb(root.Get("selected_color")),
                    Destination = Rgb(root.Get("destination_color")),
                    Box = Rgb(root.Get("box_color")),
                    Preview = Rgb(root.Get("preview_color")),
                    PathWidth = ToFloat(root.Get("path_width_m").AsFix()),
                    PreviewWorkBudget = root.Get("preview_work_budget").AsInt(),
                    PreviewMaxWaypoints = root.Get("preview_max_waypoints").AsInt(),
                };
            }

            private static Color Rgb(JsonValue v) => new Color32((byte)v[0].AsInt(), (byte)v[1].AsInt(), (byte)v[2].AsInt(), 255);
        }
    }
}
