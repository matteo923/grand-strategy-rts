using System;
using System.IO;
using Core.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Barre d'options de l'interface (T-S6-09), premier écran fait avec <see cref="UiLibrary"/> : en bas à droite,
    /// « Échelle − 100 % + » (80 à 150 %) et « Langue : Français ». Crée son <c>PanelSettings</c> et son <c>UIDocument</c> à
    /// l'exécution (aucun asset), applique l'échelle au panneau, recharge les textes au changement de langue et enregistre le
    /// choix dans <c>Application.persistentDataPath/ui/preferences.json</c>. Les écrans IMGUI de la démo lisent
    /// <see cref="ScalePercent"/> et <see cref="Text"/> pour suivre le même réglage.
    /// </summary>
    public sealed class UiOptionsBar : MonoBehaviour
    {
        private const string BuiltinFont = "LegacyRuntime.ttf";
        private const int SortingOrder = 100; // au-dessus des autres documents éventuels

        private StrictJsonReader _reader;
        private string _data;
        private UiTheme _theme;
        private UiLibrary _ui;
        private UiPreferences _prefs;
        private PanelSettings _panel;
        private VisualElement _bar;
        private Label _scaleValue;
        private TextElement _languageValue;

        /// <summary>Échelle courante de l'interface, en pourcentage (80 à 150).</summary>
        public int ScalePercent => _prefs != null ? _prefs.ScalePercent : 100;

        /// <summary>Textes de la langue courante (anglais en repli).</summary>
        public Localizer Text => _ui?.Text;

        /// <summary>Levé après un changement d'échelle ou de langue.</summary>
        public event Action Changed;

        private static string PreferencesPath => Path.Combine(Application.persistentDataPath, "ui", "preferences.json");

        /// <summary>Charge le thème et les préférences, construit la barre. <paramref name="data"/> : dossier <c>data/</c>.</summary>
        public void Initialize(StrictJsonReader reader, string data)
        {
            _reader = reader;
            _data = data;
            string themePath = Path.Combine(data, "base", "ui", "ui_theme.json");
            _theme = UiTheme.Load(reader, File.ReadAllText(themePath), themePath);
            string system = Application.systemLanguage == SystemLanguage.French ? "fr" : Localizer.FallbackLanguage;
            _prefs = File.Exists(PreferencesPath)
                ? UiPreferences.Load(_theme, reader, File.ReadAllText(PreferencesPath), PreferencesPath, system)
                : UiPreferences.Default(_theme, system);
            _ui = new UiLibrary(_theme, UiLocalization.Load(reader, data, _prefs.Language));
            Build();
        }

        /// <summary>Vrai si le point d'écran (origine en bas à gauche, comme <c>Input.mousePosition</c>) est sur la barre.</summary>
        public bool Contains(Vector2 screen)
        {
            if (_bar?.panel == null)
            {
                return false;
            }
            Vector2 p = RuntimePanelUtils.ScreenToPanel(_bar.panel, new Vector2(screen.x, Screen.height - screen.y));
            return _bar.worldBound.Contains(p);
        }

        private void Build()
        {
            _panel = ScriptableObject.CreateInstance<PanelSettings>();
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panel.sortingOrder = SortingOrder;
            _panel.scale = ScalePercent / 100f;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            VisualElement root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore; // la carte reste cliquable hors de la barre
            _ui.StyleRoot(root, Resources.GetBuiltinResource<Font>(BuiltinFont));

            int margin = _theme.SpacePx(UiTokens.SpaceM);
            _bar = _ui.Panel();
            _bar.style.position = Position.Absolute;
            _bar.style.right = margin;
            _bar.style.bottom = margin;
            VisualElement row = _ui.Row();
            row.Add(_ui.Label(UiText.Scale, UiTokens.FontSmall, UiTokens.TextMuted));
            row.Add(_ui.Spaced(_ui.Button(UiText.Smaller, () => SetScale(_theme.Scale.Decrease(ScalePercent)))));
            _scaleValue = _ui.Spaced(_ui.Value());
            _scaleValue.style.minWidth = _theme.SizePx(UiTokens.ButtonMinWidth) * 2;
            row.Add(_scaleValue);
            row.Add(_ui.Spaced(_ui.Button(UiText.Larger, () => SetScale(_theme.Scale.Increase(ScalePercent)))));
            row.Add(_ui.Spaced(_ui.Label(UiText.Language, UiTokens.FontSmall, UiTokens.TextMuted), UiTokens.SpaceL));
            Button language = _ui.Spaced(_ui.Button(null, NextLanguage)); // nom de la langue posé par Refresh
            _languageValue = language;
            row.Add(language);
            _bar.Add(row);
            root.Add(_bar);
            Refresh();
        }

        private void SetScale(int percent)
        {
            _prefs = _prefs.WithScale(percent);
            _panel.scale = percent / 100f;
            Save();
        }

        private void NextLanguage()
        {
            _prefs = _prefs.WithLanguage(_theme.Languages.Next(_prefs.Language));
            _ui.SetText(UiLocalization.Load(_reader, _data, _prefs.Language));
            Save();
        }

        private void Save()
        {
            Refresh();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath));
                File.WriteAllText(PreferencesPath, _prefs.ToJson());
            }
            catch (IOException e)
            {
                Debug.LogWarning("préférences d'interface non enregistrées : " + e.Message);
            }
            Changed?.Invoke();
        }

        // Valeurs calculées : échelle en %, nom de la langue écrit dans cette langue.
        private void Refresh()
        {
            _scaleValue.text = ScalePercent + " %";
            _languageValue.text = _ui.Text.Get(UiText.LanguageName(_prefs.Language));
        }

        private void OnDestroy()
        {
            if (_panel != null)
            {
                Destroy(_panel);
            }
        }
    }
}
