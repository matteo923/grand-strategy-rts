using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Infantry;
using Game.Presentation.Terrain;
using Sim.Tactical.Debug;
using Sim.Tactical.Map;
using Sim.Tactical.Vehicles;
using UnityEngine;

namespace Game.Presentation.Vehicles
{
    /// <summary>
    /// Duel de véhicules joué en direct dans la démo jouable (T-S5-10) : F10 lance (ou relance, graine suivante) le duel
    /// <see cref="DemoScenario"/> à <see cref="DemoDistanceM"/> du banc (<see cref="VehicleDuelBench.Start"/>), au sud du centre
    /// de la carte, à 20 ticks par seconde. Coque et tourelle en boîtes aux couleurs du camp (<c>armor_view.json</c>), grises
    /// une fois hors de combat ; trait jaune à chaque coup (rouge s'il perce). Le duel tourne sur sa propre herbe plate : la
    /// carte de la démo ne sert qu'à poser les boîtes à la hauteur du sol. S'ajoute seul à l'objet de <see cref="SoldierDemoView"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class VehicleDuelDemoView : MonoBehaviour
    {
        // Présentation, pas des valeurs de jeu : quel duel montrer, où, et comment.
        private const KeyCode StartKey = KeyCode.F10;
        private const string DemoScenario = "vduel.panzer_iv_vs_t_70";
        private const int DemoDistanceM = 500;
        private const float SouthOffsetM = 120f;
        private const float TickSeconds = 0.05f;
        private const int MaxStepsPerFrame = 5;
        private const float TracerSeconds = 0.3f;
        private const float TracerWidthM = 0.12f;
        private static readonly Color OutColor = new Color(0.25f, 0.25f, 0.25f);
        private static readonly Color MissColor = new Color(1f, 0.9f, 0.3f);
        private static readonly Color PierceColor = new Color(1f, 0.3f, 0.2f);

        private VehicleDuelBench _bench;
        private VehicleDuelScenario _scenario;
        private ArmorThicknessStyle _style;
        private VehicleGeometry[] _geos;
        private TacticalMap _terrain;
        private VehicleDuel _duel;
        private VehicleDuelSimulation _sim; // T-S6-03 : duel à commandes (contrôle direct de l'équipage)
        private SimRunner _runner;
        private GunSightRules _sight;
        private DataRegistry<VehicleDefinition> _vehicles;
        private DataRegistry<ShellDefinition> _shells;
        private ulong _seed;
        private float _offsetX, _offsetY, _clock;
        private readonly int[] _shots = new int[2];
        private readonly float[] _tracer = new float[2];
        private Mesh _box;
        private Material _material;
        private MaterialPropertyBlock _block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SoldierDemoView demo = FindFirstObjectByType<SoldierDemoView>();
            if (demo != null && demo.GetComponent<VehicleDuelDemoView>() == null)
            {
                demo.gameObject.AddComponent<VehicleDuelDemoView>();
            }
        }

        private void Update()
        {
            if (_bench == null && !TryLoad())
            {
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(StartKey) && !shift)
            {
                Restart();
            }
            HandleCrew(); // T-S6-03 : Maj+F10, entrée de l'équipage avant les ticks de l'image
            if (_duel == null)
            {
                return;
            }
            _clock += Time.deltaTime;
            for (int s = 0; s < MaxStepsPerFrame && _clock >= TickSeconds; s++)
            {
                _clock -= TickSeconds;
                _runner.Step();
            }
            _clock = Mathf.Min(_clock, TickSeconds);
            for (int v = 0; v < 2; v++)
            {
                DrawVehicle(v);
                DrawTracer(v);
            }
            FollowCrew();
        }

        private bool TryLoad()
        {
            DebugOverlayView overlays = GetComponent<DebugOverlayView>();
            if (overlays == null || overlays.Scene == null)
            {
                return false; // carte pas encore générée
            }
            _terrain = overlays.Scene.Map;
            string data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            var reader = new StrictJsonReader();
            string Read(params string[] parts) => File.ReadAllText(Path.Combine(data, Path.Combine(parts)));
            DataRegistry<VehicleDefinition> v = VehicleDefinition.Load(reader, Read("base", "vehicles", "vehicles.json"), "vehicles.json");
            _vehicles = v;
            DataRegistry<VehicleGeometry> geometries = VehicleGeometry.Load(reader, Read("base", "vehicles", "vehicle_geometry.json"), "vehicle_geometry.json", v);
            _bench = new VehicleDuelBench(v, geometries,
                _shells = ShellDefinition.Load(reader, Read("base", "weapons", "shells.json"), "shells.json"),
                BallisticsRules.Load(reader, Read("base", "vehicles", "ballistics.json"), "ballistics.json"),
                DamageRules.Load(reader, Read("base", "vehicles", "damage.json"), "damage.json", v),
                MobilityRules.Load(reader, Read("base", "vehicles", "mobility.json"), "mobility.json", v),
                GunneryRules.Load(reader, Read("base", "vehicles", "gunnery.json"), "gunnery.json", v),
                VehicleAIRules.Load(reader, Read("base", "vehicles", "vehicle_ai.json"), "vehicle_ai.json"));
            DataRegistry<VehicleDuelScenario> scenarios = VehicleDuelScenario.Load(reader, Read("base", "vehicles", "vehicle_duels.json"),
                "vehicle_duels.json", v);
            _scenario = scenarios[scenarios.IndexOf(DemoScenario)];
            _sight = GunSightRules.Load(reader, Read("base", "vehicles", "gun_sight.json"), "gun_sight.json", v);
            LoadCrew(data);
            CrewActive = false; // statique : remis à zéro à chaque lancement de Play
            _style = ArmorThicknessStyle.Load(reader, Read("base", "render", "armor_view.json"), "armor_view.json");
            _geos = new VehicleGeometry[2];
            string[] ids = { _scenario.Attacker, _scenario.Defender };
            for (int g = 0; g < geometries.Count; g++)
            {
                for (int k = 0; k < 2; k++)
                {
                    _geos[k] = geometries[g].VehicleId == ids[k] ? geometries[g] : _geos[k];
                }
            }
            _box = SilhouetteMeshes.Box();
            _material = new Material(Shader.Find("GSR/Flat")) { enableInstancing = true };
            _block = new MaterialPropertyBlock();
            return true;
        }

