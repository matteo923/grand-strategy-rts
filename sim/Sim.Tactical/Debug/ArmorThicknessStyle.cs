using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Debug
{
    /// <summary>
    /// Aide visuelle du blindage (T-S5-09), lue dans <c>data/base/render/armor_view.json</c> (schéma
    /// <c>data/schemas/armor_view.schema.json</c>) : mode d'affichage des épaisseurs (couleur d'une face selon son épaisseur
    /// nominale, par bandes croissantes), jauge de chance de percer (couleur de 0 à 1, tailles), couleurs des camps et
    /// disposition des véhicules de la démo. Couleurs en entiers <c>0xRRGGBB</c>, comme <see cref="DebugOverlayStyle"/>.
    /// Contrôles que le schéma n'exprime pas : bandes strictement croissantes. Immuable, sans Unity.
    /// </summary>
    public sealed class ArmorThicknessStyle
    {
        private static readonly string[] RootKeys =
        {
            "open_color", "bands", "thickest_color", "face_depth_m", "side_colors", "gauge", "demo", "certainty", "sources",
        };

        private static readonly string[] BandKeys = { "below_mm", "color" };
        private static readonly string[] GaugeKeys = { "low_color", "high_color", "empty_color", "length_m", "height_m", "lift_m" };
        private static readonly string[] DemoKeys = { "vehicle", "side", "offset_m", "yaw_deg" };

        private readonly Fix[] _below;
        private readonly int[] _bandColor;
        private readonly int[] _sideColor = new int[2];
        private readonly int _gaugeLow, _gaugeHigh;
        private readonly string[] _demoVehicle;
        private readonly int[] _demoSide;
        private readonly FVec2[] _demoOffset;
        private readonly Fix[] _demoYaw;

        private ArmorThicknessStyle(JsonValue root)
        {
            OnlyKeys(root, RootKeys);
            OpenColor = Color(root.Get("open_color"));
            JsonValue bands = root.Get("bands");
            if (bands.Count == 0)
            {
                throw bands.Error("au moins une bande d'épaisseur");
            }
            _below = new Fix[bands.Count];
            _bandColor = new int[bands.Count];
            for (int i = 0; i < bands.Count; i++)
            {
                OnlyKeys(bands[i], BandKeys);
                JsonValue below = bands[i].Get("below_mm");
                _below[i] = below.AsFix();
                if (_below[i] <= (i == 0 ? Fix.Zero : _below[i - 1]))
                {
                    throw below.Error("« below_mm » : bandes positives et strictement croissantes");
                }
                _bandColor[i] = Color(bands[i].Get("color"));
            }
            ThickestColor = Color(root.Get("thickest_color"));
            FaceDepthM = Positive(root.Get("face_depth_m"));
            JsonValue sides = root.Get("side_colors");
            if (sides.Count != 2)
            {
                throw sides.Error("« side_colors » : une couleur par camp (2)");
            }
            _sideColor[0] = Color(sides[0]);
            _sideColor[1] = Color(sides[1]);

            JsonValue gauge = root.Get("gauge");
            OnlyKeys(gauge, GaugeKeys);
            _gaugeLow = Color(gauge.Get("low_color"));
            _gaugeHigh = Color(gauge.Get("high_color"));
            GaugeEmptyColor = Color(gauge.Get("empty_color"));
            GaugeLengthM = Positive(gauge.Get("length_m"));
            GaugeHeightM = Positive(gauge.Get("height_m"));
            GaugeLiftM = gauge.Get("lift_m").AsFix();

            JsonValue demo = root.Get("demo");
            int n = demo.Count;
            _demoVehicle = new string[n];
            _demoSide = new int[n];
            _demoOffset = new FVec2[n];
            _demoYaw = new Fix[n];
            for (int i = 0; i < n; i++)
            {
                OnlyKeys(demo[i], DemoKeys);
                _demoVehicle[i] = demo[i].Get("vehicle").AsString();
                JsonValue side = demo[i].Get("side");
                _demoSide[i] = side.AsInt();
                if (_demoSide[i] < 0 || _demoSide[i] > 1)
                {
                    throw side.Error("« side » : camp 0 ou 1");
                }
                JsonValue offset = demo[i].Get("offset_m");
                if (offset.Count != 2)
                {
                    throw offset.Error("« offset_m » : deux composantes (x, y)");
                }
                _demoOffset[i] = new FVec2(offset[0].AsFix(), offset[1].AsFix());
                _demoYaw[i] = demo[i].Get("yaw_deg").AsFix();
            }
        }

        /// <summary>Couleur d'une face ouverte (0 mm).</summary>
        public int OpenColor { get; }

        /// <summary>Couleur au-delà de la dernière bande.</summary>
        public int ThickestColor { get; }

        /// <summary>Épaisseur dessinée d'une face colorée, en m.</summary>
        public Fix FaceDepthM { get; }

        public int BandCount => _below.Length;

        /// <summary>Épaisseur (exclue) sous laquelle une face prend la couleur de la bande <paramref name="band"/>, en mm.</summary>
        public Fix BandBelowMm(int band) => _below[band];

        public int GaugeEmptyColor { get; }

        public Fix GaugeLengthM { get; }

        public Fix GaugeHeightM { get; }

        /// <summary>Hauteur de la jauge au-dessus du véhicule, en m.</summary>
        public Fix GaugeLiftM { get; }

        /// <summary>Nombre de véhicules posés par la démo.</summary>
        public int DemoCount => _demoVehicle.Length;

        public string DemoVehicle(int i) => _demoVehicle[i];

        public int DemoSide(int i) => _demoSide[i];

        /// <summary>Décalage depuis le centre de la carte, en m.</summary>
        public FVec2 DemoOffset(int i) => _demoOffset[i];

        /// <summary>Cap de la coque, en degrés depuis +x vers +y.</summary>
        public Fix DemoYawDeg(int i) => _demoYaw[i];

        /// <summary>Couleur du camp <paramref name="side"/> (0 ou 1) hors du mode épaisseurs.</summary>
        public int SideColor(int side) => _sideColor[side];

        /// <summary>Couleur d'une face d'épaisseur nominale <paramref name="thicknessMm"/> : ouverte, bande, ou la plus épaisse.</summary>
        public int ColorOf(Fix thicknessMm)
        {
            if (thicknessMm <= Fix.Zero)
            {
                return OpenColor;
            }
            for (int i = 0; i < _below.Length; i++)
            {
                if (thicknessMm < _below[i])
                {
                    return _bandColor[i];
                }
            }
            return ThickestColor;
        }

        /// <summary>Couleur de la jauge pour <paramref name="chance"/> (bornée à [0, 1]), interpolée composante par composante.</summary>
        public int GaugeColor(Fix chance)
        {
            Fix c = Fix.Min(Fix.One, Fix.Max(Fix.Zero, chance));
            int rgb = 0;
            for (int shift = 16; shift >= 0; shift -= 8)
            {
                int a = (_gaugeLow >> shift) & 255, b = (_gaugeHigh >> shift) & 255;
                int v = a + (int)((Fix)(b - a) * c);
                rgb |= v << shift;
            }
            return rgb;
        }

        public static ArmorThicknessStyle Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new ArmorThicknessStyle(reader.Parse(text, source));
        }

        private static void OnlyKeys(JsonValue node, string[] allowed)
        {
            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(allowed, node.NameAt(i)) < 0)
                {
                    throw node.ValueAt(i).Error($"clé « {node.NameAt(i)} » inattendue");
                }
            }
        }

        private static Fix Positive(JsonValue node)
        {
            Fix v = node.AsFix();
            if (v <= Fix.Zero)
            {
                throw node.Error("valeur strictement positive attendue");
            }
            return v;
        }

        private static int Color(JsonValue node)
        {
            if (node.Count != 3)
            {
                throw node.Error("trois composantes RVB attendues");
            }
            int rgb = 0;
            for (int i = 0; i < 3; i++)
            {
                int c = node[i].AsInt();
                if (c < 0 || c > 255)
                {
                    throw node[i].Error($"composante {c} hors de 0 à 255");
                }
                rgb = (rgb << 8) | c;
            }
            return rgb;
        }
    }
}
