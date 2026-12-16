using Core.Math;
using Sim.Tactical.Combat;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// T-S6-06 : ordres avancés des sélectionnés, au tick courant (T-S6-04). V = arc de tir vers le point sous le curseur (demi-angle
    /// des données), T = tir de suppression au sol sur ce point, Y = embuscade (distance des données), B = à couvert près de ce point ;
    /// Ctrl+V, Ctrl+T et Ctrl+Y effacent. Tracé des sélectionnés : bords de l'arc, trait vers le point de tir au sol, cercle de
    /// l'embuscade (gris tant qu'elle n'est pas déclenchée).
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        private const float ArcLengthM = 40f; // longueur des bords de l'arc dessinés (présentation)
        private const int AmbushCircleSegments = 24;
        private static readonly Color ArcColor = new Color(1f, 0.85f, 0.2f, 1f);
        private static readonly Color GroundFireColor = new Color(1f, 0.45f, 0.1f, 1f);
        private static readonly Color AmbushColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        private static readonly Color AmbushSprungColor = new Color(0.95f, 0.15f, 0.15f, 1f);

        private FireOrderRules _fireOrderRules;

        private void HandleAdvancedOrderKeys()
        {
            // T-S6-08 : actions reconfigurables ; effacer = actions à part (Ctrl+V, Ctrl+T, Ctrl+Y par défaut).
            OrderAction action;
            bool clear = false;
            if (KeyDown(Act.Arc) || (clear = KeyDown(Act.ArcClear)))
            {
                action = OrderAction.FireArc;
            }
            else if (KeyDown(Act.Ground) || (clear = KeyDown(Act.GroundClear)))
            {
                action = OrderAction.GroundFire;
            }
            else if (KeyDown(Act.Ambush) || (clear = KeyDown(Act.AmbushClear)))
            {
                action = OrderAction.Ambush;
            }
            else if (KeyDown(Act.TakeCover))
            {
                action = OrderAction.TakeCover;
            }
            else
            {
                return;
            }
            FVec2 point = FVec2.Zero;
            Camera camera = Camera.main;
            if (!clear && action != OrderAction.Ambush)
            {
                if (camera == null || !RaycastGround(camera.ScreenPointToRay(Input.mousePosition), out Vector3 hit))
                {
                    return;
                }
                point = new FVec2(ToFix(hit.x), ToFix(hit.z));
            }
            IssueAdvanced(action, point, clear);
        }

        /// <summary>Ordre avancé pour chaque sélectionné ; aussi le bouton « Embuscade » de la barre d'ordres.</summary>
        private void IssueAdvanced(OrderAction action, FVec2 point, bool clear)
        {
            long tick = _sim.CurrentTick;
            for (int i = 0; i < _alive.Length; i++)
            {
                if (!_selection.IsSelected(i))
                {
                    continue;
                }
                int uid = _sim.Soldiers.UidOf(i);
                switch (action)
                {
                    case OrderAction.FireArc:
                        Send(clear ? FireOrders.ClearArc(tick, 0, _sequence++, uid)
                            : FireOrders.Arc(tick, 0, _sequence++, uid, point, _fireOrderRules.DefaultArcDegrees));
                        break;
                    case OrderAction.GroundFire:
                        Send(clear ? FireOrders.StopGroundFire(tick, 0, _sequence++, uid) : FireOrders.GroundFire(tick, 0, _sequence++, uid, point));
                        break;
                    case OrderAction.Ambush:
                        Send(clear ? FireOrders.ClearAmbush(tick, 0, _sequence++, uid)
                            : FireOrders.Ambush(tick, 0, _sequence++, uid, _fireOrderRules.DefaultAmbushRange));
                        break;
                    case OrderAction.TakeCover:
                        if (!clear)
                        {
                            Send(FireOrders.TakeCover(tick, 0, _sequence++, uid, point));
                        }
                        break;
                }
            }
        }

        private void DrawFireOrders()
        {
            FireOrders orders = _sim.Fire.Orders;
            for (int i = 0; orders != null && i < _alive.Length; i++)
            {
                if (!_selection.IsSelected(i) || _sim.Soldiers.IsDead(i))
                {
                    continue;
                }
                FVec2 at = _sim.Soldiers.PositionOf(i);
                Vector3 from = Ground(ToFloat(at.X), ToFloat(at.Y));
                int degrees = orders.ArcDegreesOf(i);
                if (degrees > 0)
                {
                    FVec2 d = orders.ArcPointOf(i) - at;
                    float center = Mathf.Atan2(ToFloat(d.Y), ToFloat(d.X));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float a = center + (side * degrees * Mathf.Deg2Rad);
                        DrawPath(from, Ground(from.x + (Mathf.Cos(a) * ArcLengthM), from.z + (Mathf.Sin(a) * ArcLengthM)), ArcColor);
                    }
                }
                if (orders.GroundPointOf(i, out FVec2 g))
                {
                    DrawPath(from, Ground(ToFloat(g.X), ToFloat(g.Y)), GroundFireColor);
                }
                float range = ToFloat(orders.AmbushRangeOf(i));
                if (range > 0f)
                {
                    Color color = orders.IsAmbushSprung(i) ? AmbushSprungColor : AmbushColor;
                    for (int k = 0; k < AmbushCircleSegments; k++)
                    {
                        float a0 = k * 2f * Mathf.PI / AmbushCircleSegments, a1 = (k + 1) * 2f * Mathf.PI / AmbushCircleSegments;
                        DrawPath(Ground(from.x + (Mathf.Cos(a0) * range), from.z + (Mathf.Sin(a0) * range)),
                            Ground(from.x + (Mathf.Cos(a1) * range), from.z + (Mathf.Sin(a1) * range)), color);
                    }
                }
            }
        }
    }
}
