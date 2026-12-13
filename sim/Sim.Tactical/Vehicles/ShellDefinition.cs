using Core.Data;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Obus (T-S5-01), lu dans <c>data/base/weapons/shells.json</c> (schéma <c>data/schemas/shells.schema.json</c>) : type,
    /// calibre et table de pénétration à 0° <c>P(d)</c> (roadmap S5 : 100, 500, 1 000, 1 500 et 2 000 m), interpolée par
    /// T-S5-03. Perforant : table strictement décroissante ; charge creuse : table constante ; explosif : aucune table
    /// (pénétration tirée du calibre, T-S5-03). Distances strictement croissantes. Immuable.
    /// </summary>
    public sealed class ShellDefinition
    {
        private static readonly string[] KindNames = { "armor_piercing", "hollow_charge", "high_explosive" };

        private readonly Fix[] _ranges;
        private readonly Fix[] _mm;

        private ShellDefinition(JsonValue entry)
        {
            Id = entry.Get("id").AsString();
            Designation = entry.Get("designation").AsString();
            JsonValue kind = entry.Get("kind");
            Kind = (ShellKind)VehicleJson.Enum(kind, KindNames, "type d'obus");
            CaliberMm = VehicleJson.Number(entry, "caliber_mm", Fix.One, (Fix)500);
            bool table = entry.TryGet("penetration", out JsonValue points);
            if (table == (Kind == ShellKind.HighExplosive))
            {
                throw (points ?? kind).Error(table ? "explosif : pas de table de pénétration (tirée du calibre)" : "table « penetration » obligatoire");
            }
            int n = table ? points.Count : 0;
            if (table && n == 0)
            {
                throw points.Error("table de pénétration vide");
            }
            _ranges = new Fix[n];
            _mm = new Fix[n];
            for (int i = 0; i < n; i++)
            {
                JsonValue range = points[i].Get("range_m");
                _ranges[i] = range.AsFix();
                if (_ranges[i] < Fix.Zero || (i > 0 && _ranges[i] <= _ranges[i - 1]))
                {
                    throw range.Error("distances attendues positives et strictement croissantes");
                }
                _mm[i] = VehicleJson.Number(points[i], "mm", Fix.Zero, (Fix)1000);
                bool ok = i == 0 || (Kind == ShellKind.HollowCharge ? _mm[i] == _mm[0] : _mm[i] < _mm[i - 1]);
                if (!ok)
                {
                    throw points[i].Error(Kind == ShellKind.HollowCharge
                        ? "charge creuse : pénétration constante avec la distance"
                        : "perforant : pénétration strictement décroissante avec la distance");
                }
            }
        }

        public string Id { get; }

        /// <summary>Désignation d'époque (texte, sans effet de jeu).</summary>
        public string Designation { get; }

        public ShellKind Kind { get; }

        public Fix CaliberMm { get; }

        /// <summary>Nombre de points de la table de pénétration (0 pour un explosif).</summary>
        public int PenetrationPointCount => _ranges.Length;

        /// <summary>Distance du point <paramref name="index"/>, en m.</summary>
        public Fix PenetrationRange(int index) => _ranges[index];

        /// <summary>Pénétration à 0° au point <paramref name="index"/>, en mm d'acier homogène.</summary>
        public Fix PenetrationMm(int index) => _mm[index];

        /// <summary>Lit un document <c>{"entries": [...]}</c> d'obus ; une valeur incohérente lève une <see cref="JsonDataException"/>.</summary>
        public static DataRegistry<ShellDefinition> Load(IJsonReader reader, string text, string source) =>
            DataRegistry<ShellDefinition>.Load(reader, text, source, Parse);

        /// <summary>Construit un obus depuis une entrée JSON (identifiant compris).</summary>
        public static ShellDefinition Parse(JsonValue entry) => new ShellDefinition(entry);
    }
}
