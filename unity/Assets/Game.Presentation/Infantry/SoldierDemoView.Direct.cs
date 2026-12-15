using Core.Sim;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Contrôle direct grossier dans la démo jouable (T-S6-01, la vraie caméra épaule est T-S6-02). F11 : prend le premier
    /// soldat sélectionné vivant (joueur 0), F11 encore : le relâche (il reprend ses ordres). Pendant le contrôle : WASD relatifs
    /// au lacet, souris (X) pour tourner, Maj course, clic gauche tir, clic droit visée, R recharge, C accroupi, X couché ; la
    /// caméra RTS est suspendue et suit le soldat de dos. Une <see cref="DirectInput"/> quantifiée par tick, horodatée au tick
    /// qui va être joué. Mort du soldat : la caméra RTS revient et son escouade est sélectionnée.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        // Présentation, pas des valeurs de jeu.
        private const KeyCode DirectKey = KeyCode.F11;
        private const int DirectPlayer = 0;
        private const float MouseDegreesPerUnit = 3f;
        private const float FollowBackM = 6f;
        private const float FollowUpM = 3f;
        private const float LookAheadM = 12f;

        private int _controlled = -1;
        private long _takeTick;
        private long _lastInputTick = -1;
        private float _yawDeg;
        private Posture _wanted;
        private Behaviour _rig;

        /// <summary>Vrai si un soldat est contrôlé : clavier et souris sont pris par le contrôle direct.</summary>
        private bool HandleDirect()
        {
            if (_sim.Direct == null)
            {
                return false;
            }
            if (_controlled >= 0 && _sim.CurrentTick > _takeTick && _sim.Direct.ControlledBy(DirectPlayer) != _controlled)
            {
                int squad = _sim.Soldiers.SquadOf(_controlled); // mort : retour sur l'escouade
                EndDirect();
                _selection.Clear();
                for (int i = 0; i < _alive.Length; i++)
                {
                    _alive[i] = !_sim.Soldiers.IsDead(i);
                    _squads[i] = _sim.Soldiers.SquadOf(i);
                }
                _selection.SelectMatching(squad, _squads, _alive, add: false);
                return false;
            }
            if (Input.GetKeyDown(DirectKey))
            {
                if (_controlled >= 0)
                {
                    _runner.Queue.Enqueue(DirectControl.Release(_sim.CurrentTick, DirectPlayer, _sequence++));
                    EndDirect();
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

        private void BeginDirect()
        {
            for (int i = 0; i < _sim.Soldiers.Count; i++)
            {
                if (_selection.IsSelected(i) && !_sim.Soldiers.IsDead(i))
                {
                    _controlled = i;
                    _takeTick = _sim.CurrentTick;
                    _runner.Queue.Enqueue(DirectControl.Take(_takeTick, DirectPlayer, _sequence++, _sim.Soldiers.UidOf(i)));
                    _yawDeg = ToFloat(_sim.Soldiers.FacingOf(i)) * Mathf.Rad2Deg;
                    _wanted = _sim.Soldiers.PostureOf(i);
                    Camera camera = Camera.main;
                    _rig = camera == null ? null : camera.GetComponent("RtsCameraRig") as Behaviour;
                    if (_rig != null)
                    {
                        _rig.enabled = false;
                    }
                    Cursor.lockState = CursorLockMode.Locked;
                    return;
                }
            }
        }

        private void EndDirect()
        {
            _controlled = -1;
            Cursor.lockState = CursorLockMode.None;
            if (_rig != null)
            {
                _rig.enabled = true; // la caméra RTS reprend sa pose
            }
        }

        private void SendDirectInput()
        {
            _yawDeg -= Input.GetAxis("Mouse X") * MouseDegreesPerUnit;
            _yawDeg = Mathf.Repeat(_yawDeg, 360f);
            if (Input.GetKeyDown(KeyCode.C))
            {
                _wanted = _wanted == Posture.Crouched ? Posture.Standing : Posture.Crouched;
            }
            if (Input.GetKeyDown(KeyCode.X))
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
            float v = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float h = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            Vector2 move = Vector2.ClampMagnitude((forward * v) + (right * h), 1f);
            DirectButtons buttons = (Input.GetMouseButton(0) ? DirectButtons.Fire : DirectButtons.None)
                | (Input.GetMouseButton(1) ? DirectButtons.Aim : DirectButtons.None)
                | (Input.GetKey(KeyCode.R) ? DirectButtons.Reload : DirectButtons.None)
                | (Input.GetKey(KeyCode.LeftShift) ? DirectButtons.Run : DirectButtons.None);
            // Quantification à la frontière (piège du sprint) : la simulation ne reçoit que des entiers.
            int units = DirectInput.WrapYaw(Mathf.RoundToInt(_yawDeg / 360f * DirectInput.AngleUnitsPerTurn));
            var input = new DirectInput(_sim.Soldiers.UidOf(_controlled), Mathf.RoundToInt(move.x * DirectInput.AxisScale),
                Mathf.RoundToInt(move.y * DirectInput.AxisScale), units, 0, buttons, _wanted);
            _runner.Queue.Enqueue(input.ToCommand(tick, DirectPlayer, _sequence++));
        }

        /// <summary>Caméra de dos, grossière : derrière le soldat contrôlé, regard selon le lacet demandé.</summary>
        private void FollowControlled()
        {
            Camera camera = Camera.main;
            if (_controlled < 0 || camera == null)
            {
                return;
            }
            float yaw = _yawDeg * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 at = _current[_controlled];
            camera.transform.position = at - (forward * FollowBackM) + (Vector3.up * FollowUpM);
            camera.transform.LookAt(at + (forward * LookAheadM) + Vector3.up);
        }
    }
}
