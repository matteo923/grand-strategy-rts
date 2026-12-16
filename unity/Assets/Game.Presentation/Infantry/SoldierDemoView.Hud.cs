using System;
using System.IO;
using Core.Data;
using Core.Math;
using Game.Presentation.UI;
using Sim.Tactical.Combat;
using Sim.Tactical.Units;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Interface tactique de la démo (T-S6-05), en IMGUI en attendant la bibliothèque UI Toolkit (T-S6-09) : objectifs et points
    /// de commandement en haut à gauche (zones réservées jusqu'à T-S7-01), panneau de l'escouade sélectionnée (icônes : santé,
    /// munitions du chargeur, suppression), barre d'ordres (arcs de tir grisés jusqu'à T-S6-06, formations, comportements, modes
    /// de tir : même commande que le raccourci, au tick courant), mini-carte avec brouillard du camp 0, fil d'événements.
    /// Logique sans Unity dans <c>Infantry/Core</c> (<see cref="HudLayout"/>, <see cref="SquadPanel"/>, <see cref="OrderBar"/>,
    /// <see cref="TacticalEventFeed"/>, <see cref="MinimapRaster"/>) ; textes de <c>data/loc/*/hud.json</c>. Un clic sur
    /// l'interface n'atteint pas la carte.
    /// T-S6-09 : textes et échelle (80 à 150 %) suivent la barre d'options UI Toolkit (<see cref="UiOptionsBar"/>) ; la jauge
    /// de toucher et l'écran de remappage restent à 100 %.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        private const int PlayerSide = 0;

        private HudSettings _hud;
        private Localizer _text;
        private UiOptionsBar _ui;
        private TacticalEventFeed _feed;
        private SoldierIcon[] _icons;
        private DataRegistry<WeaponDefinition> _weapons;
        private int _maxHitPoints;
        private Texture2D _minimap;
        private byte[] _minimapPixels;
        private long _minimapTick = long.MinValue;

        private void LoadHud(StrictJsonReader reader, string data, DataRegistry<WeaponDefinition> weapons, int maxHitPoints)
        {
            string path = Path.Combine(data, "base", "render", "tactical_hud.json");
            _hud = HudSettings.Load(reader, File.ReadAllText(path), path);
            _ui = gameObject.AddComponent<UiOptionsBar>(); // T-S6-09 : échelle et langue
            _ui.Initialize(reader, data);
            _text = _ui.Text;
            _weapons = weapons;
            _maxHitPoints = maxHitPoints;
            _feed = new TacticalEventFeed(_sim.Soldiers.Capacity, _sim.Soldiers.Capacity, _hud.FeedCapacity);
            _icons = new SoldierIcon[_sim.Soldiers.Capacity];
            var fog = _sim.Visibility.Fog;
            _minimap = new Texture2D(fog.Width, fog.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            _minimapPixels = new byte[fog.Width * fog.Height * 4];
        }

        // Après les ticks de l'image : événements, puis mini-carte au rythme du brouillard (lecture seule).
        private void ObserveHud()
        {
            if (_hud == null)
            {
                return;
            }
            _feed.Observe(_sim, PlayerSide);
            if (_sim.CurrentTick - _minimapTick >= _sim.Visibility.Rules.FogUpdateTicks)
            {
                _minimapTick = _sim.CurrentTick;
                MinimapRaster.Render(_sim, PlayerSide, _selection, _hud, _minimapPixels);
                _minimap.LoadRawTextureData(_minimapPixels);
                _minimap.Apply(false);
            }
        }

        /// <summary>Vrai si la souris est sur l'interface : la sélection et les ordres à la souris l'ignorent.</summary>
        private bool PointerOverHud() =>
            _controlsOpen // T-S6-08 : écran de remappage ouvert
            || (_ui != null && _ui.Contains(Input.mousePosition)) // T-S6-09 : barre d'options
            || (_hud != null && ScaledLayout().Contains(Input.mousePosition.x / UiFactor, (Screen.height - Input.mousePosition.y) / UiFactor));

        // T-S6-09 : échelle de l'interface ; la disposition se calcule dans l'écran ramené à 100 %.
        private float UiFactor => _ui != null ? _ui.ScalePercent / 100f : 1f;

        private HudLayout ScaledLayout() => HudLayout.Compute(Screen.width / UiFactor, Screen.height / UiFactor, _hud);

        private void OnGUI()
        {
            if (_hud == null || _sim == null)
            {
                return;
            }
            _text = _ui != null && _ui.Text != null ? _ui.Text : _text; // T-S6-09 : langue choisie dans la barre
            float scale = UiFactor;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            HudLayout layout = ScaledLayout();
            GUI.Box(ToRect(layout.TopBar), GUIContent.none);
            GUI.Label(Inset(layout.TopBar, 0f, 0.5f), _text.Get(TacticalHudText.Objectives));
            GUI.Label(Inset(layout.TopBar, 0.5f, 0.5f), _text.Get(TacticalHudText.CommandPoints));
            GUI.Box(ToRect(layout.Minimap), GUIContent.none);
            GUI.DrawTexture(ToRect(layout.Minimap), _minimap, ScaleMode.ScaleToFit);
            DrawPanel(layout.Panel);
            DrawOrderBar(layout.OrderBar);
            DrawFeed(layout.Feed);
            GUI.matrix = Matrix4x4.identity;
            DrawHitGauge(); // T-S6-07 : jauge de chance de toucher au survol d'un ennemi repéré
            DrawControls(); // T-S6-08 : écran de remappage, par-dessus l'interface
            if (!string.IsNullOrEmpty(GUI.tooltip))
            {
                Vector2 m = Event.current.mousePosition;
                GUI.Box(new Rect(m.x + 12f, m.y - _hud.FeedLinePx - 4f, _hud.FeedWidthPx, _hud.FeedLinePx + 4f), GUI.tooltip);
            }
        }

        private void DrawPanel(HudRect area)
        {
            GUI.Box(ToRect(area), GUIContent.none);
            int squad = _controlled >= 0 ? _sim.Soldiers.SquadOf(_controlled) : -1;
            for (int i = 0; i < _alive.Length && squad < 0; i++)
            {
                squad = _selection.IsSelected(i) ? _squads[i] : -1;
            }
            float line = _hud.FeedLinePx, icon = _hud.IconPx, m = _hud.MarginPx;
            if (squad < 0)
            {
                GUI.Label(new Rect(area.X + m, area.Y + m, area.Width - (2 * m), line), _text.Get(TacticalHudText.Empty));
                return;
            }
            GUI.Label(new Rect(area.X + m, area.Y + 2f, area.Width, line), _text.Get(TacticalHudText.Squad) + " " + (squad + 1));
            int n = SquadPanel.Fill(_sim, squad, _maxHitPoints, _weapons, _icons);
            int perRow = Math.Max(1, (int)((area.Width - m) / (icon + m)));
            for (int k = 0; k < n; k++)
            {
                SoldierIcon s = _icons[k];
                var r = new Rect(area.X + m + (k % perRow * (icon + m)), area.Y + line + (k / perRow * (icon + m)), icon, icon);
                string tip = $"{_text.Get(TacticalHudText.Health)} {s.HealthPercent} % · {_text.Get(TacticalHudText.Ammo)} {s.AmmoPercent} % · "
                    + $"{_text.Get(TacticalHudText.Suppression)} : {_text.Get(TacticalHudText.SuppressionLevels[(int)s.Suppression])}"
                    + (s.Controlled ? " · " + _text.Get(TacticalHudText.Controlled) : "");
                GUI.Box(r, new GUIContent(string.Empty, tip));
                if (s.Controlled)
                {
                    Fill(new Rect(r.x, r.y, r.width, 2f), Color.white);
                }
                float bar = (r.height - 6f) / 3f;
                Fill(Bar(r, 0, bar, s.Dead ? 1f : s.HealthPercent / 100f), s.Dead ? Color.gray : s.Wounded ? Color.red : Color.green);
                Fill(Bar(r, 1, bar, s.AmmoPercent / 100f), s.Dead ? Color.gray : Color.yellow);
                Fill(Bar(r, 2, bar, (int)s.Suppression / (float)SuppressionLevel.Panicked), new Color(1f, 0.5f, 0f));
            }
        }

        private void DrawOrderBar(HudRect area)
        {
            GUI.Box(ToRect(area), GUIContent.none);
            for (int i = 0; i < OrderBar.Count; i++)
            {
                OrderButton b = OrderBar.At(i);
                string hotkey = HotkeyOf(b); // T-S6-08 : touche du profil actif
                string tip = b.Enabled ? b.NeedsCursor ? _text.Get(TacticalHudText.Cursor) : hotkey : _text.Get(TacticalHudText.Unavailable);
                string label = _text.Get(b.LabelKey) + (b.NeedsCursor && b.Enabled ? " (" + hotkey + ")" : "");
                GUI.enabled = b.Enabled && !b.NeedsCursor && !_controlsOpen;
                if (GUI.Button(ToRect(OrderBar.ButtonRect(area, i, _hud.OrderButtonPx)), new GUIContent(label, tip)))
                {
                    Issue(b);
                }
                GUI.enabled = true;
            }
        }

        // Même commande que le raccourci clavier, au tick courant (T-S6-04) ; Maj met en file comme au clavier.
        private void Issue(OrderButton button)
        {
            if (button.Action == OrderAction.Formation)
            {
                SendFormation(button.Formation);
                return;
            }
            if (button.Action == OrderAction.Ambush)
            {
                IssueAdvanced(OrderAction.Ambush, FVec2.Zero, clear: false); // T-S6-06
                return;
            }
            long tick = _sim.CurrentTick;
            for (int i = 0; i < _alive.Length; i++)
            {
                if (!_selection.IsSelected(i))
                {
                    continue;
                }
                int uid = _sim.Soldiers.UidOf(i);
                switch (button.Action)
                {
                    case OrderAction.Hold:
                        Send(InfantryCommands.Hold(tick, 0, _sequence++, uid));
                        break;
                    case OrderAction.Retreat:
                        Send(InfantryCommands.Retreat(tick, 0, _sequence++, uid, _retreat));
                        break;
                    case OrderAction.FireAtWill:
                    case OrderAction.ReturnFire:
                    case OrderAction.HoldFire:
                        FireMode mode = button.Action == OrderAction.FireAtWill ? FireMode.FireAtWill
                            : button.Action == OrderAction.ReturnFire ? FireMode.ReturnFire : FireMode.HoldFire;
                        Send(FireControl.Order(tick, 0, _sequence++, uid, mode, FVec2.Zero));
                        break;
                }
            }
        }

        private void DrawFeed(HudRect area)
        {
            long visibleTicks = (long)_hud.FeedSeconds * SoldierMovement.TicksPerSecond;
            for (int k = 0, row = 0; k < _feed.Count; k++)
            {
                TacticalEvent e = _feed.Get(k);
                if (_sim.CurrentTick - e.Tick > visibleTicks)
                {
                    break; // plus récent d'abord : les suivants sont plus vieux
                }
                string text = _text.Get(TacticalEventFeed.KeyOf(e.Kind)) + (e.Squad >= 0 ? " " + (e.Squad + 1) : "");
                GUI.Box(new Rect(area.X, area.Y + (row++ * _hud.FeedLinePx), area.Width, _hud.FeedLinePx), text);
            }
        }

        private static Rect ToRect(HudRect r) => new Rect(r.X, r.Y, r.Width, r.Height);

        private Rect Inset(HudRect r, float from, float share) =>
            new Rect(r.X + _hud.MarginPx + (r.Width * from), r.Y + 4f, (r.Width * share) - _hud.MarginPx, r.Height - 4f);

        private static Rect Bar(Rect icon, int index, float height, float share) =>
            new Rect(icon.x + 3f, icon.y + 3f + (index * height), Mathf.Clamp01(share) * (icon.width - 6f), height - 2f);

        private static void Fill(Rect r, Color color)
        {
            Color before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}
