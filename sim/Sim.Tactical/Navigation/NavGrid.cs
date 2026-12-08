using System;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Coût de traversée de chaque cellule pour la recherche de chemin (T-S3-03), tiré des règles de mouvement de T-S3-02 :
    /// coût = ⌈<see cref="CostScale"/> / (sol × bois dense × pente forte)⌉, 0 = infranchissable (sol de multiplicateur
    /// nul, obstacle au passage des calques dérivés). La pente ralentit, elle ne bloque jamais (règle de T-S3-02). Le rôle
    /// lourd multiplie toutes les cellules par le même facteur : il ne change pas le chemin et n'entre pas ici.
    /// Pas droit = coût de la cellule d'arrivée × <see cref="StraightStep"/>, pas diagonal × <see cref="DiagonalStep"/>
    /// (octile, √2 ≈ 1,4), jamais de coin coupé. Après une modification de la carte ou des calques : <see cref="Rebuild"/>,
    /// puis reconstruire le <see cref="ClusterGraph"/>.
    /// </summary>
    public sealed class NavGrid
    {
        /// <summary>Coût d'une cellule de multiplicateur 1 (échelle technique, pas une valeur de jeu).</summary>
        public const int CostScale = 100;

        /// <summary>Facteur d'un pas droit.</summary>
        public const int StraightStep = 10;

        /// <summary>Facteur d'un pas diagonal (√2 × 10, arrondi).</summary>
        public const int DiagonalStep = 14;

        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly byte[] _woods;
        private readonly MovementRules _rules;
        private readonly int[] _cost;

        public NavGrid(TacticalMap map, DerivedLayers layers, ReadOnlySpan<byte> denseWoods, MovementRules rules)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (denseWoods.Length != 0 && denseWoods.Length != map.CellCount)
            {
                throw new ArgumentException($"masque des bois : {denseWoods.Length} valeurs pour {map.CellCount} cellules", nameof(denseWoods));
            }
            _woods = denseWoods.ToArray();
            _cost = new int[map.CellCount];
            Rebuild();
        }

        public int Width => _map.Width;

        public int Height => _map.Height;

        public int CellCount => _cost.Length;

        /// <summary>Plus petit coût non nul de la carte (base de l'heuristique octile, admissible).</summary>
        public int MinCost { get; private set; }

        internal ReadOnlySpan<int> Costs => _cost;

        public int Cost(int x, int y) => _cost[_map.Index(x, y)];

        public bool IsPassable(int x, int y) => _map.InBounds(x, y) && _cost[y * _map.Width + x] != 0;

        /// <summary>Recalcule tous les coûts depuis la carte, les calques dérivés et le masque des bois.</summary>
        public void Rebuild()
        {
            ReadOnlySpan<GroundType> grounds = _map.Grounds;
            ReadOnlySpan<ushort> slopes = _layers.Slopes;
            ReadOnlySpan<BlockerFlags> blockers = _layers.Blockers;
            Fix scale = (Fix)CostScale;
            int min = int.MaxValue;
            for (int c = 0; c < _cost.Length; c++)
            {
                Fix m = _rules.GroundMultiplier(grounds[c]);
                if (m <= Fix.Zero || (blockers[c] & BlockerFlags.Movement) != 0)
                {
                    _cost[c] = 0;
                    continue;
                }
                if (_woods.Length != 0 && _woods[c] != 0)
                {
                    m *= _rules.DenseWoodMultiplier;
                }
                if (slopes[c] > _rules.SteepSlopeAbovePercent)
                {
                    m *= _rules.SteepSlopeMultiplier;
                }
                int cost = m <= Fix.Zero ? 0 : (int)Fix.Ceiling(scale / m);
                _cost[c] = cost;
                if (cost != 0 && cost < min)
                {
                    min = cost;
                }
            }
            MinCost = min == int.MaxValue ? CostScale : min;
        }

        /// <summary>Distance octile entre deux cellules, en pas pondérés (× 10 droit, × 14 diagonal).</summary>
        public static int Octile(int ax, int ay, int bx, int by)
        {
            int dx = Math.Abs(ax - bx), dy = Math.Abs(ay - by);
            return dx > dy ? (StraightStep * dx) + ((DiagonalStep - StraightStep) * dy)
                : (StraightStep * dy) + ((DiagonalStep - StraightStep) * dx);
        }

        /// <summary>Vrai si le pas (dx, dy) depuis (x, y) entre dans une cellule franchissable sans couper de coin.</summary>
        internal bool CanStep(int x, int y, int dx, int dy)
        {
            int nx = x + dx, ny = y + dy;
            if (!IsPassable(nx, ny))
            {
                return false;
            }
            return dx == 0 || dy == 0 || (_cost[(y * _map.Width) + nx] != 0 && _cost[(ny * _map.Width) + x] != 0);
        }
    }
}
