using System.IO;
using Core.Data;
using Core.Math;
using Game.Presentation.Terrain;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// T-S6-07 : aides de lisibilité de la démo (<c>render/legibility.json</c>, textes <c>loc/*/legibility.json</c>). Survol d'un
    /// ennemi repéré avec une escouade sélectionnée : jauge de chance de toucher par coup (moyenne des sélectionnés en mesure de
    /// tirer, <see cref="HitGauge"/>) près du curseur. Aperçu du trajet (T-S3-06) : un repère par échantillon, vert hors de vue,
    /// rouge en vue d'un ennemi connu (<see cref="PathSightPreview"/>). Ennemis perdus de vue : plus dessinés à leur position réelle,
    /// une marque à leur dernière position connue s'estompe puis disparaît (<see cref="EnemyMemory"/>). Lecture seule de la simulation.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        private static readonly Vector3 GhostMarker = new Vector3(0.7f, 1.2f, 0.7f);
        private static readonly Vector3 SightMarker = new Vector3(0.45f, 0.08f, 0.45f);

        private LegibilitySettings _legibility;
        private EnemyMemory _memory;
        private FVec2[] _threats;
        private Posture[] _threatPostures;
        private FVec2[] _sightSamples;
        private bool[] _sightExposed;
        private int _sightCount;
        private long _sightTick = long.MinValue;
        private bool[] _hoverable;

        private void LoadLegibility(StrictJsonReader reader, string data)
        {
            string path = Path.Combine(data, "base", "render", "legibility.json");
            _legibility = LegibilitySettings.Load(reader, File.ReadAllText(path), path);
            int n = _sim.Soldiers.Capacity;
            _memory = new EnemyMemory(n, _legibility.MemoryFadeTicks);
            _threats = new FVec2[n];
            _threatPostures = new Posture[n];
            _sightSamples = new FVec2[_legibility.PathMaxSamples];
            _sightExposed = new bool[_legibility.PathMaxSamples];
            _hoverable = new bool[n];
        }

        // Après les ticks de l'image : mémoire du camp, puis aperçu de ligne de vue rafraîchi au rythme du brouillard.
        private void ObserveLegibility()
        {
            if (_legibility == null)
            {
                return;
            }
            _memory.Observe(_sim, PlayerSide);
            if (_sim.CurrentTick - _sightTick >= _sim.Visibility.Rules.FogUpdateTicks)
            {
                ComputePathSight();
            }
        }

        /// <summary>Échantillons de ligne de vue le long de l'aperçu de trajet courant (aussi appelé quand l'aperçu change).</summary>
        private void ComputePathSight()
        {
            _sightTick = _sim.CurrentTick;
            _sightCount = 0;
            if (_legibility == null || _previewCount <= 0 || _previewLeader < 0 || _sim.Soldiers.IsDead(_previewLeader))
            {
                return;
            }
            int threats = _memory.CopyThreats(_threats, _threatPostures);
            _sightCount = PathSightPreview.Compute(_sim.Visibility, _sim.Soldiers.PositionOf(_previewLeader),
                new System.ReadOnlySpan<FVec2>(_preview, 0, _previewCount), _sim.Soldiers.PostureOf(_previewLeader),
                new System.ReadOnlySpan<FVec2>(_threats, 0, threats), new System.ReadOnlySpan<Posture>(_threatPostures, 0, threats),
                _legibility.PathSampleM, _sightSamples, _sightExposed);
        }

        private void DrawLegibility()
        {
            if (_legibility == null)
            {
                return;
            }
            for (int i = 0; i < _alive.Length; i++)
            {
                if (_memory.IsKnown(i) && !_memory.IsSeen(i))
                {
                    float o = ToFloat(_memory.Opacity(i, _sim.CurrentTick));
                    FVec2 p = _memory.PositionOf(i);
                    Color ghost = Color.Lerp(Color.black, ToColor(_legibility.Ghost), o);
                    DrawBox(Matrix4x4.TRS(Ground(ToFloat(p.X), ToFloat(p.Y)) + (Vector3.up * GhostMarker.y * o / 2f), Quaternion.identity,
                        new Vector3(GhostMarker.x, GhostMarker.y * o, GhostMarker.z)), ghost);
                }
            }
            if (_previewCount <= 0)
            {
                return;
            }
            Color hidden = ToColor(_legibility.PathHidden), exposed = ToColor(_legibility.PathExposed);
            for (int k = 0; k < _sightCount; k++)
            {
                FVec2 s = _sightSamples[k];
                DrawBox(Matrix4x4.TRS(Ground(ToFloat(s.X), ToFloat(s.Y)) + (Vector3.up * 0.1f), Quaternion.identity, SightMarker),
                    _sightExposed[k] ? exposed : hidden);
            }
        }

        // Dans OnGUI : jauge au survol d'un ennemi repéré, si une escouade est sélectionnée.
        private void DrawHitGauge()
        {
            if (_legibility == null || _selection.Count == 0 || _controlled >= 0 || PointerOverHud())
            {
                return;
            }
            for (int i = 0; i < _hoverable.Length; i++)
            {
                _hoverable[i] = _onScreen[i] && _sim.Visibility.SideOf(i) != PlayerSide && _sim.Visibility.IsVisibleTo(PlayerSide, i);
            }
            Vector2 mouse = Input.mousePosition;
            int target = UnitSelection.Pick(mouse.x, mouse.y, PickRadiusPx, _screenX, _screenY, _hoverable);
            if (target < 0)
            {
                return;
            }
            HitGaugeReading r = HitGauge.Read(_sim, PlayerSide, _selection, target);
            float w = _legibility.GaugeWidthPx, h = _legibility.GaugeHeightPx, line = _hud.FeedLinePx;
            float x = mouse.x + 16f, y = Screen.height - mouse.y + 8f;
            if (r.Shooters == 0)
            {
                GUI.Box(new Rect(x, y, w * 2f, line + 4f), _text.Get(LegibilityText.NoShooter));
                return;
            }
            float mean = ToFloat(r.MeanChance);
            int percent = Mathf.RoundToInt(mean * 100f);
            GUI.Box(new Rect(x, y, w + 8f, line + h + 10f), GUIContent.none);
            GUI.Label(new Rect(x + 4f, y + 2f, w * 2f, line),
                $"{_text.Get(LegibilityText.Hit)} {percent} % · {r.Shooters} {_text.Get(LegibilityText.Shooters)}");
            var bar = new Rect(x + 4f, y + line + 4f, w, h);
            Fill(bar, ToColor(_legibility.GaugeEmpty));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(mean), bar.height), ToColor(_legibility.GaugeColor(r.MeanChance)));
        }

        private static Color ToColor(RgbColor c) => new Color32(c.R, c.G, c.B, 255);
    }
}
