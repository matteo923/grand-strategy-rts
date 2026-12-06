using System;

namespace Sim.Tactical.Map
{
    /// <summary>
    /// Carte tactique (T-S2-01) : grille de cellules de 1 m × 1 m, un tableau plat par calque, indexé ligne par
    /// ligne (<c>y * Width + x</c>). Calques : hauteur en centimètres (<see cref="int"/>), sol
    /// (<see cref="GroundType"/>), humidité (octet, pour la boue), obstacles (<see cref="BlockerFlags"/>).
    /// Une carte neuve est plate (hauteur 0), en herbe, sèche et sans obstacle.
    /// Les accès par coordonnées vérifient les bornes ; les boucles chaudes passent par les <see cref="Span{T}"/>.
    /// </summary>
    public sealed class TacticalMap
    {
        /// <summary>Côté minimal d'une carte, en cellules (roadmap, T-S2-01).</summary>
        public const int MinSize = 512;

        /// <summary>Côté maximal d'une carte, en cellules (roadmap, T-S2-01).</summary>
        public const int MaxSize = 1024;

        private readonly int[] _heights;
        private readonly GroundType[] _grounds;
        private readonly byte[] _wetness;
        private readonly BlockerFlags[] _blockers;

        public TacticalMap(int width, int height)
        {
            if (width < MinSize || width > MaxSize)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, $"largeur attendue entre {MinSize} et {MaxSize}");
            }

            if (height < MinSize || height > MaxSize)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, $"hauteur attendue entre {MinSize} et {MaxSize}");
            }

            Width = width;
            Height = height;
            CellCount = width * height;
            _heights = new int[CellCount];
            _grounds = new GroundType[CellCount];
            _wetness = new byte[CellCount];
            _blockers = new BlockerFlags[CellCount];
        }

        /// <summary>Nombre de colonnes (axe x, est), en mètres.</summary>
        public int Width { get; }

        /// <summary>Nombre de lignes (axe y, nord), en mètres.</summary>
        public int Height { get; }

        public int CellCount { get; }

        /// <summary>Hauteur de chaque cellule, en centimètres.</summary>
        public Span<int> Heights => _heights;

        /// <summary>Sol de chaque cellule ; une valeur hors de <see cref="GroundType"/> écrite ici n'est pas contrôlée.</summary>
        public Span<GroundType> Grounds => _grounds;

        /// <summary>Humidité de chaque cellule (0 = sec, 255 = détrempé).</summary>
        public Span<byte> Wetness => _wetness;

        public Span<BlockerFlags> Blockers => _blockers;

        public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

        /// <summary>Indice de la cellule (x, y) dans les tableaux des calques.</summary>
        public int Index(int x, int y)
        {
            if (!InBounds(x, y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"cellule ({x}, {y}) hors de la carte {Width}×{Height}");
            }

            return y * Width + x;
        }

        public int GetHeight(int x, int y) => _heights[Index(x, y)];

        public void SetHeight(int x, int y, int centimetres) => _heights[Index(x, y)] = centimetres;

        public GroundType GetGround(int x, int y) => _grounds[Index(x, y)];

        public void SetGround(int x, int y, GroundType ground)
        {
            int i = Index(x, y);
            if ((byte)ground > (byte)GroundType.Cobblestone)
            {
                throw new ArgumentOutOfRangeException(nameof(ground), (byte)ground, "type de sol inconnu");
            }

            _grounds[i] = ground;
        }

        public byte GetWetness(int x, int y) => _wetness[Index(x, y)];

        public void SetWetness(int x, int y, byte wetness) => _wetness[Index(x, y)] = wetness;

        public BlockerFlags GetBlockers(int x, int y) => _blockers[Index(x, y)];

        public void SetBlockers(int x, int y, BlockerFlags blockers) => _blockers[Index(x, y)] = blockers;
    }
}
