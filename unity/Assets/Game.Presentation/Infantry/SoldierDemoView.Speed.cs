using System.IO;
using Core.Data;
using Core.Sim;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Pause tactique et ralenti (T-S6-04, solo) : Espace met en pause ou reprend, + et - (ou Page haut et Page bas) changent la
    /// vitesse parmi celles de <c>data/base/units/tactical_speeds.json</c>. La vitesse passe par <c>Time.timeScale</c> : l'horloge
    /// des ticks, les animations et le duel de véhicules suivent ; caméras, double clics et bascule de vue restent en temps réel.
    /// Les ordres donnés en pause sont horodatés sur le tick courant et joués au premier tick de la reprise. Indicateur en haut à
    /// droite, sans texte : deux barres en pause, sinon une case pleine par vitesse jusqu'à la courante.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        // Indicateur : présentation, pas des valeurs de jeu.
        private const float SpeedCellPx = 10f;
        private const float SpeedGapPx = 4f;
        private const float SpeedMarginPx = 16f;

        private SimSpeed _speed;
        private int[] _speeds;

        private void LoadSpeed(StrictJsonReader reader, string data)
        {
            string path = Path.Combine(data, "base", "units", "tactical_speeds.json");
            TacticalSpeedRules rules = TacticalSpeedRules.Load(reader, File.ReadAllText(path), path);
            _speeds = rules.SpeedsPercent;
            _speed = rules.CreateSpeed(solo: true); // la démo est une partie solo
            ApplySpeed();
            Camera.onPostRender += DrawSpeed;
        }

        private void HandleSpeed()
        {
            bool changed = false;
            if (Input.GetKeyDown(KeyCode.Space))
            {
                changed = _speed.TogglePause();
            }
            if (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.Equals)
                || Input.GetKeyDown(KeyCode.PageUp))
            {
                changed |= _speed.Faster();
            }
            if (Input.GetKeyDown(KeyCode.KeypadMinus) || Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.PageDown))
            {
                changed |= _speed.Slower();
            }
            if (changed)
            {
                ApplySpeed();
            }
        }

        private void ApplySpeed() => Time.timeScale = _speed.Percent / (float)SimSpeed.NormalPercent;

        private void ReleaseSpeed()
        {
            Camera.onPostRender -= DrawSpeed;
            Time.timeScale = 1f; // la vitesse ne survit pas à la démo
        }

        private void DrawSpeed(Camera camera)
        {
            if (_speed == null || camera != Camera.main)
            {
                return;
            }
            int running = _speeds.Length - 1; // la pause n'a pas de case
            float right = Screen.width - SpeedMarginPx;
            float top = Screen.height - SpeedMarginPx;
            float left = right - (running * (SpeedCellPx + SpeedGapPx)) + SpeedGapPx;
            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            if (_speed.IsPaused)
            {
                float mid = (left + right) * 0.5f;
                GL.Color(_style.Selected);
                Quad(mid - SpeedCellPx, top - (2f * SpeedCellPx), mid - (SpeedCellPx * 0.3f), top);
                Quad(mid + (SpeedCellPx * 0.3f), top - (2f * SpeedCellPx), mid + SpeedCellPx, top);
            }
            else
            {
                int current = System.Array.IndexOf(_speeds, _speed.Percent);
                for (int k = 1; k <= running; k++)
                {
                    // Cases croissantes ; la vitesse normale est marquée par la couleur de sélection.
                    float x = left + ((k - 1) * (SpeedCellPx + SpeedGapPx));
                    float h = SpeedCellPx * (1f + (k * 0.25f));
                    GL.Color(k > current ? _style.Box * 0.4f : (_speeds[k] == SimSpeed.NormalPercent ? _style.Selected : _style.Box));
                    Quad(x, top - h, x + SpeedCellPx, top);
                }
            }
            GL.End();
            GL.PopMatrix();
        }

        private static void Quad(float x0, float y0, float x1, float y1)
        {
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x1, y0, 0f);
            GL.Vertex3(x1, y1, 0f);
            GL.Vertex3(x0, y1, 0f);
        }
    }
}
