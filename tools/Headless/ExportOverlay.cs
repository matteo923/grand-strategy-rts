using System;
using System.Globalization;
using System.IO;
using Core.Data;
using Core.Math;
using Sim.Tactical.Debug;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;

namespace Tools.Headless
{
    /// <summary>
    /// Verbe <c>export-overlay &lt;calque&gt; &lt;fichier.png&gt;</c> (T-S2-07) : génère la carte du profil et de la graine
    /// donnés, rend un calque de debug (<see cref="OverlayRasterizer"/>) et l'écrit en PNG (<see cref="PngWriter"/>), sans
    /// Unity. Options : <c>--profile</c> (défaut <c>region_profile.hilly</c>), <c>--seed</c> (défaut 0), <c>--at X,Y</c>
    /// (observateur du calque <c>view</c>, défaut centre de la carte), <c>--dirty X,Y</c> (cellule marquée sale avant le
    /// rendu, pour le calque <c>dirty</c>), <c>--data</c> (dossier des données, défaut <c>data</c>).
    /// </summary>
    internal static class ExportOverlay
    {
        public const string Usage =
            "       Tools.Headless export-overlay <grid|height|slope|navigation|cover|blockers|view|dirty> <fichier.png>\n"
            + "                      [--profile ID] [--seed N] [--at X,Y] [--dirty X,Y] [--data dossier]";

        private const string DefaultProfile = "region_profile.hilly";

        public static int Run(string[] args, int start)
        {
            string? name = null, file = null, profile = DefaultProfile, data = "data";
            ulong seed = 0;
            (int X, int Y)? at = null, dirty = null;
            var seen = new System.Collections.Generic.List<string>();
            for (int i = start; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal))
                {
                    if (name == null)
                    {
                        name = a;
                    }
                    else if (file == null)
                    {
                        file = a;
                    }
                    else
                    {
                        throw new Program.UsageException($"argument en trop « {a} »");
                    }
                    continue;
                }
                if (seen.Contains(a))
                {
                    throw new Program.UsageException($"option en double : {a}");
                }
                seen.Add(a);
                string value = i + 1 < args.Length ? args[++i] : throw new Program.UsageException($"{a} : valeur manquante");
                switch (a)
                {
                    case "--profile":
                        profile = value;
                        break;
                    case "--data":
                        data = value;
                        break;
                    case "--seed":
                        seed = ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong s) ? s
                            : throw new Program.UsageException($"--seed : entier décimal positif attendu, lu « {value} »");
                        break;
                    case "--at":
                        at = Cell(a, value);
                        break;
                    case "--dirty":
                        dirty = Cell(a, value);
                        break;
                    default:
                        throw new Program.UsageException($"option inconnue pour ce verbe : {a}");
                }
            }
            if (name == null || file == null)
            {
                throw new Program.UsageException("export-overlay : calque et fichier PNG attendus");
            }
            if (!OverlayRasterizer.TryParse(name, out OverlayKind kind))
            {
                throw new Program.UsageException($"calque inconnu « {name} »");
            }
            return Export(kind, file, profile, seed, at, dirty, data);
        }

        private static int Export(OverlayKind kind, string file, string profileId, ulong seed, (int X, int Y)? at,
            (int X, int Y)? dirty, string data)
        {
            GeneratedMap generated;
            OverlayScene scene;
            DebugOverlayStyle style;
            try
            {
                var reader = new StrictJsonReader();
                DataRegistry<RegionProfile> profiles = RegionProfile.Load(reader, Read(data, "base/map/region_profiles.json", out string p), p);
                DataRegistry<PropDefinition> props = PropDefinition.Load(reader, Read(data, "base/props/props.json", out string d), d);
                style = DebugOverlayStyle.Load(reader, Read(data, "base/render/debug_overlays.json", out string o), o);
                if (!profiles.TryGetIndex(profileId, out int index))
                {
                    return Fail($"profil inconnu : {profileId}");
                }
                generated = MapGenerator.Generate(profiles[index], seed);
                scene = new OverlayScene(generated, props, style);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonDataException
                || e is System.Collections.Generic.KeyNotFoundException)
            {
                return Fail(e.Message);
            }
            var map = scene.Map;
            (int X, int Y) observer = at ?? (map.Width / 2, map.Height / 2);
            if (!map.InBounds(observer.X, observer.Y))
            {
                return Fail($"observateur ({observer.X}, {observer.Y}) hors de la carte {map.Width}×{map.Height}");
            }
            if (dirty.HasValue)
            {
                if (!map.InBounds(dirty.Value.X, dirty.Value.Y))
                {
                    return Fail($"cellule sale ({dirty.Value.X}, {dirty.Value.Y}) hors de la carte {map.Width}×{map.Height}");
                }
                scene.Layers.MarkCellDirty(dirty.Value.X, dirty.Value.Y);
            }
            var rgb = new byte[3 * map.CellCount];
            OverlayRasterizer.Render(kind, map, scene.Layers, style, observer.X, observer.Y, rgb);
            byte[] png = PngWriter.Encode(map.Width, map.Height, rgb);
            try
            {
                File.WriteAllBytes(file, png);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Fail(e.Message);
            }
            Console.WriteLine(new JsonOutput()
                .Add("verb", "export-overlay")
                .Add("overlay", OverlayRasterizer.Name(kind))
                .Add("profile", profileId)
                .Add("seed", seed)
                .Add("width", map.Width)
                .Add("height", map.Height)
                .Add("observer_x", observer.X)
                .Add("observer_y", observer.Y)
                .AddHash("map_hash", generated.ComputeHash())
                .AddHash("image_hash", XxHash64.Hash(rgb))
                .Add("file", file)
                .Add("bytes", png.Length));
            return 0;
        }

        private static (int X, int Y) Cell(string option, string value)
        {
            string[] parts = value.Split(',');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int y))
            {
                throw new Program.UsageException($"{option} : « X,Y » attendu (entiers positifs), lu « {value} »");
            }
            return (x, y);
        }

        private static string Read(string root, string relative, out string path)
        {
            path = Path.Combine(root, relative).Replace('\\', '/');
            return File.ReadAllText(path);
        }

        private static int Fail(string message)
        {
            Console.WriteLine(new JsonOutput().Add("verb", "export-overlay").Add("error", message));
            return 1;
        }
    }
}
