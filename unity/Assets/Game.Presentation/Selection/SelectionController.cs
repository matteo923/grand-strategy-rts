// T-S3-06 : composant Unity de la sélection et des ordres. Lit souris et clavier, projette les soldats à l'écran, délègue
// à la logique pure (SelectionModel, OrderPlanner, PathTrace) et dessine en lignes GL : anneaux sous les sélectionnés,
// cadre, chemins restants des exécutants, aperçu du trajet sous le curseur (vert : franchissable, rouge : non).
// N'écrit dans la simulation que par ITacticalScene.Submit (des ordres). Temps réel non mis à l'échelle (double-clic).
// Souris : gauche = clic, cadre, double-clic (même rôle), Maj = ajout ; droit = ordre (Maj = en file).
// Clavier : Ctrl+1..9 assigne un groupe, 1..9 le rappelle (Maj = ajout) ; F course, C rampant/discret, T faire face
// (armés pour le prochain clic droit, Échap désarme puis vide la sélection) ; H tenir, X retraite (immédiats).
// Gestionnaire d'entrées historique (UnityEngine.Input), comme la caméra : voir unity/CLAUDE.md.
using System;
using System.IO;
using Core.Data;
using Core.Math;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Selection
{
    [DisallowMultipleComponent]
    public sealed class SelectionController : MonoBehaviour
    {
        private const float CmPerM = 100f;
        private const float RingRadius = 0.6f;
        private const int RingSegments = 12;
        private const float Lift = 0.15f;
        private const float RayStep = 0.5f;
        private const float RayLength = 3000f;

        [Tooltip("Identifiant des réglages dans data/base/ui/selection.json.")]
        [SerializeField] private string _settingsId = SelectionSettings.DefaultId;

        [Tooltip("Caméra de jeu ; caméra principale si vide.")]
        [SerializeField] private Camera _camera = null;

        [SerializeField] private Color _ringColor = new Color(0.3f, 1f, 0.3f, 1f);
        [SerializeField] private Color _boxColor = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color _pathColor = new Color(1f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color _previewColor = new Color(0.3f, 1f, 0.3f, 0.7f);
        [SerializeField] private Color _blockedColor = new Color(1f, 0.25f, 0.2f, 0.7f);

        private ITacticalScene _scene;
        private SelectionSettings _settings;
        private ScreenPositions _screen;
        private SelectionModel _model;
        private OrderPlanner _planner;
        private Order[] _orders;
        private int[] _executors;
        private FVec2[] _route;
        private Material _lineMaterial;
        private OrderKind _armed = OrderKind.Move;
        private bool _cursorOnGround;
        private Vector3 _cursorWorld;

        public SelectionModel Model => _model;

        /// <summary>Verbe du prochain clic droit (Move par défaut).</summary>
        public OrderKind Armed => _armed;

        /// <summary>Branche l'interface sur la bataille affichée (à appeler par la scène qui fait tourner la simulation).</summary>
        public void Bind(ITacticalScene scene)
        {
            _scene = scene ?? throw new ArgumentNullException(nameof(scene));
            int capacity = scene.Soldiers.Capacity;
            _screen = new ScreenPositions(capacity);
            _model = new SelectionModel(scene.Soldiers, _screen, _settings);
            _planner = new OrderPlanner(scene.Soldiers, scene.Formations, scene.Grid, scene.Buildings, _settings);
            _orders = new Order[capacity];
            _executors = new int[capacity];
            _route = new FVec2[256];
        }

        private void Awake()
        {
            string root = DataRoot();
            string path = Path.Combine(root, SelectionSettings.DataPath);
            _settings = SelectionSettings.Load(new StrictJsonReader().Parse(File.ReadAllText(path), path), _settingsId);
            _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }

        private void OnDestroy()
        {
            if (_lineMaterial != null)
            {
                Destroy(_lineMaterial);
            }
        }

        private void Update()
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (_scene == null || cam == null)
            {
                return;
            }

            Project(cam);
            _model.PruneDead();
            Vector3 mouse = Input.mousePosition;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            _cursorOnGround = PickGround(cam.ScreenPointToRay(mouse), out _cursorWorld);

            if (Input.GetMouseButtonDown(0))
            {
                _model.PointerDown(mouse.x, mouse.y);
            }
            else if (Input.GetMouseButtonUp(0))
            {
                _model.PointerUp(mouse.x, mouse.y, Time.unscaledTime, shift);
            }
            else if (Input.GetMouseButton(0))
            {
                _model.PointerMove(mouse.x, mouse.y);
            }

            for (int g = 1; g <= SelectionModel.GroupCount; g++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + g))
                {
                    if (ctrl)
                    {
                        _model.AssignGroup(g);
                    }
                    else
                    {
                        _model.RecallGroup(g, shift);
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                _armed = OrderKind.MoveFast;
            }
            else if (Input.GetKeyDown(KeyCode.C))
            {
                _armed = OrderKind.Sneak;
            }
            else if (Input.GetKeyDown(KeyCode.T))
            {
                _armed = OrderKind.Face;
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_armed == OrderKind.Move)
                {
                    _model.Clear();
                }
                _armed = OrderKind.Move;
            }
            else if (Input.GetKeyDown(KeyCode.H))
            {
                Send(_planner.Immediate(_model.Selected, OrderKind.Hold, shift, _orders));
            }
            else if (Input.GetKeyDown(KeyCode.X))
            {
                Send(_planner.Immediate(_model.Selected, OrderKind.Retreat, false, _orders));
            }

            if (Input.GetMouseButtonDown(1) && _cursorOnGround && _model.Selected.Length > 0)
            {
                int target = _model.Pick(mouse.x, mouse.y);
                Send(_planner.RightClick(_model.Selected, ToSim(_cursorWorld), target, _armed, shift, _orders));
                _armed = OrderKind.Move;
            }
        }

        private void Send(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _scene.Submit(_orders[i]);
            }
        }

        // Position écran de chaque soldat ; invisible derrière la caméra ou hors de l'écran.
        private void Project(Camera cam)
        {
            Soldiers soldiers = _scene.Soldiers;
            for (int s = 0; s < soldiers.Count; s++)
            {
                Vector3 p = cam.WorldToScreenPoint(ToWorld(soldiers.PositionOf(s)));
                bool visible = p.z > 0f && p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
                _screen.Set(s, p.x, p.y, visible);
            }
        }

        // Rayon de la caméra contre le relief de la carte, par pas fixes (pas de collider sur le terrain).
        private bool PickGround(Ray ray, out Vector3 hit)
        {
            for (float t = 0f; t < RayLength; t += RayStep)
            {
                Vector3 p = ray.GetPoint(t);
                if (p.x < 0f || p.z < 0f || p.x >= _scene.Map.Width || p.z >= _scene.Map.Height)
                {
                    continue;
                }
                if (p.y <= GroundY(p.x, p.z))
                {
                    hit = p;
                    return true;
                }
            }
            hit = default;
            return false;
        }

        private void OnRenderObject()
        {
            Camera cam = _camera != null ? _camera : Camera.main;
            if (_scene == null || Camera.current != cam || _lineMaterial == null)
            {
                return;
            }

            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            Soldiers soldiers = _scene.Soldiers;
            ReadOnlySpan<int> selected = _model.Selected;
            GL.Color(_ringColor);
            for (int i = 0; i < selected.Length; i++)
            {
                Ring(ToWorld(soldiers.PositionOf(selected[i])));
            }

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            int units = _planner.Executors(selected, _executors);
            for (int u = 0; u < units; u++)
            {
                int exec = _executors[u];
                int n = PathTrace.Route(soldiers, _scene.Navigator, exec, _route);
                GL.Color(_pathColor);
                for (int k = 1; k < n; k++)
                {
                    Segment(ToWorld(_route[k - 1]), ToWorld(_route[k]));
                }
                if (_cursorOnGround)
                {
                    GL.Color(PathTrace.IsReachable(_scene.Grid, ToSim(_cursorWorld)) ? _previewColor : _blockedColor);
                    Segment(ToWorld(PathTrace.PreviewStart(soldiers, _scene.Navigator, exec, shift)), _cursorWorld + (Vector3.up * Lift));
                }
            }
            GL.End();

            if (_model.IsDragging)
            {
                _model.DragRect(out float minX, out float minY, out float maxX, out float maxY);
                GL.LoadPixelMatrix();
                GL.Begin(GL.LINES);
                GL.Color(_boxColor);
                Line2(minX, minY, maxX, minY);
                Line2(maxX, minY, maxX, maxY);
                Line2(maxX, maxY, minX, maxY);
                Line2(minX, maxY, minX, minY);
                GL.End();
            }
            GL.PopMatrix();
        }

        private static void Segment(Vector3 a, Vector3 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        private static void Line2(float x0, float y0, float x1, float y1)
        {
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x1, y1, 0f);
        }

        private static void Ring(Vector3 centre)
        {
            for (int k = 0; k < RingSegments; k++)
            {
                float a0 = k * 2f * Mathf.PI / RingSegments, a1 = (k + 1) * 2f * Mathf.PI / RingSegments;
                Segment(centre + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * RingRadius,
                    centre + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * RingRadius);
            }
        }

        // Repère de la carte (x, y en m, hauteur en cm) → monde Unity (X = x, Y = hauteur en m, Z = y), comme TerrainMesher.
        private Vector3 ToWorld(FVec2 p)
        {
            float x = (float)(p.X.Raw / 4294967296.0), z = (float)(p.Y.Raw / 4294967296.0);
            return new Vector3(x, GroundY(x, z) + Lift, z);
        }

        private float GroundY(float x, float z)
        {
            int cx = Mathf.Clamp((int)x, 0, _scene.Map.Width - 1), cy = Mathf.Clamp((int)z, 0, _scene.Map.Height - 1);
            return _scene.Map.GetHeight(cx, cy) / CmPerM;
        }

        // Point visé → simulation : arrondi au centimètre entier puis Fix exact, pour que la commande ne porte aucun
        // résidu de flottant (la même valeur brute part chez tous les pairs).
        private static FVec2 ToSim(Vector3 world) =>
            new FVec2(Fix.FromRatio(Mathf.RoundToInt(world.x * CmPerM), 100), Fix.FromRatio(Mathf.RoundToInt(world.z * CmPerM), 100));

        // Éditeur : dossier data/ du dépôt (à côté de unity/) ; joueur : StreamingAssets/data (copie au build, à venir).
        private static string DataRoot()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            return Directory.Exists(repo) ? repo : Path.Combine(Application.streamingAssetsPath, "data");
        }
    }
}
