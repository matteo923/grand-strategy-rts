using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Cameras;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Contrôle direct dans la démo jouable (T-S6-01) et caméra à la troisième personne (T-S6-02). F11 : prend le premier soldat
    /// sélectionné vivant (joueur 0), F11 encore : le relâche (il reprend ses ordres). Pendant le contrôle : WASD relatifs au lacet,
    /// souris pour le lacet et le site, Maj course, clic gauche tir, clic droit visée (caméra plus proche, champ resserré), R
    /// recharge, C accroupi, X couché. Caméra épaule (<see cref="ShoulderCameraController"/>, <c>camera/shoulder_camera.json</c>)
    /// en fondu depuis la caméra RTS et retour, chacun en <c>blend_s</c> (sous 200 ms). Réticule : cercle de dispersion tiré de
    /// P_touche de la simulation (<see cref="FireControl.ReadDirectAim"/>), cercle pâle du cône de choix de la cible ; gris en
    /// visée ou rechargement, rouge prêt sur une cible, blanc sinon. Une <see cref="DirectInput"/> quantifiée par tick (lacet et
    /// site en entiers). Mort du soldat : la caméra RTS revient, centrée sur son escouade, sélectionnée.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        // Présentation, pas des valeurs de jeu.
        private const int DirectPlayer = 0;
        private const int ReticleSegments = 48;
        private static readonly Color ReticleReady = Color.white;
        private static readonly Color ReticleBusy = new Color(0.6f, 0.6f, 0.6f, 1f);
        private static readonly Color ReticleOnTarget = new Color(1f, 0.25f, 0.2f, 1f);
        private static readonly Color ReticleCone = new Color(1f, 1f, 1f, 0.25f);

        private int _controlled = -1;
        private long _takeTick;
        private long _lastInputTick = -1;
        private float _yawDeg;
        private float _pitchDeg;
        private Posture _wanted;
        private RtsCameraRig _rig;
        private ShoulderCameraSettings _shoulder;
        private Fix _reticleDistance;
        private float _blendElapsed;
        private bool _leaving;
        private RtsCameraPose _blendFrom;
        private RtsCameraPose _lastPose;
        private float _lastFov;
        private float _rtsFov;

        /// <summary>Vrai si un soldat est contrôlé : clavier et souris sont pris par le contrôle direct.</summary>
        private bool HandleDirect()
        {
            if (Game.Presentation.Vehicles.VehicleDuelDemoView.CrewActive)
            {
                return true; // T-S6-03 : le joueur tient un véhicule (un joueur, une unité)
            }
            if (_sim.Direct == null)
            {
                return false;
            }
            if (_controlled >= 0 && _sim.CurrentTick > _takeTick && _sim.Direct.ControlledBy(DirectPlayer) != _controlled)
            {
                int squad = _sim.Soldiers.SquadOf(_controlled); // mort : retour sur l'escouade
                EndDirect(squad);
                _selection.Clear();
                for (int i = 0; i < _alive.Length; i++)
                {
                    _alive[i] = !_sim.Soldiers.IsDead(i);
                    _squads[i] = _sim.Soldiers.SquadOf(i);
                }
                _selection.SelectMatching(squad, _squads, _alive, add: false);
                return false;
            }
            if (KeyDown(Act.DirectToggle)) // T-S6-08 : actions reconfigurables
            {
                if (_controlled >= 0)
                {
                    _runner.Queue.Enqueue(DirectControl.Release(_sim.CurrentTick, DirectPlayer, _sequence++));
                    EndDirect(-1);
                    return false;
                }
                BeginDirect();
            }
            if (_controlled < 0)
            {
                return false;
            }
            SendDirectInput();
            return true;
        }

        /// <summary>
        /// T-S6-03 : relâche le soldat tenu sans fondu de retour, la vue du véhicule prend la caméra ; <paramref name="rtsFov"/> =
        /// champ de la caméra RTS à rendre au retour. Vrai si un soldat était tenu.
        /// </summary>
        public bool HandOverCamera(out float rtsFov)
        {
            Camera camera = Camera.main;
            bool held = _controlled >= 0;
            rtsFov = held || _leaving ? _rtsFov : (camera != null ? camera.fieldOfView : _rtsFov);
            if (held)
            {
                _runner.Queue.Enqueue(DirectControl.Release(_sim.CurrentTick, DirectPlayer, _sequence++));
                _controlled = -1;
                Cursor.lockState = CursorLockMode.None;
                Camera.onPostRender -= DrawReticle;
            }
            _leaving = false;
            return held;
        }

        private void BeginDirect()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            for (int i = 0; i < _sim.Soldiers.Count; i++)
            {
                if (_selection.IsSelected(i) && !_sim.Soldiers.IsDead(i))
                {
                    LoadShoulder();
                    _controlled = i;
                    _takeTick = _sim.CurrentTick;
                    _runner.Queue.Enqueue(DirectControl.Take(_takeTick, DirectPlayer, _sequence++, _sim.Soldiers.UidOf(i)));
                    _yawDeg = ToFloat(_sim.Soldiers.FacingOf(i)) * Mathf.Rad2Deg;
                    _pitchDeg = 0f;
                    _wanted = _sim.Soldiers.PostureOf(i);
                    _rig = camera.GetComponent<RtsCameraRig>();
                    if (_rig != null)
                    {
                        _rig.enabled = false;
                    }
                    if (!_leaving)
                    {
                        _rtsFov = camera.fieldOfView;
                    }
                    _blendFrom = _leaving ? _lastPose : PoseOf(camera.transform); // bascule en cours : repart d'où elle est
                    _leaving = false;
                    _blendElapsed = 0f;
                    Cursor.lockState = CursorLockMode.Locked;
                    Camera.onPostRender -= DrawReticle;
                    Camera.onPostRender += DrawReticle;
                    return;
                }
            }
        }

        /// <summary>Fin du contrôle : fondu vers la caméra RTS, recentrée sur l'escouade <paramref name="squad"/> (≥ 0, à la mort).</summary>
        private void EndDirect(int squad)
        {
            _controlled = -1;
            Cursor.lockState = CursorLockMode.None;
            Camera.onPostRender -= DrawReticle;
            if (squad >= 0 && _rig != null)
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int i = 0; i < _sim.Soldiers.Count; i++)
                {
                    if (_sim.Soldiers.SquadOf(i) == squad && !_sim.Soldiers.IsDead(i))
                    {
                        sum += _current[i];
                        n++;
                    }
                }
                if (n > 0)
                {
                    _rig.FocusOn(sum.x / n, sum.z / n);
                }
            }
            _leaving = true;
            _blendElapsed = 0f;
        }

        private void LoadShoulder()
        {
            if (_shoulder != null)
            {
                return;
            }
            string path = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data")), ShoulderCameraSettings.DataPath);
            _shoulder = ShoulderCameraSettings.Load(new StrictJsonReader().Parse(File.ReadAllText(path), path), ShoulderCameraSettings.DefaultId);
            _reticleDistance = (Fix)Mathf.RoundToInt(_shoulder.ReticleReferenceDistance); // lecture seule : mètre entier suffit
        }

        private void SendDirectInput()
        {
            _yawDeg = ShoulderCameraController.StepYaw(_yawDeg, Input.GetAxis("Mouse X"), _shoulder);
            _pitchDeg = ShoulderCameraController.StepPitch(_pitchDeg, Input.GetAxis("Mouse Y"), _shoulder);
            if (KeyDown(Act.Crouch))
            {
                _wanted = _wanted == Posture.Crouched ? Posture.Standing : Posture.Crouched;
            }
            if (KeyDown(Act.Prone))
            {
                _wanted = _wanted == Posture.Prone ? Posture.Standing : Posture.Prone;
            }
            long tick = _sim.CurrentTick;
            if (tick == _lastInputTick)
            {
                return; // une entrée par tick suffit : elle reste valable jusqu'à la suivante
            }
            _lastInputTick = tick;
            float yaw = _yawDeg * Mathf.Deg2Rad;
            var forward = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
            var right = new Vector2(forward.y, -forward.x);
            float v = (KeyHeld(Act.Forward) ? 1f : 0f) - (KeyHeld(Act.Back) ? 1f : 0f);
            float h = (KeyHeld(Act.Right) ? 1f : 0f) - (KeyHeld(Act.Left) ? 1f : 0f);
            Vector2 move = Vector2.ClampMagnitude((forward * v) + (right * h), 1f);
            DirectButtons buttons = (KeyHeld(Act.Fire) ? DirectButtons.Fire : DirectButtons.None)
                | (KeyHeld(Act.Aim) ? DirectButtons.Aim : DirectButtons.None)
                | (KeyHeld(Act.Reload) ? DirectButtons.Reload : DirectButtons.None)
                | (KeyHeld(Act.Run) ? DirectButtons.Run : DirectButtons.None);
            // Quantification à la frontière (piège du sprint) : la simulation ne reçoit que des entiers.
            int yawUnits = DirectInput.WrapYaw(Mathf.RoundToInt(_yawDeg / 360f * DirectInput.AngleUnitsPerTurn));
            int pitchUnits = DirectInput.ClampPitch(Mathf.RoundToInt(_pitchDeg / 360f * DirectInput.AngleUnitsPerTurn));
            var input = new DirectInput(_sim.Soldiers.UidOf(_controlled), Mathf.RoundToInt(move.x * DirectInput.AxisScale),
                Mathf.RoundToInt(move.y * DirectInput.AxisScale), yawUnits, pitchUnits, buttons, _wanted);
            _runner.Queue.Enqueue(input.ToCommand(tick, DirectPlayer, _sequence++));
        }

        /// <summary>Caméra épaule sur le soldat interpolé, en fondu depuis la pose de départ ; puis fondu de retour vers la caméra RTS.</summary>
        private void FollowControlled()
        {
            Camera camera = Camera.main;
            if (camera == null || (_controlled < 0 && !_leaving))
            {
                return;
            }
            _blendElapsed += Time.unscaledDeltaTime; // temps réel : la bascule ne dépend pas de la vitesse de jeu
            float t = ShoulderCameraController.BlendFraction(_blendElapsed, _shoulder);
            if (_controlled >= 0)
            {
                bool aiming = KeyHeld(Act.Aim);
                RtsCameraPose target = ShoulderPose(aiming, out _);
                _lastPose = ShoulderCameraController.Blend(_blendFrom, target, t);
                _lastFov = Mathf.Lerp(_rtsFov, ShoulderCameraController.Fov(aiming, _shoulder), t);
                Apply(camera, _lastPose, _lastFov);
                return;
            }
            RtsCameraPose rts = _rig == null ? _lastPose : _rig.CurrentPose;
            Apply(camera, ShoulderCameraController.Blend(_lastPose, rts, t), Mathf.Lerp(_lastFov, _rtsFov, t));
            if (t >= 1f)
            {
                _leaving = false;
                camera.fieldOfView = _rtsFov;
                if (_rig != null)
                {
                    _rig.enabled = true; // la caméra RTS reprend la main, déjà à sa pose
                }
            }
        }

        private RtsCameraPose ShoulderPose(bool aiming, out Vector3 eye)
        {
            _view.Sample(_controlled, (float)_clock.Alpha, out float x, out float y, out float z, out _);
            float height = _shoulder.EyeHeight((int)_sim.Soldiers.PostureOf(_controlled));
            eye = new Vector3(x, y + height, z);
            return ShoulderCameraController.Pose(x, y, z, height, _yawDeg, _pitchDeg, aiming, _shoulder);
        }

        // Réticule après le rendu de la caméra principale (GL, le projet n'a pas IMGUI) : centré sur le point visé par le soldat
        // (et non le centre de l'écran, décalé par l'épaule), rayon tiré de P_touche lue dans la simulation (lecture seule).
        private void DrawReticle(Camera camera)
        {
            if (this == null || _controlled < 0 || camera != Camera.main || _sim.Fire == null)
            {
                return;
            }
            DirectAim aim = _sim.Fire.ReadDirectAim(_controlled, _reticleDistance);
            float distance = ToFloat(aim.DistanceM);
            ShoulderPose(false, out Vector3 eye);
            float yaw = _yawDeg * Mathf.Deg2Rad, pitch = _pitchDeg * Mathf.Deg2Rad;
            var axis = new Vector3(Mathf.Cos(pitch) * Mathf.Cos(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Sin(yaw));
            Vector3 centre = camera.WorldToScreenPoint(eye + (axis * distance));
            if (centre.z <= 0f)
            {
                return;
            }
            float radius = ShoulderCameraController.ReticleRadiusPx(ToFloat(aim.HitChance), distance, camera.fieldOfView, Screen.height, _shoulder);
            float cone = ShoulderCameraController.ConeRadiusPx(ToFloat(_sim.Direct.Rules.AimConeDegrees), camera.fieldOfView, Screen.height);
            bool busy = aim.AimTicksLeft > 0 || aim.ReloadTicksLeft > 0 || aim.Ammo == 0;
            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.LINES);
            GL.Color(ReticleCone);
            Circle(centre.x, centre.y, cone);
            GL.Color(busy ? ReticleBusy : aim.Target >= 0 ? ReticleOnTarget : ReticleReady);
            Circle(centre.x, centre.y, radius);
            Line(centre.x - 2f, centre.y, centre.x + 2f, centre.y);
            GL.End();
            GL.PopMatrix();
        }

        private static void Circle(float x, float y, float r)
        {
            for (int k = 0; k < ReticleSegments; k++)
            {
                float a0 = k * 2f * Mathf.PI / ReticleSegments, a1 = (k + 1) * 2f * Mathf.PI / ReticleSegments;
                Line(x + (r * Mathf.Cos(a0)), y + (r * Mathf.Sin(a0)), x + (r * Mathf.Cos(a1)), y + (r * Mathf.Sin(a1)));
            }
        }

        private static RtsCameraPose PoseOf(Transform t)
        {
            Vector3 p = t.position, e = t.eulerAngles;
            return new RtsCameraPose(p.x, p.y, p.z, e.x > 180f ? e.x - 360f : e.x, e.y);
        }

        private static void Apply(Camera camera, RtsCameraPose pose, float fov)
        {
            camera.transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(pose.Pitch, pose.Yaw, 0f));
            camera.fieldOfView = fov;
        }
    }
}