        private void Restart()
        {
            _duel = _bench.Start(_scenario, DemoDistanceM, _seed++);
            _sim = new VehicleDuelSimulation(_bench, _duel, _sight);
            _runner = new SimRunner(_sim, new CommandQueue(), (int)(1f / TickSeconds + 0.5f));
            if (CrewActive)
            {
                LeaveCrew();
            }
            // Centre du duel sur le centre de la carte de démo, décalé vers le sud.
            _offsetX = (_terrain.Width - _duel.Map.Width) / 2f;
            _offsetY = ((_terrain.Height - _duel.Map.Height) / 2f) - SouthOffsetM;
            _shots[0] = _shots[1] = 0;
            _tracer[0] = _tracer[1] = 0f;
            _clock = 0f;
        }

        private void DrawVehicle(int v)
        {
            VehiclePose pose = _duel.Gunnery.PoseOf(v);
            Color color = _duel.Damage.CanFireMainGun(v) ? ToColor(_style.SideColor(_duel.Damage.SideOf(v))) : OutColor;
            DrawBox(VehicleHitTest.HullBox(_geos[v], pose), color);
            if (_geos[v].HasTurret)
            {
                DrawBox(VehicleHitTest.TurretBox(_geos[v], pose), color * 0.85f);
            }
        }

        private void DrawTracer(int v)
        {
            int shots = _duel.Gunnery.ShotsFiredOf(v);
            if (shots != _shots[v])
            {
                _shots[v] = shots;
                _tracer[v] = TracerSeconds;
            }
            if (_tracer[v] <= 0f)
            {
                return;
            }
            _tracer[v] -= Time.deltaTime;
            GunShot shot = _duel.Gunnery.LastShotOf(v);
            Color color = shot.Vehicle >= 0 && shot.Outcome == ShotOutcome.Penetrated ? PierceColor : MissColor;
            Vector3 from = ToUnity(shot.From), to = ToUnity(shot.To), delta = to - from;
            if (delta.sqrMagnitude > 0f)
            {
                Draw((from + to) * 0.5f, Quaternion.LookRotation(delta), new Vector3(TracerWidthM, TracerWidthM, delta.magnitude), color);
            }
        }

        private void DrawBox(in OrientedBox box, Color color)
        {
            Vector3 h = ToUnity(box.HalfSize, false);
            Vector3 size = new Vector3(Mathf.Abs(h.x), Mathf.Abs(h.y), Mathf.Abs(h.z)) * 2f;
            Quaternion rotation = Quaternion.Euler(0f, -Mathf.Atan2(ToFloat(box.Sin), ToFloat(box.Cos)) * Mathf.Rad2Deg, 0f);
            Draw(ToUnity(box.Center), rotation, size, color);
        }

        // Boîte de taille size centrée en center (le maillage a sa base en y = 0).
        private void Draw(Vector3 center, Quaternion rotation, Vector3 size, Color color)
        {
            _block.SetColor("_Color", color);
            Vector3 c = center - (Vector3.up * (size.y / 2f));
            Graphics.DrawMesh(_box, Matrix4x4.TRS(c, rotation, size), _material, 0, null, 0, _block);
        }

        // Duel (x, y, z = hauteur, herbe plate à 0) → Unity (x, hauteur du sol de la démo + z, y), décalé sur la carte de démo.
        private Vector3 ToUnity(FVec3 p, bool place = true)
        {
            if (!place)
            {
                return new Vector3(ToFloat(p.X), ToFloat(p.Z), ToFloat(p.Y));
            }
            float x = ToFloat(p.X) + _offsetX, y = ToFloat(p.Y) + _offsetY;
            int cx = Mathf.Clamp((int)x, 0, _terrain.Width - 1), cy = Mathf.Clamp((int)y, 0, _terrain.Height - 1);
            return new Vector3(x, (_terrain.GetHeight(cx, cy) / 100f) + ToFloat(p.Z), y);
        }

        private static float ToFloat(Fix f) => f.Raw / 4294967296f;

        private static Color ToColor(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
