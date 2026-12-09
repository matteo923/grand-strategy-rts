using Core.Math;
using Sim.Tactical.Combat;
using Sim.Tactical.Props;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Démo jouable, partie tir (T-S4-03) : modes de tir au clavier et traceurs ; plis de terrain de la couverture directionnelle
    /// (T-S4-04) en talus bas, perpendiculaires à leur normale (voir <see cref="SoldierDemoView"/>).
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        private const int TracerTicks = 2; // présentation : durée d'un traceur
        private const float TracerWidth = 0.08f;
        private const float ChestHeight = 1.2f;
        private static readonly Color TracerColor = new Color(1f, 0.85f, 0.2f, 1f);
        private static readonly Color LightCoverColor = new Color(0.55f, 0.5f, 0.3f, 1f); // présentation : talus léger
        private static readonly Color HeavyCoverColor = new Color(0.4f, 0.3f, 0.15f, 1f); // présentation : talus lourd
        private static readonly Vector3 CoverSize = new Vector3(1.6f, 0.6f, 0.5f); // largeur, hauteur, épaisseur (m)

        private CoverPoints _cover;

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

        // T-S4-04 : chaque pli de terrain (niveau courant), large face à sa normale : on voit de quel côté il protège.
        private void DrawCover()
        {
            for (int p = 0; p < _cover.Count; p++)
            {
                CoverLevel level = _cover.LevelOf(p);
                if (_cover.KindOf(p) != CoverKind.Terrain || level == CoverLevel.None)
                {
                    continue;
                }
                FVec2 at = _cover.PositionOf(p), n = _cover.NormalOf(p);
                Vector3 ground = Ground(ToFloat(at.X), ToFloat(at.Y)) + new Vector3(0f, CoverSize.y * 0.5f, 0f);
                Quaternion facing = Quaternion.LookRotation(new Vector3(ToFloat(n.X), 0f, ToFloat(n.Y)));
                DrawBox(Matrix4x4.TRS(ground, facing, new Vector3(CoverSize.x, CoverSize.y, CoverSize.z)),
                    level == CoverLevel.Heavy ? HeavyCoverColor : LightCoverColor);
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
