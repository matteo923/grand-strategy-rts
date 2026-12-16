using System;
using System.Collections.Generic;
using Core.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Bibliothèque de composants UI Toolkit (T-S6-09) : panneau, rangée, texte, bouton, tous stylés par les jetons du
    /// <see cref="UiTheme"/> (aucune couleur ni taille en dur). Les textes sont des clés de localisation, relues à chaque
    /// changement de langue (<see cref="SetText"/>). L'échelle (80 à 150 %) s'applique au panneau entier
    /// (<c>PanelSettings.scale</c>, voir <see cref="UiOptionsBar"/>) : les jetons restent en pixels à 100 %.
    /// </summary>
    public sealed class UiLibrary
    {
        private readonly List<TextElement> _localized = new List<TextElement>();

        public UiLibrary(UiTheme theme, Localizer text)
        {
            Theme = theme ?? throw new ArgumentNullException(nameof(theme));
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        public UiTheme Theme { get; }

        public Localizer Text { get; private set; }

        /// <summary>Change de langue : tout texte créé par la bibliothèque est relu.</summary>
        public void SetText(Localizer text)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            foreach (TextElement element in _localized)
            {
                element.text = Text.Get((string)element.userData);
            }
        }

        public Color ColorOf(string token)
        {
            UiColor c = Theme.Color(token);
            return new Color32(c.R, c.G, c.B, c.A);
        }

        /// <summary>Racine d'un document : police du jeu, texte par défaut aux jetons.</summary>
        public void StyleRoot(VisualElement root, Font font)
        {
            root.style.unityFontDefinition = FontDefinition.FromFont(font);
            root.style.color = ColorOf(UiTokens.Text);
            root.style.fontSize = Theme.FontPx(UiTokens.FontBody);
        }

        /// <summary>Panneau : fond de surface, bordure fine, coins arrondis, marge intérieure moyenne.</summary>
        public VisualElement Panel()
        {
            var panel = new VisualElement();
            panel.style.backgroundColor = ColorOf(UiTokens.Surface);
            Border(panel, UiTokens.Border);
            Padding(panel, Theme.SpacePx(UiTokens.SpaceM));
            return panel;
        }

        /// <summary>Rangée horizontale, éléments centrés et espacés de <c>space.s</c>.</summary>
        public VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        /// <summary>Texte localisé (clé), police et couleur par jetons.</summary>
        public Label Label(string key, string font = UiTokens.FontBody, string color = UiTokens.Text) =>
            Localize(StyleText(new Label(), font, color), key);

        /// <summary>Texte non localisé (valeur calculée, par exemple « 100 % »).</summary>
        public Label Value(string font = UiTokens.FontBody, string color = UiTokens.Accent) => StyleText(new Label(), font, color);

        /// <summary>Bouton au texte localisé (clé nulle : texte posé par l'appelant) ; survol éclairci par le jeton <c>color.button_hover</c>.</summary>
        public Button Button(string key, Action onClick)
        {
            var button = new Button(onClick);
            StyleText(button, UiTokens.FontBody, UiTokens.Text);
            Color normal = ColorOf(UiTokens.Button), hover = ColorOf(UiTokens.ButtonHover);
            button.style.backgroundColor = normal;
            button.style.minWidth = Theme.SizePx(UiTokens.ButtonMinWidth);
            button.style.height = Theme.SizePx(UiTokens.ButtonHeight);
            Border(button, UiTokens.Border);
            Padding(button, Theme.SpacePx(UiTokens.SpaceXs));
            button.style.paddingLeft = button.style.paddingRight = Theme.SpacePx(UiTokens.SpaceM);
            button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundColor = hover);
            button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundColor = normal);
            return key == null ? button : Localize(button, key);
        }

        /// <summary>Écart horizontal de <c>space.s</c> à gauche d'un élément de rangée.</summary>
        public T Spaced<T>(T element, string space = UiTokens.SpaceS)
            where T : VisualElement
        {
            element.style.marginLeft = Theme.SpacePx(space);
            return element;
        }

        private T StyleText<T>(T element, string font, string color)
            where T : TextElement
        {
            element.style.fontSize = Theme.FontPx(font);
            element.style.color = ColorOf(color);
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
            element.style.marginLeft = element.style.marginRight = element.style.marginTop = element.style.marginBottom = 0;
            return element;
        }

        private T Localize<T>(T element, string key)
            where T : TextElement
        {
            element.userData = key;
            element.text = Text.Get(key);
            _localized.Add(element);
            return element;
        }

        private void Border(VisualElement e, string color)
        {
            Color c = ColorOf(color);
            float width = Theme.SizePx(UiTokens.BorderWidth), radius = Theme.SizePx(UiTokens.Radius);
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c;
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = width;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = radius;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
        }

        private static void Padding(VisualElement e, float px)
        {
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = px;
        }
    }
}
