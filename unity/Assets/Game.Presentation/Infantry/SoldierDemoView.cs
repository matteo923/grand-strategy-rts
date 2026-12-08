using System.Collections.Generic;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Terrain;
using Sim.Tactical.Debug;
using Sim.Tactical.Navigation;
using Sim.Tactical.Units;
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
    /// Touches 1 à 5 : formation des escouades sélectionnées (ligne, colonne, coin, échelon, dispersion, T-S3-04) ; 0 : aucune.
    /// Ordres (T-S3-05) : Ctrl + clic droit = Sneak (accroupi), Alt + clic droit = Face, Maj + clic droit = mis en file ;
    /// H = Hold, G = Garrison dans la maison sous le curseur, R = Retreat au point de départ, F = Follow le soldat sous le
    /// curseur. Un soldat accroupi (Sneak, garnison) est dessiné plus bas.
    /// Les ordres passent par des <see cref="Command"/> horodatées au tick suivant : rien ici n'écrit l'état de simulation.
    /// </summary>
    [RequireComponent(typeof(TerrainDemo))]
    public sealed class SoldierDemoView : MonoBehaviour
    {
        // Ergonomie de la souris : présentation, pas des valeurs de jeu.
        private const float DragThresholdPx = 4f;
        private const float PickRadiusPx = 24f;
        private const float DoubleClickSeconds = 0.3f;
        private const float RayStepM = 0.5f;
        private const float RayMaxM = 3000f;
        private const int MaxTicksPerFrame = 5;

        private InfantrySimulation _sim;
        private SimRunner _runner;
        private Sim.Tactical.Map.TacticalMap _map;
        private Vector3[] _previous;
        private Vector3[] _current;
        private bool[] _selected;
        private float _accumulated;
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
            float tickSeconds = 1f / SoldierMovement.TicksPerSecond;
            _accumulated += Time.deltaTime;
            int played = 0;
            while (_accumulated >= tickSeconds && played < MaxTicksPerFrame)
            {
                System.Array.Copy(_current, _previous, _current.Length);
                _runner.Step();
                ReadPositions(_current);
                _accumulated -= tickSeconds;
                played++;
            }
            if (_accumulated >= tickSeconds)
            {
                _accumulated %= tickSeconds; // pas de spirale de rattrapage
            }
            HandleSelection();
            HandleFormations();
            HandleOrders();
            HandleOrderKeys();
            Draw(_accumulated / tickSeconds);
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
            _houses = terrain.Generated.Houses.ToArray();
            _retreat = new FVec2((Fix)(_map.Width / 2), (Fix)(_map.Height / 2));
            _sim = new InfantrySimulation(_map, scene.Layers, terrain.Generated.Woods, rules, setup.Total, navigation, formations,
                orders, _houses);
            setup.Spawn(_sim, _map.Width / 2, _map.Height / 2);
            _runner = new SimRunner(_sim, new CommandQueue(), SoldierMovement.TicksPerSecond);
            int n = _sim.Soldiers.Count;
            _previous = new Vector3[n];
            _current = new Vector3[n];
            _selected = new bool[n];
            ReadPositions(_current);
            System.Array.Copy(_current, _previous, n);
            _box = SilhouetteMeshes.Box();
            _material = new Material(Shader.Find("GSR/Flat")) { enableInstancing = true };
            _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
            _block = new MaterialPropertyBlock();
            Camera.onPostRender += DrawSelectionBox;
            return true;
        }

        private void OnDestroy() => Camera.onPostRender -= DrawSelectionBox;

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
                _selected[i] = _sim.Soldiers.SquadOf(i) == 0;
            }
            centroid /= Mathf.Max(1, _current.Length);
            _runner.Queue.Enqueue(SquadFormations.Order(_sim.CurrentTick, 0, _sequence++, 0, FormationShape.Wedge)); // T-S3-04 : coin visible
            for (int i = 0; i < _current.Length; i++)
            {
                if (_selected[i])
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
            }
            ReadPositions(_current);
            System.Array.Copy(_current, _previous, _current.Length);
            camera.transform.position = centroid + new Vector3(0f, 22f, -26f);
            camera.transform.LookAt(centroid);
            var buffer = new CommandBuffer { name = "Soldats (capture)" };
            _record = buffer;
            Draw(0f);
            _record = null;
            camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, buffer);
            return true;
        }

        private void ReadPositions(Vector3[] into)
        {
            Soldiers soldiers = _sim.Soldiers;
            for (int i = 0; i < into.Length; i++)
            {
                FVec2 p = soldiers.PositionOf(i);
                into[i] = Ground(ToFloat(p.X), ToFloat(p.Y));
            }
        }

        private Vector3 Ground(float x, float z)
        {
            int cx = Mathf.Clamp((int)x, 0, _map.Width - 1), cz = Mathf.Clamp((int)z, 0, _map.Height - 1);
            return new Vector3(x, _map.GetHeight(cx, cz) / 100f, z);
        }

        private static float ToFloat(Fix f) => f.Raw / 4294967296f;

        private static Fix ToFix(float f) => Fix.FromRaw((long)(f * 4294967296.0));

        private void HandleSelection()
        {
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                _dragStart = mouse;
                _dragging = true;
            }
            if (!_dragging || !Input.GetMouseButtonUp(0))
            {
                return;
            }
            _dragging = false;
            bool add = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!add)
            {
                System.Array.Clear(_selected, 0, _selected.Length);
            }
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            if (Vector2.Distance(mouse, _dragStart) < DragThresholdPx)
            {
                int nearest = -1;
                float best = PickRadiusPx;
                for (int i = 0; i < _current.Length; i++)
                {
                    Vector3 s = camera.WorldToScreenPoint(_current[i] + (Vector3.up * (_style.Height / 2f)));
                    float d = Vector2.Distance(mouse, s);
                    if (s.z > 0f && d < best && !_sim.Soldiers.IsDead(i))
                    {
                        best = d;
                        nearest = i;
                    }
                }
                if (nearest >= 0)
                {
                    int squad = _sim.Soldiers.SquadOf(nearest);
                    for (int i = 0; i < _selected.Length; i++)
                    {
                        _selected[i] |= _sim.Soldiers.SquadOf(i) == squad && !_sim.Soldiers.IsDead(i);
                    }
                }
                return;
            }
            Rect box = Rect.MinMaxRect(Mathf.Min(mouse.x, _dragStart.x), Mathf.Min(mouse.y, _dragStart.y),
                Mathf.Max(mouse.x, _dragStart.x), Mathf.Max(mouse.y, _dragStart.y));
            for (int i = 0; i < _current.Length; i++)
            {
                Vector3 s = camera.WorldToScreenPoint(_current[i]);
                _selected[i] |= s.z > 0f && box.Contains(s) && !_sim.Soldiers.IsDead(i);
            }
        }

        // Touches 1 à 5 : formation des escouades qui ont au moins un soldat sélectionné ; 0 : formation retirée.
        private void HandleFormations()
        {
            for (int key = 0; key <= (int)FormationShape.Dispersed; key++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha0 + key))
                {
                    continue;
                }
                var squads = new SortedSet<int>();
                for (int i = 0; i < _selected.Length; i++)
                {
                    if (_selected[i] && !_sim.Soldiers.IsDead(i))
                    {
                        squads.Add(_sim.Soldiers.SquadOf(i));
                    }
                }
                foreach (int squad in squads)
                {
                    _runner.Queue.Enqueue(SquadFormations.Order(_sim.CurrentTick + 1, 0, _sequence++, squad, (FormationShape)key));
                }
            }
        }

        private void HandleOrders()
        {
            if (!Input.GetMouseButtonDown(1) || Camera.main == null)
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
            for (int i = 0; i < _selected.Length; i++)
            {
                if (_selected[i] && !_sim.Soldiers.IsDead(i))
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
            long tick = _sim.CurrentTick + 1; // appliqué au tick suivant (T-S3-05)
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
            bool hold = Input.GetKeyDown(KeyCode.H), garrison = Input.GetKeyDown(KeyCode.G);
            bool retreat = Input.GetKeyDown(KeyCode.R), follow = Input.GetKeyDown(KeyCode.F);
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
                target = Pick(camera, Input.mousePosition);
            }
            long tick = _sim.CurrentTick + 1;
            for (int i = 0; i < _selected.Length; i++)
            {
                if (!_selected[i] || _sim.Soldiers.IsDead(i))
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

        private int Pick(Camera camera, Vector2 mouse)
        {
            int nearest = -1;
            float best = PickRadiusPx;
            for (int i = 0; i < _current.Length; i++)
            {
                Vector3 s = camera.WorldToScreenPoint(_current[i] + (Vector3.up * (_style.Height / 2f)));
                float d = Vector2.Distance(mouse, s);
                if (s.z > 0f && d < best && !_sim.Soldiers.IsDead(i))
                {
                    best = d;
                    nearest = i;
                }
            }
            return nearest;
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
                if (_sim.Soldiers.IsDead(i))
                {
                    continue;
                }
                Vector3 p = Vector3.Lerp(_previous[i], _current[i], alpha);
                Color color = _selected[i] ? _style.Selected : _style.SquadColors[_sim.Soldiers.SquadOf(i) % _style.SquadColors.Length];
                // T-S3-05 : accroupi (Sneak, garnison) = boîte à moitié de la hauteur.
                Vector3 s = _sim.Soldiers.PostureOf(i) == Posture.Standing ? size : new Vector3(size.x, size.y * 0.5f, size.z);
                DrawBox(Matrix4x4.TRS(p, Quaternion.identity, s), color);
                if (_selected[i] && _sim.Navigation.HasGoal(i))
                {
                    // T-S3-03 : chemin restant (points de passage lissés), destination au bout.
                    FVec2 d = _sim.Navigation.GoalOf(i);
                    DrawBox(Matrix4x4.TRS(Ground(ToFloat(d.X), ToFloat(d.Y)), Quaternion.identity, marker), _style.Destination);
                    for (int k = 0; k + 1 < _sim.Navigation.WaypointCount(i); k++)
                    {
                        FVec2 w = _sim.Navigation.Waypoint(i, k);
                        DrawBox(Matrix4x4.TRS(Ground(ToFloat(w.X), ToFloat(w.Y)), Quaternion.identity, marker * 0.5f), _style.Destination);
                    }
                }
            }
        }

        private void DrawBox(Matrix4x4 matrix, Color color)
        {
            if (_record != null)
            {
                _record.DrawMesh(_box, matrix, MaterialFor(color), 0, 0);
                return;
            }
            _block.SetColor("_Color", color);
            Graphics.DrawMesh(_box, matrix, _material, 0, null, 0, _block);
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
                };
            }

            private static Color Rgb(JsonValue v) => new Color32((byte)v[0].AsInt(), (byte)v[1].AsInt(), (byte)v[2].AsInt(), 255);
        }
    }
}
