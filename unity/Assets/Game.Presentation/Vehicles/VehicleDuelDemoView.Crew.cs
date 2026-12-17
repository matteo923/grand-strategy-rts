using System.IO;
using Core.Data;
using Core.Math;
using Game.Presentation.Cameras;
using Game.Presentation.Infantry;
using Game.Presentation.UI;
using Sim.Tactical.Units;
using Sim.Tactical.Vehicles;
using UnityEngine;

namespace Game.Presentation.Vehicles
{
    /// <summary>
    /// Vue de tireur et de pilote dans le duel de la démo (T-S6-03). Maj+F10 : prendre (ou quitter) le Panzer IV ; un soldat tenu
    /// (F11) est relâché d'abord, la caméra passe de son épaule à la lunette en un fondu sous 200 ms. V : tireur, pilote,
    /// commandant ; Z : grossissement ×3 / ×6 ; Tab : obus suivant ; souris : canon (tireur) ou regard ; clic gauche : feu ;
    /// W/S gaz, A/D direction (toutes vues). Lunette : réticule, repères de chute de l'obus chargé, distance estimée par la
    /// simulation, état du canon. Entrées quantifiées en entiers (<see cref="VehicleInput"/>), une par tick. Touches provisoires
    /// (hors de l'écran de remappage de T-S6-08).
    /// </summary>
    public sealed partial class VehicleDuelDemoView
    {
        private const int CrewPlayer = 0;
        private const int CrewVehicle = VehicleDuel.Attacker;
        private const float LineWidthPx = 2f;
        private const float MarkWidthPx = 18f;
        private static readonly Color SightColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
        private static readonly string[] ViewKeys = { "vehicle_crew.view.gunner", "vehicle_crew.view.driver", "vehicle_crew.view.commander" };
        private static readonly string[] KindKeys = { "vehicle_crew.shell.armor_piercing", "vehicle_crew.shell.high_explosive", "vehicle_crew.shell.hollow_charge" };

        private VehicleCameraSettings _camera;
        private ShoulderCameraSettings _blend;
        private RtsCameraRig _rig;
        private int _view, _magnification, _shell, _sequence;
        private float _bearingDeg, _elevationDeg, _lookDeg, _lookPitch, _rtsFov, _blendElapsed, _lastFov, _fromFov;
        private bool _leaving;
        private long _takeTick = -1, _lastInputTick = -1;
        private RtsCameraPose _from, _lastPose;

        /// <summary>Vrai pendant que le joueur tient le véhicule : la vue des soldats ne prend ni clavier ni souris.</summary>
        public static bool CrewActive { get; private set; }

        private void LoadCrew(string data)
        {
            var reader = new StrictJsonReader();
            string Path1(string relative) => Path.Combine(data, relative);
            _camera = VehicleCameraSettings.Load(reader.Parse(File.ReadAllText(Path1(VehicleCameraSettings.DataPath)), "vehicle_camera.json"),
                VehicleCameraSettings.DefaultId);
            _blend = ShoulderCameraSettings.Load(reader.Parse(File.ReadAllText(Path1(ShoulderCameraSettings.DataPath)), "shoulder_camera.json"),
                ShoulderCameraSettings.DefaultId);
        }

