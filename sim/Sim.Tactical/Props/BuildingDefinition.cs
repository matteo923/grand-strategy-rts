using System.Collections.Generic;
using Core.Data;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Type de bâtiment (T-S2-02), lu dans <c>data/base/props/buildings.json</c> (schéma
    /// <c>data/schemas/buildings.schema.json</c>) : emprise rectangulaire en centimètres et ensemble ordonné de segments
    /// (<see cref="BuildingSegment"/> : murs, toit, étages) avec points de vie et fenêtres de garnison. Une fenêtre n'est
    /// admise que sur un mur et dans l'emprise. Immuable ; les bâtiments posés sur la carte sont dans <see cref="BuildingLayer"/>.
    /// </summary>
    public sealed class BuildingDefinition
    {
        private static readonly string[] KindNames = { "wall", "roof", "floor" }; // indice = SegmentKind

        private readonly BuildingSegment[] _segments;

        private BuildingDefinition(string id, string nameKey, int widthCm, int depthCm, BuildingSegment[] segments)
        {
            Id = id;
            NameKey = nameKey;
            WidthCm = widthCm;
            DepthCm = depthCm;
            _segments = segments;
            for (int s = 0; s < segments.Length; s++)
            {
                WindowCount += segments[s].Windows.Count;
            }
        }

        public string Id { get; }

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameKey { get; }

        /// <summary>Emprise le long de l'axe x local, en centimètres.</summary>
        public int WidthCm { get; }

        /// <summary>Emprise le long de l'axe y local, en centimètres.</summary>
        public int DepthCm { get; }

        /// <summary>Segments dans l'ordre du fichier : leur rang est leur numéro dans <see cref="BuildingLayer"/>.</summary>
        public IReadOnlyList<BuildingSegment> Segments => _segments;

        /// <summary>Nombre total d'emplacements de fenêtres (capacité de garnison du bâtiment intact).</summary>
        public int WindowCount { get; }

        /// <summary>Lit un document <c>{"entries": [...]}</c> de types de bâtiments ; une valeur invalide lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<BuildingDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<BuildingDefinition>.Load(reader, text, source, Parse);

        /// <summary>Construit un type depuis une entrée JSON (identifiant compris).</summary>
        public static BuildingDefinition Parse(JsonValue entry)
        {
            int width = PropJson.Int(entry, "width_cm", 1, int.MaxValue);
            int depth = PropJson.Int(entry, "depth_cm", 1, int.MaxValue);
            JsonValue list = entry.Get("segments");
            if (list.Count == 0)
            {
                throw list.Error("un bâtiment a au moins un segment");
            }
            var segments = new BuildingSegment[list.Count];
            for (int s = 0; s < segments.Length; s++)
            {
                JsonValue node = list[s];
                SegmentKind kind = ParseKind(node.Get("kind"));
                JsonValue windowList = node.Get("windows");
                if (windowList.Count > 0 && kind != SegmentKind.Wall)
                {
                    throw windowList.Error("seul un mur porte des fenêtres");
                }
                var windows = new WindowSlot[windowList.Count];
                for (int w = 0; w < windows.Length; w++)
                {
                    windows[w] = new WindowSlot(PropJson.Int(windowList[w], "x_cm", 0, width), PropJson.Int(windowList[w], "y_cm", 0, depth));
                }
                segments[s] = new BuildingSegment(kind, PropJson.Int(node, "level", 0, int.MaxValue),
                    PropJson.Int(node, "hit_points", 1, int.MaxValue), windows);
            }
            return new BuildingDefinition(entry.Get("id").AsString(), entry.Get("name").AsString(), width, depth, segments);
        }

        private static SegmentKind ParseKind(JsonValue node)
        {
            string text = node.AsString();
            for (int k = 0; k < KindNames.Length; k++)
            {
                if (text == KindNames[k])
                {
                    return (SegmentKind)k;
                }
            }
            throw node.Error($"nature de segment inconnue « {text} » (attendu : wall, roof, floor)");
        }
    }
}
