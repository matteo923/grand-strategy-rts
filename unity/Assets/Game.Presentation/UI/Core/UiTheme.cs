#nullable enable
using System;
using Core.Data;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Thème de la bibliothèque d'interface (T-S6-09), lu dans <c>data/base/ui/ui_theme.json</c> : jetons de couleur
    /// (<c>color.</c>), de police (<c>font.</c>), d'espacement (<c>space.</c>) et de taille (<c>size.</c>), en pixels à
    /// l'échelle 100 % ; échelle (<see cref="UiScale"/>) et langues (<see cref="UiLanguages"/>). Les composants ne lisent
    /// leurs couleurs et tailles qu'ici : un jeton inconnu lève une exception. Sans <c>UnityEngine</c>, compilé aussi par
    /// <c>tests/unit</c>.
    /// </summary>
    public sealed class UiTheme
    {
        private readonly string[] _colorIds;
        private readonly UiColor[] _colors;
        private readonly Family _fonts;
        private readonly Family _spacings;
        private readonly Family _sizes;

        private UiTheme(JsonValue root)
        {
            JsonValue colors = root.Get("colors");
            _colorIds = new string[colors.Count];
            var values = new UiColor[colors.Count];
            for (int i = 0; i < colors.Count; i++)
            {
                _colorIds[i] = Id(colors[i], "color.");
                JsonValue c = colors[i].Get("rgba");
                if (c.Count != 4)
                {
                    throw c.Error("couleur : quatre entiers [r, v, b, a] attendus");
                }
                values[i] = new UiColor((byte)c[0].AsInt(), (byte)c[1].AsInt(), (byte)c[2].AsInt(), (byte)c[3].AsInt());
            }
            int[] order = Sort(_colorIds, colors);
            _colors = new UiColor[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                _colors[i] = values[order[i]];
            }
            _fonts = Family.Load(root.Get("font_sizes"), "font.");
            _spacings = Family.Load(root.Get("spacings"), "space.");
            _sizes = Family.Load(root.Get("sizes"), "size.");
            MinFontPx = root.Get("min_font_px").AsInt();
            for (int i = 0; i < _fonts.Px.Length; i++)
            {
                if (_fonts.Px[i] < MinFontPx)
                {
                    throw root.Get("font_sizes").Error($"« {_fonts.Ids[i]} » sous le minimum de {MinFontPx} px");
                }
            }
            Scale = UiScale.Load(root.Get("scale"));
            Languages = UiLanguages.Load(root.Get("languages"));
        }

        /// <summary>Taille de police minimale à 100 % (accessibilité : corps de texte de 14 px au moins).</summary>
        public int MinFontPx { get; }

        public UiScale Scale { get; }

        public UiLanguages Languages { get; }

        public static UiTheme Load(IJsonReader reader, string text, string source) => new UiTheme(reader.Parse(text, source));

        public UiColor Color(string id) => _colors[Find(_colorIds, id)];

        public int FontPx(string id) => _fonts.Px[Find(_fonts.Ids, id)];

        public int SpacePx(string id) => _spacings.Px[Find(_spacings.Ids, id)];

        public int SizePx(string id) => _sizes.Px[Find(_sizes.Ids, id)];

        private static int Find(string[] ids, string? id)
        {
            int i = id == null ? -1 : Array.BinarySearch(ids, id, StringComparer.Ordinal);
            if (i < 0)
            {
                throw new ArgumentException("jeton de style inconnu : " + id, nameof(id));
            }
            return i;
        }

        private static string Id(JsonValue token, string prefix)
        {
            string id = token.Get("id").AsString();
            if (!id.StartsWith(prefix, StringComparison.Ordinal) || id.Length == prefix.Length)
            {
                throw token.Error($"jeton « {id} » : forme {prefix}<nom> attendue");
            }
            return id;
        }

        // Trie les identifiants en place, refuse les doublons ; rend l'ordre d'origine.
        private static int[] Sort(string[] ids, JsonValue list)
        {
            var order = new int[ids.Length];
            var sorted = (string[])ids.Clone();
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }
            Array.Sort(sorted, order, StringComparer.Ordinal);
            for (int i = 0; i < order.Length; i++)
            {
                if (i > 0 && sorted[i] == sorted[i - 1])
                {
                    throw list[order[i]].Error("jeton en double : " + sorted[i]);
                }
            }
            Array.Copy(sorted, ids, ids.Length);
            return order;
        }

        private sealed class Family
        {
            public string[] Ids = Array.Empty<string>();
            public int[] Px = Array.Empty<int>();

            public static Family Load(JsonValue list, string prefix)
            {
                var ids = new string[list.Count];
                var px = new int[list.Count];
                for (int i = 0; i < ids.Length; i++)
                {
                    ids[i] = Id(list[i], prefix);
                    px[i] = list[i].Get("px").AsInt();
                }
                int[] order = Sort(ids, list);
                var family = new Family { Ids = ids, Px = new int[px.Length] };
                for (int i = 0; i < order.Length; i++)
                {
                    family.Px[i] = px[order[i]];
                }
                return family;
            }
        }
    }
}
