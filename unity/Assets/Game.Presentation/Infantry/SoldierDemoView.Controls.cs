using System;
using Core.Data;
using Game.Presentation.Controls;
using UnityEngine;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// T-S6-08 : raccourcis reconfigurables de la démo. Les touches passent par les actions de <c>data/base/input/input_actions.json</c>
    /// et le profil actif (<see cref="KeyboardActions"/>). F12 (action <c>action.controls.open</c>, refusée sous contrôle direct) ouvre
    /// l'écran de remappage : un clic sur un emplacement attend une touche (Échap annule, Retour arrière efface, une touche de
    /// modification seule se prend au relâcher) ; une touche déjà prise dans un contexte en conflit y est retirée, et c'est dit ;
    /// « Tout rétablir », « Enregistrer », « Profil suivant », « Nouveau profil ». Pendant l'écran, ordres et sélection sont coupés.
    /// </summary>
    public sealed partial class SoldierDemoView
    {
        // Ordre de ActIds : présentation, pas des valeurs de jeu.
        private enum Act
        {
            ControlsOpen, Pause, Faster, Slower, DirectToggle, Forward, Back, Left, Right, Run, Reload, Crouch, Prone, Fire, Aim,
            Hold, Garrison, Retreat, Follow, AtWill, ReturnFire, HoldFire, Sector, Arc, ArcClear, Ground, GroundClear, Ambush,
            AmbushClear, TakeCover,
        }

        private static readonly string[] ActIds =
        {
            "action.controls.open", "action.speed.pause", "action.speed.faster", "action.speed.slower", "action.direct.toggle",
            "action.direct.forward", "action.direct.back", "action.direct.left", "action.direct.right", "action.direct.run",
            "action.direct.reload", "action.direct.crouch", "action.direct.prone", "action.direct.fire", "action.direct.aim",
            "action.order.hold", "action.order.garrison", "action.order.retreat", "action.order.follow", "action.fire_mode.at_will",
            "action.fire_mode.return", "action.fire_mode.hold", "action.fire_mode.sector", "action.order.fire_arc",
            "action.order.fire_arc_clear", "action.order.ground_fire", "action.order.ground_fire_clear", "action.order.ambush",
            "action.order.ambush_clear", "action.order.take_cover",
        };

        private const float ControlsWidth = 0.6f; // part de l'écran
        private const float ControlsHeight = 0.75f;

        private KeyboardActions _keys;
        private int[] _act;
        private int[] _actionRows; // actions triées par contexte puis identifiant
        private KeyCode[] _captureCodes;
        private KeyCode _cancelCode;
        private bool _controlsOpen;
        private int _captureAction = -1;
        private int _captureSlot;
        private int _captureFrame;
        private string _controlsNote = string.Empty;
        private Vector2 _controlsScroll;

        private bool KeyDown(Act a) => _keys.Pressed(_act[(int)a]);

        private bool KeyHeld(Act a) => _keys.Held(_act[(int)a]);

        private void LoadControls(StrictJsonReader reader, string data)
        {
            _keys = KeyboardActions.Load(reader, data);
            _act = new int[ActIds.Length];
            for (int i = 0; i < ActIds.Length; i++)
            {
                _act[i] = _keys.Action(ActIds[i]);
            }
            InputActionSet set = _keys.Set;
            _actionRows = new int[set.Count];
            var contexts = new string[set.Count];
            for (int a = 0; a < set.Count; a++)
            {
                _actionRows[a] = a;
                contexts[a] = set.ContextAt(a) + " " + set.IdAt(a);
            }
            Array.Sort(contexts, _actionRows, StringComparer.Ordinal);
            Enum.TryParse(set.CancelKey.Key, false, out _cancelCode);
            var codes = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            _captureCodes = Array.FindAll(codes, c => c != KeyCode.None && c < KeyCode.JoystickButton0);
        }

        /// <summary>Ouvre ou ferme l'écran ; pendant une capture, lit la touche. Vrai si l'écran est ouvert.</summary>
        private bool HandleControls()
        {
            if (_captureAction >= 0)
            {
                Capture();
                return true;
            }
            bool toggle = _keys.PressedAlways(_act[(int)Act.ControlsOpen]) || (_controlsOpen && Input.GetKeyDown(_cancelCode));
            if (toggle && (_controlsOpen || _controlled < 0))
            {
                _controlsOpen = !_controlsOpen;
                _controlsNote = string.Empty;
            }
            _keys.Suspended = _controlsOpen;
            return _controlsOpen;
        }

        private void Capture()
        {
            if (Time.frameCount == _captureFrame)
            {
                return; // le clic qui a lancé la capture
            }
            KeyModifiers held = KeyboardActions.HeldModifiers();
            foreach (KeyCode code in _captureCodes)
            {
                bool modifier = code == KeyCode.LeftShift || code == KeyCode.RightShift || code == KeyCode.LeftControl
                    || code == KeyCode.RightControl || code == KeyCode.LeftAlt || code == KeyCode.RightAlt;
                // Une touche de modification seule se prend au relâcher : enfoncée, elle peut préparer Ctrl+V.
                if ((modifier ? Input.GetKeyUp(code) : Input.GetKeyDown(code)) && KeyBinding.TryParse(code.ToString(), out KeyBinding b))
                {
                    Assign(modifier ? new KeyBinding(b.Key, KeyModifiers.None) : new KeyBinding(b.Key, held));
                    return;
                }
            }
        }

        private void Assign(KeyBinding binding)
        {
            InputActionSet set = _keys.Set;
            if (binding == set.ClearKey)
            {
                binding = KeyBinding.None;
            }
            if (binding != set.CancelKey)
            {
                RebindResult r = _keys.Profile.Rebind(_captureAction, _captureSlot, binding);
                _controlsNote = r.Displaced >= 0 && r.Displaced != _captureAction
                    ? _text.Get(ControlsText.Displaced) + " : " + _text.Get(set.NameAt(r.Displaced)) : string.Empty;
                _keys.Use(_keys.Profile);
            }
            _captureAction = -1;
        }

        private Rect ControlsRect() => new Rect(Screen.width * (1f - ControlsWidth) * 0.5f, Screen.height * (1f - ControlsHeight) * 0.5f,
            Screen.width * ControlsWidth, Screen.height * ControlsHeight);

        /// <summary>Libellé du raccourci d'un bouton de la barre d'ordres, lu dans le profil actif.</summary>
        private string HotkeyOf(OrderButton button)
        {
            Act? act = button.Action switch
            {
                OrderAction.FireArc => Act.Arc,
                OrderAction.GroundFire => Act.Ground,
                OrderAction.Ambush => Act.Ambush,
                OrderAction.TakeCover => Act.TakeCover,
                OrderAction.Hold => Act.Hold,
                OrderAction.Garrison => Act.Garrison,
                OrderAction.Retreat => Act.Retreat,
                OrderAction.Follow => Act.Follow,
                OrderAction.FireAtWill => Act.AtWill,
                OrderAction.ReturnFire => Act.ReturnFire,
                OrderAction.HoldFire => Act.HoldFire,
                OrderAction.CoverSector => Act.Sector,
                _ => null, // formations : Alt+chiffre, pas encore reconfigurables
            };
            return act.HasValue ? _keys.Label(_act[(int)act.Value]) : button.Hotkey;
        }

        private void DrawControls()
        {
            if (!_controlsOpen)
            {
                return;
            }
            InputActionSet set = _keys.Set;
            InputProfile profile = _keys.Profile;
            Rect area = ControlsRect();
            float line = _hud.FeedLinePx + 4f, m = _hud.MarginPx;
            GUI.Box(area, _text.Get(ControlsText.Title));
            float y = area.y + line + m, w = area.width - (2f * m), x = area.x + m;
            GUI.Label(new Rect(x, y, w * 0.4f, line), _text.Get(ControlsText.Profile) + " : " + profile.Name);
            if (GUI.Button(new Rect(x + (w * 0.4f), y, w * 0.2f, line), _text.Get(ControlsText.NextProfile)))
            {
                NextProfile();
            }
            if (GUI.Button(new Rect(x + (w * 0.6f), y, w * 0.2f, line), _text.Get(ControlsText.NewProfile)))
            {
                NewProfile();
            }
            if (GUI.Button(new Rect(x + (w * 0.8f), y, w * 0.2f, line), _text.Get(ControlsText.Close)))
            {
                _controlsOpen = false;
                _captureAction = -1;
            }
            y += line + m;
            float bottom = area.yMax - (2f * line) - (2f * m);
            var view = new Rect(x, y, w, bottom - y);
            var content = new Rect(0f, 0f, w - 20f, (set.Count + 3) * line * 2f);
            _controlsScroll = GUI.BeginScrollView(view, _controlsScroll, content);
            float cy = 0f;
            string context = null;
            foreach (int a in _actionRows)
            {
                if (set.ContextAt(a) != context)
                {
                    context = set.ContextAt(a);
                    GUI.Label(new Rect(0f, cy, content.width, line), _text.Get(ControlsText.Context(context)));
                    cy += line;
                }
                GUI.Label(new Rect(m, cy, content.width * 0.45f, line), _text.Get(set.NameAt(a)));
                float slotWidth = content.width * 0.55f / set.Slots;
                for (int s = 0; s < set.Slots; s++)
                {
                    bool capturing = _captureAction == a && _captureSlot == s;
                    KeyBinding b = profile.Get(a, s);
                    string label = capturing ? "…" : b.IsEmpty ? _text.Get(ControlsText.Unbound) : b.ToString();
                    if (GUI.Button(new Rect((content.width * 0.45f) + (s * slotWidth), cy, slotWidth - 2f, line), label) && !capturing)
                    {
                        _captureAction = a;
                        _captureSlot = s;
                        _captureFrame = Time.frameCount;
                        _controlsNote = string.Empty;
                    }
                }
                cy += line;
            }
            GUI.EndScrollView();
            string note = _captureAction >= 0 ? _text.Get(ControlsText.PressKey) : _controlsNote;
            GUI.Label(new Rect(x, bottom + m, w, line), note);
            if (GUI.Button(new Rect(x, bottom + line + m, w * 0.5f - 2f, line), _text.Get(ControlsText.Defaults)))
            {
                profile.ResetAll();
                _keys.Use(profile);
            }
            if (GUI.Button(new Rect(x + (w * 0.5f), bottom + line + m, w * 0.5f, line), _text.Get(ControlsText.Save)))
            {
                _keys.Store.Save(profile);
                _keys.Store.ActiveName = profile.Name;
            }
        }

        // Profil suivant parmi les sauvegardés (ordre ordinal), en boucle ; le profil courant non sauvegardé est perdu.
        private void NextProfile()
        {
            string[] names = _keys.Store.Names();
            if (names.Length == 0)
            {
                return;
            }
            int at = Array.IndexOf(names, _keys.Profile.Name);
            string next = names[(at + 1) % names.Length];
            try
            {
                _keys.Use(_keys.Store.Load(_keys.Set, new StrictJsonReader(), next));
                _keys.Store.ActiveName = next;
            }
            catch (JsonDataException e)
            {
                _controlsNote = e.Message;
            }
        }

        // Nouveau profil aux défauts, nommé profil-N (premier N libre), enregistré et actif.
        private void NewProfile()
        {
            string[] names = _keys.Store.Names();
            int n = 1;
            while (Array.IndexOf(names, "profil-" + n) >= 0)
            {
                n++;
            }
            InputProfile profile = InputProfile.CreateDefault(_keys.Set, "profil-" + n);
            _keys.Store.Save(profile);
            _keys.Store.ActiveName = profile.Name;
            _keys.Use(profile);
        }
    }
}
