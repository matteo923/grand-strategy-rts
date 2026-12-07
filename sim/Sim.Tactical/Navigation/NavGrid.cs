using System;
using System.Collections.Generic;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Sim.Tactical.Navigation
{
    /// <summary>
    /// Grille de navigation (T-S3-03) : poids de chaque cellule et graphe de clusters.
    /// <para>
    /// Poids = ⌈100 / m⌉, m = multiplicateur de vitesse de la cellule (sol × bois dense × pente forte, comme
    /// <see cref="SoldierMovement"/> ; le rôle lourd, uniforme, n'y entre pas) ; 0 = infranchissable (m nul, obstacle au
    /// passage). Un pas coûte le poids de la cellule d'arrivée × 70 en ligne droite, × 99 en diagonale (99 / 70 ≈ √2) ; un pas
    /// diagonal exige les deux cellules orthogonales franchissables (on ne coupe pas les coins).
    /// </para>
    /// <para>
    /// Clusters de <see cref="ClusterSize"/> cellules de côté (les zones sales de <see cref="DerivedLayers"/>) : une région
    /// = composante connexe des cellules franchissables d'un cluster, par des pas qui restent dans le cluster. Deux régions
    /// sont voisines si un pas légal les relie. Le graphe des régions (coût estimé : distance octile entre centres × poids
    /// moyen) sert aux longues distances : sa recherche donne un couloir de régions où l'A* fin est restreint ; chaque
    /// région du couloir touche la suivante, donc un chemin existe dans le couloir dès que le graphe en trouve un.
    /// </para>
    /// Rien n'est recalculé seul : après une modification de la carte ou des calques dérivés, appeler <see cref="Rebuild"/>.
    /// </summary>
    public sealed class NavGrid
    {
        /// <summary>Côté d'un cluster, en cellules (spécification du ticket, égal à <see cref="DerivedLayers.ZoneSize"/>).</summary>
        public const int ClusterSize = DerivedLayers.ZoneSize;

        internal const int Straight = 70;
        internal const int Diagonal = 99;
        private const int WeightScale = 100;

        /// <summary>Huit voisins : les quatre droits d'abord (E, S, O, N), puis les diagonales.</summary>
        internal static readonly int[] Dx = { 1, 0, -1, 0, 1, -1, -1, 1 };
        internal static readonly int[] Dy = { 0, 1, 0, -1, 1, 1, -1, -1 };

        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly byte[] _woods;
        private readonly MovementRules _rules;
        private readonly int[] _weight;
        private readonly int[] _region;
        private readonly int[] _stack = new int[ClusterSize * ClusterSize];
        private int[] _centreX = Array.Empty<int>();
        private int[] _centreY = Array.Empty<int>();
        private int[] _meanWeight = Array.Empty<int>();
        private int[] _edgeStart = new int[1];
        private int[] _edgeTarget = Array.Empty<int>();
        private int[] _edgeCost = Array.Empty<int>();

        /// <param name="denseWoods">Masque des bois denses (non nul : bois), une valeur par cellule, ou vide.</param>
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
            _weight = new int[map.CellCount];
            _region = new int[map.CellCount];
            Rebuild();
        }

        public int Width => _map.Width;

        public int Height => _map.Height;

        public int CellCount => _map.CellCount;

        /// <summary>Plus petit poids non nul de la carte (heuristique octile admissible).</summary>
        public int MinWeight { get; private set; }

        public int RegionCount { get; private set; }

        /// <summary>Incrémenté à chaque <see cref="Rebuild"/> : les recherches en cours deviennent caduques.</summary>
        public int Version { get; private set; }

        /// <summary>Poids de la cellule ; 0 : infranchissable.</summary>
        public int WeightAt(int cell) => _weight[cell];

        /// <summary>Région de la cellule ; -1 : infranchissable.</summary>
        public int RegionOf(int cell) => _region[cell];

        /// <summary>Vrai si le pas (dx, dy), d'une case au plus sur chaque axe, part de la cellule vers une cellule franchissable sans couper de coin.</summary>
        public bool CanStep(int cell, int dx, int dy)
        {
            int width = _map.Width;
            int x = (cell % width) + dx, y = (cell / width) + dy;
            if ((uint)x >= (uint)width || (uint)y >= (uint)_map.Height || _weight[(y * width) + x] == 0)
            {
                return false;
            }
            return dx == 0 || dy == 0 || (_weight[(y * width) + x - dx] != 0 && _weight[((y - dy) * width) + x] != 0);
        }

        /// <summary>Recalcule poids, régions et graphe des régions depuis la carte et les calques dérivés.</summary>
        public void Rebuild()
        {
            ComputeWeights();
            LabelRegions();
            BuildRegionGraph();
            Version++;
        }

        internal int[] WeightArray => _weight;

        internal int[] RegionArray => _region;

        internal int CentreX(int region) => _centreX[region];

        internal int CentreY(int region) => _centreY[region];

        internal int EdgeStart(int region) => _edgeStart[region];

        internal int EdgeEnd(int region) => _edgeStart[region + 1];

        internal int EdgeTarget(int edge) => _edgeTarget[edge];

        internal int EdgeCost(int edge) => _edgeCost[edge];

        /// <summary>Distance octile en unités de pas (70 en droite, 99 en diagonale), à multiplier par un poids.</summary>
        internal static long Octile(int dx, int dy)
        {
            dx = Math.Abs(dx);
            dy = Math.Abs(dy);
            return (Straight * (long)Math.Max(dx, dy)) + ((Diagonal - Straight) * (long)Math.Min(dx, dy));
        }

        private void ComputeWeights()
        {
            ReadOnlySpan<GroundType> grounds = _map.Grounds;
            ReadOnlySpan<ushort> slopes = _layers.Slopes;
            ReadOnlySpan<BlockerFlags> blockers = _layers.Blockers;
            Fix scale = (Fix)WeightScale;
            MinWeight = int.MaxValue;
            for (int c = 0; c < _weight.Length; c++)
            {
                Fix m = _rules.GroundMultiplier(grounds[c]);
                if (_woods.Length != 0 && _woods[c] != 0)
                {
                    m *= _rules.DenseWoodMultiplier;
                }
                if (slopes[c] > _rules.SteepSlopeAbovePercent)
                {
                    m *= _rules.SteepSlopeMultiplier;
                }
                int w = m <= Fix.Zero || (blockers[c] & BlockerFlags.Movement) != 0 ? 0 : (int)Fix.Ceiling(scale / m);
                _weight[c] = w;
                if (w != 0 && w < MinWeight)
                {
                    MinWeight = w;
                }
            }
            if (MinWeight == int.MaxValue)
            {
                MinWeight = WeightScale;
            }
        }

        private void LabelRegions()
        {
            int width = _map.Width;
            _region.AsSpan().Fill(-1);
            var sumX = new List<long>();
            var sumY = new List<long>();
            var sumW = new List<long>();
            var count = new List<int>();
            for (int cy = 0; cy * ClusterSize < _map.Height; cy++)
            {
                for (int cx = 0; cx * ClusterSize < width; cx++)
                {
                    int x0 = cx * ClusterSize, y0 = cy * ClusterSize;
                    int x1 = Math.Min(x0 + ClusterSize, width), y1 = Math.Min(y0 + ClusterSize, _map.Height);
                    for (int y = y0; y < y1; y++)
                    {
                        for (int x = x0; x < x1; x++)
                        {
                            int seed = (y * width) + x;
                            if (_weight[seed] == 0 || _region[seed] >= 0)
                            {
                                continue;
                            }
                            int r = count.Count;
                            long sx = 0, sy = 0, sw = 0;
                            int n = 0, top = 0;
                            _region[seed] = r;
                            _stack[top++] = seed;
                            while (top > 0)
                            {
                                int c = _stack[--top];
                                int px = c % width, py = c / width;
                                sx += px;
                                sy += py;
                                sw += _weight[c];
                                n++;
                                for (int d = 0; d < 8; d++)
                                {
                                    int nx = px + Dx[d], ny = py + Dy[d];
                                    if (nx < x0 || ny < y0 || nx >= x1 || ny >= y1 || !CanStep(c, Dx[d], Dy[d]))
                                    {
                                        continue;
                                    }
                                    int nc = (ny * width) + nx;
                                    if (_region[nc] < 0)
                                    {
                                        _region[nc] = r;
                                        _stack[top++] = nc;
                                    }
                                }
                            }
                            sumX.Add(sx);
                            sumY.Add(sy);
                            sumW.Add(sw);
                            count.Add(n);
                        }
                    }
                }
            }
            RegionCount = count.Count;
            _centreX = new int[RegionCount];
            _centreY = new int[RegionCount];
            _meanWeight = new int[RegionCount];
            for (int r = 0; r < RegionCount; r++)
            {
                _centreX[r] = (int)(sumX[r] / count[r]);
                _centreY[r] = (int)(sumY[r] / count[r]);
                _meanWeight[r] = (int)(sumW[r] / count[r]);
            }
        }

        private void BuildRegionGraph()
        {
            var pairs = new List<long>();
            for (int c = 0; c < _weight.Length; c++)
            {
                int r = _region[c];
                if (r < 0)
                {
                    continue;
                }
                for (int d = 0; d < 8; d++)
                {
                    if (CanStep(c, Dx[d], Dy[d]))
                    {
                        int other = _region[c + (Dy[d] * _map.Width) + Dx[d]];
                        if (other != r)
                        {
                            pairs.Add(((long)r << 32) | (uint)other);
                        }
                    }
                }
            }
            pairs.Sort();
            _edgeStart = new int[RegionCount + 1];
            var targets = new List<int>();
            for (int i = 0; i < pairs.Count; i++)
            {
                if (i > 0 && pairs[i] == pairs[i - 1])
                {
                    continue;
                }
                _edgeStart[(int)(pairs[i] >> 32) + 1]++;
                targets.Add((int)(uint)pairs[i]);
            }
            for (int r = 0; r < RegionCount; r++)
            {
                _edgeStart[r + 1] += _edgeStart[r];
            }
            _edgeTarget = targets.ToArray();
            _edgeCost = new int[_edgeTarget.Length];
            for (int r = 0; r < RegionCount; r++)
            {
                for (int e = _edgeStart[r]; e < _edgeStart[r + 1]; e++)
                {
                    int t = _edgeTarget[e];
                    long cost = Octile(_centreX[t] - _centreX[r], _centreY[t] - _centreY[r]) * (_meanWeight[r] + _meanWeight[t]) / 2;
                    _edgeCost[e] = (int)Math.Max(1, cost);
                }
            }
        }
    }
}
