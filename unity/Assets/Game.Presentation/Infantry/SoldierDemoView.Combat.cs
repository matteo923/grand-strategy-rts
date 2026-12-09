using Core.Math;
using Sim.Tactical.Combat;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>Démo jouable, partie tir (T-S4-03) : modes de tir au clavier et traceurs (voir <see cref="SoldierDemoView"/>).</summary>
    public sealed partial class SoldierDemoView
    {
        private const int TracerTicks = 2; // présentation : durée d'un traceur
        private const float TracerWidth = 0.08f;
        private const float ChestHeight = 1.2f;
        private static readonly Color TracerColor = new Color(1f, 0.85f, 0.2f, 1f);

        // T-S4-03 : modes de tir des sélectionnés (commandes au tick suivant) ; O = secteur vers le point du sol sous le curseur.
        private void HandleFireModeKeys()
        {
            FireMode mode;
            if (Input.GetKeyDown(KeyCode.J))
            {
                mode = FireMode.FireAtWill;
            }
            else if (Input.GetKeyDown(KeyCode.K))
            {
                mode = FireMode.ReturnFire;
            }
            else if (Input.GetKeyDown(KeyCode.L))
            {
                mode = FireMode.HoldFire;
            }
            else if (Input.GetKeyDown(KeyCode.O))
            {
                mode = FireMode.CoverSector;
            }
            else
            {
                return;
            }
            FVec2 sector = FVec2.Zero;
            Camera camera = Camera.main;
            if (mode == FireMode.CoverSector)
            {
                if (camera == null || !RaycastGround(camera.ScreenPointToRay(Input.mousePosition), out Vector3 hit))
                {
                    return;
                }
                sector = new FVec2(ToFix(hit.x), ToFix(hit.z));
            }
            long tick = _sim.CurrentTick + 1;
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_selection.IsSelected(i))
                {
                    Send(FireControl.Order(tick, 0, _sequence++, _sim.Soldiers.UidOf(i), mode, sector));
                }
            }
        }

        // T-S4-03 : un trait jaune du tireur à sa cible pour chaque coup tiré dans les <see cref="TracerTicks"/> derniers ticks.
        private void DrawTracers(float alpha)
        {
            for (int i = 0; i < _current.Length; i++)
            {
                int target = _sim.Fire.LastShotTargetOf(i);
                long shot = _sim.Fire.LastShotTickOf(i);
                if (target < 0 || shot < 0 || _sim.CurrentTick - 1 - shot >= TracerTicks)
                {
                    continue;
                }
                _view.Sample(i, alpha, out float ax, out float ay, out float az, out _);
                _view.Sample(target, alpha, out float bx, out float by, out float bz, out _);
                Vector3 a = new Vector3(ax, ay + ChestHeight, az), b = new Vector3(bx, by + ChestHeight, bz);
                Vector3 delta = b - a;
                if (delta.sqrMagnitude > 1e-6f)
                {
                    var scale = new Vector3(TracerWidth, TracerWidth, delta.magnitude);
                    DrawBox(Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(delta), scale), TracerColor);
                }
            }
        }
    }
}