        /// <summary>Maj+F10 et entrées de l'équipage, avant les ticks de l'image ; vrai si le véhicule est tenu.</summary>
        private bool HandleCrew()
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift && Input.GetKeyDown(StartKey))
            {
                if (CrewActive)
                {
                    LeaveCrew();
                }
                else
                {
                    EnterCrew();
                }
            }
            if (CrewActive && _sim.CurrentTick > _takeTick && !_sim.Control.IsControlled(CrewVehicle))
            {
                LeaveCrew(); // hors de combat ou refusé : retour à la vue RTS
            }
            if (!CrewActive)
            {
                return false;
            }
            if (Input.GetKeyDown(KeyCode.V))
            {
                _view = (_view + 1) % ViewKeys.Length;
                _lookDeg = _lookPitch = 0f;
            }
            if (Input.GetKeyDown(KeyCode.Z))
            {
                _magnification = VehicleCameraController.NextMagnification(_magnification, _sight.MagnificationCount);
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _shell = (_shell + 1) % Gun().AmmoCount;
            }
            float mx = Input.GetAxis("Mouse X"), my = Input.GetAxis("Mouse Y");
            if (_view == 0)
            {
                float step = VehicleCameraController.SightMouseDegrees(Magnification(), _camera);
                int type = _duel.Damage.TypeOf(CrewVehicle);
                _bearingDeg = Mathf.Repeat(_bearingDeg - (mx * step), 360f);
                _elevationDeg = Mathf.Clamp(_elevationDeg + (my * step), Deg(_duel.Gunnery.Rules.MinElevation(type)), Deg(_duel.Gunnery.Rules.MaxElevation(type)));
            }
            else
            {
                _lookDeg = Mathf.Repeat(_lookDeg + 180f - (mx * _camera.MouseDegreesPerUnit), 360f) - 180f;
                _lookPitch = Mathf.Clamp(_lookPitch + (my * _camera.MouseDegreesPerUnit), _camera.PitchMin, _camera.PitchMax);
            }
            long tick = _sim.CurrentTick;
            if (tick != _lastInputTick)
            {
                _lastInputTick = tick;
                float throttle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                float steer = (Input.GetKey(KeyCode.A) ? 1f : 0f) - (Input.GetKey(KeyCode.D) ? 1f : 0f);
                // Quantification à la frontière (piège du sprint) : la simulation ne reçoit que des entiers.
                int bearing = DirectInput.WrapYaw(Mathf.RoundToInt(_bearingDeg / 360f * DirectInput.AngleUnitsPerTurn));
                int elevation = DirectInput.ClampPitch(Mathf.RoundToInt(_elevationDeg / 360f * DirectInput.AngleUnitsPerTurn));
                var input = new VehicleInput(CrewVehicle, bearing, elevation, _view == 0 && Input.GetMouseButton(0), _shell,
                    Mathf.RoundToInt(throttle * DirectInput.AxisScale), Mathf.RoundToInt(steer * DirectInput.AxisScale));
                _runner.Queue.Enqueue(input.ToCommand(tick, CrewPlayer, _sequence++));
            }
            return true;
        }

        private void EnterCrew()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            if (_duel == null || _duel.IsOver)
            {
                Restart();
            }
            SoldierDemoView soldiers = GetComponent<SoldierDemoView>();
            float rtsFov = camera.fieldOfView;
            if (soldiers != null)
            {
                soldiers.HandOverCamera(out rtsFov); // un joueur, une unité : le soldat tenu est relâché
            }
            if (!_leaving)
            {
                _rtsFov = rtsFov;
            }
            _rig = camera.GetComponent<RtsCameraRig>();
            if (_rig != null)
            {
                _rig.enabled = false;
            }
            _takeTick = _sim.CurrentTick;
            _runner.Queue.Enqueue(VehicleControl.Take(_takeTick, CrewPlayer, _sequence++, CrewVehicle));
            _bearingDeg = Deg(_duel.Movement.YawOf(CrewVehicle) + _duel.Gunnery.TurretYawOf(CrewVehicle));
            _elevationDeg = 0f;
            _shell = _duel.Gunnery.SelectedShellOf(CrewVehicle);
            _view = 0;
            _from = _leaving ? _lastPose : new RtsCameraPose(camera.transform.position.x, camera.transform.position.y, camera.transform.position.z,
                camera.transform.eulerAngles.x > 180f ? camera.transform.eulerAngles.x - 360f : camera.transform.eulerAngles.x, camera.transform.eulerAngles.y);
            _fromFov = camera.fieldOfView;
            _leaving = false;
            _blendElapsed = 0f;
            CrewActive = true;
            Cursor.lockState = CursorLockMode.Locked;
        }

        private void LeaveCrew()
        {
            if (_sim.Control.IsControlled(CrewVehicle))
            {
                _runner.Queue.Enqueue(VehicleControl.Release(_sim.CurrentTick, CrewPlayer, _sequence++));
            }
            CrewActive = false;
            _leaving = true;
            _blendElapsed = 0f;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>Caméra de la vue choisie, en fondu sous 200 ms (temps réel) ; puis retour vers la caméra RTS.</summary>
        private void FollowCrew()
        {
            Camera camera = Camera.main;
            if (camera == null || (!CrewActive && !_leaving) || _blend == null)
            {
                return;
            }
            _blendElapsed += Time.unscaledDeltaTime;
            float t = ShoulderCameraController.BlendFraction(_blendElapsed, _blend);
            if (CrewActive)
            {
                RtsCameraPose target = CrewPose(out float fov);
                _lastPose = ShoulderCameraController.Blend(_from, target, t);
                _lastFov = Mathf.Lerp(_fromFov, fov, t);
                camera.transform.SetPositionAndRotation(new Vector3(_lastPose.X, _lastPose.Y, _lastPose.Z), Quaternion.Euler(_lastPose.Pitch, _lastPose.Yaw, 0f));
                camera.fieldOfView = _lastFov;
                return;
            }
            RtsCameraPose rts = _rig == null ? _lastPose : _rig.CurrentPose;
            RtsCameraPose p = ShoulderCameraController.Blend(_lastPose, rts, t);
            camera.transform.SetPositionAndRotation(new Vector3(p.X, p.Y, p.Z), Quaternion.Euler(p.Pitch, p.Yaw, 0f));
            camera.fieldOfView = Mathf.Lerp(_lastFov, _rtsFov, t);
            if (t >= 1f)
            {
                _leaving = false;
                if (_rig != null)
                {
                    _rig.enabled = true;
                }
            }
        }

        private RtsCameraPose CrewPose(out float fov)
        {
            float hull = Deg(_duel.Movement.YawOf(CrewVehicle));
            if (_view == 0)
            {
                Vector3 m = ToUnity(_duel.Gunnery.MuzzleOf(CrewVehicle));
                fov = VehicleCameraController.SightFov(Magnification(), _camera);
                return VehicleCameraController.GunnerPose(m.x, m.y, m.z, hull + Deg(_duel.Gunnery.TurretYawOf(CrewVehicle)),
                    Deg(_duel.Gunnery.ElevationOf(CrewVehicle)), _camera);
            }
            FVec2 at = _duel.Movement.PositionOf(CrewVehicle);
            Vector3 ground = ToUnity(new FVec3(at.X, at.Y, Fix.Zero));
            if (_view == 1)
            {
                fov = _camera.DriverFov;
                return VehicleCameraController.DriverPose(ground.x, ground.y, ground.z, hull, _lookDeg, _lookPitch, _camera);
            }
            fov = _camera.CommanderFov;
            return VehicleCameraController.CommanderPose(ground.x, ground.y, ground.z, hull, hull + _lookDeg, _lookPitch, _camera);
        }

        // Lunette et état de l'équipage, en IMGUI (module présent depuis T-S6-05).
        private void OnGUI()
        {
            if (!CrewActive || _duel == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            Localizer text = GetComponent<UiOptionsBar>()?.Text;
            if (text == null)
            {
                return;
            }
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            int type = _duel.Damage.TypeOf(CrewVehicle), loaded = _duel.Gunnery.LoadedShellOf(CrewVehicle);
            if (_view == 0)
            {
                float fov = VehicleCameraController.SightFov(Magnification(), _camera);
                Line(cx - 60f, cy - (LineWidthPx * 0.5f), 120f, LineWidthPx);
                Line(cx - (LineWidthPx * 0.5f), cy - 40f, LineWidthPx, 40f);
                Fix speed = _sight.MuzzleVelocity(type, loaded);
                for (int k = 0; k < _sight.DropMarkCount; k++)
                {
                    Fix mark = _sight.DropMark(k);
                    float y = cy + VehicleCameraController.DropMarkPx(ToFloat(_sight.DropAngle(speed, mark)), fov, Screen.height);
                    Line(cx - (MarkWidthPx * 0.5f), y - (LineWidthPx * 0.5f), MarkWidthPx, LineWidthPx);
                    GUI.Label(new Rect(cx + MarkWidthPx, y - 10f, 80f, 20f), Mathf.RoundToInt(ToFloat(mark) / 100f).ToString());
                }
            }
            Fix estimate = _duel.Gunnery.EstimateRange(CrewVehicle, out _);
            string range = estimate < Fix.Zero ? text.Get("vehicle_crew.range_none") : $"{text.Get("vehicle_crew.range")} {Mathf.RoundToInt(ToFloat(estimate))} m";
            string state = _duel.Gunnery.ShellChangeTicksOf(CrewVehicle) > 0 ? text.Get("vehicle_crew.change")
                : _duel.Gunnery.ReloadTicksOf(CrewVehicle) > 0 ? text.Get("vehicle_crew.reload") : text.Get("vehicle_crew.ready");
            string shell = text.Get(KindKeys[(int)_shells[_shells.IndexOf(Gun().AmmoShell(_shell))].Kind]);
            GUI.Label(new Rect(20f, Screen.height - 110f, 700f, 100f),
                $"{text.Get(ViewKeys[_view])} · {text.Get("vehicle_crew.magnification")} ×{Mathf.RoundToInt(Magnification())} · {shell} · {state}\n{range}\n{text.Get("vehicle_crew.help")}");
        }

        private void Line(float x, float y, float w, float h)
        {
            Color old = GUI.color;
            GUI.color = SightColor;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private VehicleWeapon Gun() => GunneryRules.MainGun(_vehicles[_duel.Damage.TypeOf(CrewVehicle)]);

        private float Magnification() => ToFloat(_sight.Magnification(_magnification));

        private static float Deg(Fix radians) => ToFloat(radians) * Mathf.Rad2Deg;
    }
}
