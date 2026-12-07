using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Text;
using Core.Data;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Format de carte <c>.tmap</c> (T-S2-08) : une <see cref="GeneratedMap"/> cuite sur disque, relue sans la régénérer.
    /// Disposition : signature <c>"TMAP"</c>, longueur de l'en-tête (int32 little-endian), en-tête JSON UTF-8 sans BOM
    /// (format, version, largeur, hauteur, profil, graine en texte décimal, <c>map_hash</c> en 16 chiffres hexadécimaux,
    /// noms des calques et des listes, taille du bloc), puis le bloc binaire little-endian : calques plans de
    /// <c>CellCount</c> valeurs chacun (hauteur int32 en cm, sol, humidité, obstacles, bois sur un octet), puis les
    /// listes (nombre int32 puis valeurs int32) : arbres, maisons, points d'intérêt, apparitions, fortifications.
    /// Le hash de carte est <see cref="GeneratedMap.ComputeHash"/> ; la lecture le recalcule et refuse tout écart.
    /// Changer la disposition impose une nouvelle <see cref="FormatVersion"/>.
    /// </summary>
    public static class TacticalMapFile
    {
        /// <summary>Version du format ; un autre numéro est refusé à la lecture.</summary>
        public const int FormatVersion = 1;

        /// <summary>Extension des fichiers de carte.</summary>
        public const string Extension = ".tmap";

        /// <summary>En-tête JSON plafonné (un en-tête normal fait moins de 1 Ko) : protège contre une longueur absurde.</summary>
        private const int MaxHeaderBytes = 1 << 16;

        private static readonly byte[] Magic = { (byte)'T', (byte)'M', (byte)'A', (byte)'P' };

        private static readonly string[] Layers = { "height_cm:i32", "ground:u8", "wetness:u8", "blockers:u8", "woods:u8" };

        private static readonly string[] Lists = { "trees", "houses", "points_of_interest", "spawns", "fortifications" };

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static void Write(GeneratedMap generated, Stream output)
        {
            if (generated == null)
            {
                throw new ArgumentNullException(nameof(generated));
            }
            TacticalMap map = generated.Map;
            int cells = map.CellCount;
            long payload = 8L * cells + 4L * (5 + generated.Trees.Length + generated.Houses.Length
                + generated.PointsOfInterest.Length + generated.Spawns.Length + generated.Fortifications.Length);
            byte[] header = StrictUtf8.GetBytes(Header(generated, payload));
            var block = new byte[payload];
            Span<byte> b = block;
            for (int i = 0; i < cells; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(b.Slice(4 * i), map.Heights[i]);
                b[4 * cells + i] = (byte)map.Grounds[i];
                b[5 * cells + i] = map.Wetness[i];
                b[6 * cells + i] = (byte)map.Blockers[i];
            }
            generated.Woods.CopyTo(b.Slice(7 * cells));
            int at = 8 * cells;
            at = WriteList(b, at, generated.Trees);
            at = WriteList(b, at, generated.Houses);
            at = WriteList(b, at, generated.PointsOfInterest);
            at = WriteList(b, at, generated.Spawns);
            WriteList(b, at, generated.Fortifications);

            Span<byte> length = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(length, header.Length);
            output.Write(Magic, 0, Magic.Length);
            output.Write(length);
            output.Write(header, 0, header.Length);
            output.Write(block, 0, block.Length);
        }

        /// <summary>Lit une carte ; tout fichier abîmé, tronqué, d'un autre format ou au hash faux lève <see cref="InvalidDataException"/>.</summary>
        public static GeneratedMap Read(Stream input)
        {
            var four = new byte[4];
            ReadExactly(input, four);
            if (!four.AsSpan().SequenceEqual(Magic))
            {
                throw new InvalidDataException("pas une carte .tmap (signature TMAP absente)");
            }
            ReadExactly(input, four);
            int headerLength = BinaryPrimitives.ReadInt32LittleEndian(four);
            if (headerLength <= 0 || headerLength > MaxHeaderBytes)
            {
                throw new InvalidDataException($"longueur d'en-tête invalide : {headerLength}");
            }
            var headerBytes = new byte[headerLength];
            ReadExactly(input, headerBytes);
            JsonValue h;
            string profile;
            ulong seed, expectedHash;
            int width, height;
            long payload;
            try
            {
                h = new StrictJsonReader().Parse(StrictUtf8.GetString(headerBytes), "en-tête .tmap");
                if (h.Get("format").AsString() != "tmap")
                {
                    throw new InvalidDataException("champ format différent de « tmap »");
                }
                int version = h.Get("version").AsInt();
                if (version != FormatVersion)
                {
                    throw new InvalidDataException($"version de format {version} non prise en charge (attendue {FormatVersion})");
                }
                CheckNames(h.Get("layers"), Layers, "layers");
                CheckNames(h.Get("lists"), Lists, "lists");
                width = h.Get("width").AsInt();
                height = h.Get("height").AsInt();
                profile = h.Get("profile").AsString();
                seed = ParseULong(h.Get("seed").AsString(), NumberStyles.None, "seed");
                expectedHash = ParseULong(h.Get("map_hash").AsString(), NumberStyles.AllowHexSpecifier, "map_hash");
                payload = h.Get("payload_bytes").AsLong();
            }
            catch (Exception e) when (e is JsonDataException || e is DecoderFallbackException || e is System.Collections.Generic.KeyNotFoundException)
            {
                throw new InvalidDataException($"en-tête .tmap invalide : {e.Message}", e);
            }
            if (width < TacticalMap.MinSize || width > TacticalMap.MaxSize || height < TacticalMap.MinSize || height > TacticalMap.MaxSize)
            {
                throw new InvalidDataException($"taille de carte {width}×{height} hors des bornes [{TacticalMap.MinSize}, {TacticalMap.MaxSize}]");
            }
            var map = new TacticalMap(width, height);
            int cells = map.CellCount;
            if (payload < 8L * cells + 20 || payload > 8L * cells + 20 + 4L * 8 * cells)
            {
                throw new InvalidDataException($"taille de bloc invalide : {payload} octets");
            }
            var block = new byte[payload];
            ReadExactly(input, block);
            if (input.ReadByte() != -1)
            {
                throw new InvalidDataException("octets en trop après le bloc de la carte");
            }

            ReadOnlySpan<byte> b = block;
            for (int i = 0; i < cells; i++)
            {
                map.Heights[i] = BinaryPrimitives.ReadInt32LittleEndian(b.Slice(4 * i));
                byte ground = b[4 * cells + i];
                if (ground > (byte)GroundType.Cobblestone)
                {
                    throw new InvalidDataException($"sol inconnu {ground} à la cellule {i}");
                }
                map.Grounds[i] = (GroundType)ground;
                map.Wetness[i] = b[5 * cells + i];
                map.Blockers[i] = (BlockerFlags)b[6 * cells + i];
            }
            byte[] woods = b.Slice(7 * cells, cells).ToArray();
            int at = 8 * cells;
            int[] trees = ReadList(b, ref at, cells, true);
            int[] houses = ReadList(b, ref at, cells, false);
            int[] pois = ReadList(b, ref at, cells, true);
            int[] spawns = ReadList(b, ref at, cells, true);
            int[] forts = ReadList(b, ref at, cells, true);
            if (at != b.Length)
            {
                throw new InvalidDataException($"bloc de {b.Length} octets, {at} lus");
            }
            if (houses.Length % 4 != 0)
            {
                throw new InvalidDataException($"maisons : {houses.Length} entiers, multiple de 4 attendu");
            }
            var generated = new GeneratedMap(profile, seed, map, woods, trees, houses, pois, spawns, forts);
            ulong actual = generated.ComputeHash();
            if (actual != expectedHash)
            {
                throw new InvalidDataException($"hash de carte {actual:x16} différent de l'en-tête ({expectedHash:x16}) : fichier abîmé");
            }
            return generated;
        }

        private static string Header(GeneratedMap g, long payload)
        {
            foreach (char c in g.ProfileId)
            {
                if (c < 0x20 || c > 0x7E || c == '"' || c == '\\')
                {
                    throw new ArgumentException($"identifiant de profil non imprimable en JSON simple : {g.ProfileId}");
                }
            }
            var s = new StringBuilder(512);
            s.Append("{\"format\": \"tmap\", \"version\": ").Append(FormatVersion.ToString(CultureInfo.InvariantCulture))
                .Append(", \"width\": ").Append(g.Map.Width.ToString(CultureInfo.InvariantCulture))
                .Append(", \"height\": ").Append(g.Map.Height.ToString(CultureInfo.InvariantCulture))
                .Append(", \"cell_size_m\": 1")
                .Append(", \"profile\": \"").Append(g.ProfileId)
                .Append("\", \"seed\": \"").Append(g.Seed.ToString(CultureInfo.InvariantCulture))
                .Append("\", \"map_hash\": \"").Append(g.ComputeHash().ToString("x16", CultureInfo.InvariantCulture)).Append('"');
            AppendNames(s, "layers", Layers);
            AppendNames(s, "lists", Lists);
            s.Append(", \"payload_bytes\": ").Append(payload.ToString(CultureInfo.InvariantCulture)).Append("}\n");
            return s.ToString();
        }

        private static void AppendNames(StringBuilder s, string key, string[] names)
        {
            s.Append(", \"").Append(key).Append("\": [");
            for (int i = 0; i < names.Length; i++)
            {
                s.Append(i == 0 ? "\"" : ", \"").Append(names[i]).Append('"');
            }
            s.Append(']');
        }

        private static void CheckNames(JsonValue array, string[] expected, string key)
        {
            bool same = array.Count == expected.Length;
            for (int i = 0; same && i < expected.Length; i++)
            {
                same = array[i].AsString() == expected[i];
            }
            if (!same)
            {
                throw new InvalidDataException($"champ {key} différent de la disposition de la version {FormatVersion}");
            }
        }

        private static ulong ParseULong(string text, NumberStyles style, string key)
        {
            if (text.Length == 0 || !ulong.TryParse(text, style, CultureInfo.InvariantCulture, out ulong v))
            {
                throw new InvalidDataException($"champ {key} illisible : « {text} »");
            }
            return v;
        }

        private static int WriteList(Span<byte> b, int at, ReadOnlySpan<int> values)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b.Slice(at), values.Length);
            at += 4;
            foreach (int v in values)
            {
                BinaryPrimitives.WriteInt32LittleEndian(b.Slice(at), v);
                at += 4;
            }
            return at;
        }

        /// <summary>Lit une liste ; <paramref name="cellIndices"/> : chaque valeur doit être un indice de cellule.</summary>
        private static int[] ReadList(ReadOnlySpan<byte> b, ref int at, int cells, bool cellIndices)
        {
            if (b.Length - at < 4)
            {
                throw new InvalidDataException("bloc tronqué avant une liste");
            }
            int count = BinaryPrimitives.ReadInt32LittleEndian(b.Slice(at));
            at += 4;
            if (count < 0 || count > (b.Length - at) / 4)
            {
                throw new InvalidDataException($"liste de {count} entiers : longueur invalide");
            }
            var values = new int[count];
            for (int i = 0; i < count; i++, at += 4)
            {
                values[i] = BinaryPrimitives.ReadInt32LittleEndian(b.Slice(at));
                if (cellIndices && (uint)values[i] >= (uint)cells)
                {
                    throw new InvalidDataException($"indice de cellule {values[i]} hors de la carte");
                }
            }
            return values;
        }

        private static void ReadExactly(Stream input, byte[] buffer)
        {
            int read = 0;
            while (read < buffer.Length)
            {
                int n = input.Read(buffer, read, buffer.Length - read);
                if (n == 0)
                {
                    throw new InvalidDataException($"fichier .tmap tronqué ({read} octets lus sur {buffer.Length} attendus)");
                }
                read += n;
            }
        }
    }
}
