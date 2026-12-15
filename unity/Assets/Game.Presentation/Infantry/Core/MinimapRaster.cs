#nullable enable
using System;
using Core.Math;
using Game.Presentation.Terrain;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Mini-carte avec brouillard (T-S6-05), sans <c>UnityEngine</c> : un pixel par cellule du brouillard de la simulation
    /// (<see cref="FogOfWar"/>, rangée y = 0 d'abord, comme une texture Unity), cellule vue ou dans le brouillard du camp, puis
    /// un pixel par soldat vivant : ami, sélectionné, ou ennemi seulement s'il est repéré par le camp. Lecture seule, sans allocation.
    /// </summary>
    public static class MinimapRaster
    {
        /// <summary>Écrit l'image RGBA (largeur × hauteur du brouillard × 4 octets) vue du camp <paramref name="side"/>.</summary>
        public static void Render(InfantrySimulation sim, int side, UnitSelection? selection, HudSettings s, byte[] rgba)
        {
            Visibility visibility = sim.Visibility ?? throw new InvalidOperationException("mini-carte : visibilité requise");
            FogOfWar fog = visibility.Fog;
            if (rgba == null || rgba.Length != fog.Width * fog.Height * 4)
            {
                throw new ArgumentException($"image de {fog.Width}×{fog.Height}×4 octets attendue", nameof(rgba));
            }
            for (int y = 0; y < fog.Height; y++)
            {
                for (int x = 0; x < fog.Width; x++)
                {
                    Write(rgba, ((y * fog.Width) + x) * 4, fog.IsCellVisible(side, x, y) ? s.MinimapSeen : s.MinimapFog);
                }
            }
            Soldiers soldiers = sim.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                bool own = visibility.SideOf(i) == side;
                if (soldiers.IsDead(i) || (!own && !visibility.IsVisibleTo(side, i)))
                {
                    continue;
                }
                FVec2 p = soldiers.PositionOf(i);
                int cx = (int)p.X / fog.CellSize, cy = (int)p.Y / fog.CellSize;
                if ((uint)cx < (uint)fog.Width && (uint)cy < (uint)fog.Height)
                {
                    bool chosen = own && selection != null && i < selection.Capacity && selection.IsSelected(i);
                    Write(rgba, ((cy * fog.Width) + cx) * 4, !own ? s.MinimapEnemy : chosen ? s.MinimapSelected : s.MinimapFriend);
                }
            }
        }

        private static void Write(byte[] rgba, int o, RgbColor c)
        {
            rgba[o] = c.R;
            rgba[o + 1] = c.G;
            rgba[o + 2] = c.B;
            rgba[o + 3] = 255;
        }
    }
}
