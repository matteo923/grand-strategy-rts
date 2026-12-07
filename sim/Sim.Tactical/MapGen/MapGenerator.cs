using System;
using System.Collections.Generic;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Générateur de carte tactique (T-S2-03) : <see cref="Generate"/> produit une carte à partir d'un
    /// <see cref="RegionProfile"/> et d'une graine, en arithmétique entière seulement (même graine, même hash).
    /// Ordre fixe : relief (<see cref="ValueNoise"/>), rivières (<see cref="Rivers"/>), sols, points d'intérêt (villages
    /// puis entrées de route sur les bords), routes (<see cref="RoadPlanner"/>), villages (<see cref="Settlements"/>),
    /// bois et arbres (<see cref="Woodland"/>), fortifications, points d'apparition. Tirages : flux PCG32 « carte ».
    /// Changer cet ordre ou un tirage change toutes les cartes.
    /// </summary>
    public static class MapGenerator
    {
        /// <summary>Tentatives de tirage d'une position (village, fortification) avant de prendre la dernière.</summary>
        private const int PlacementAttempts = 64;

        public static GeneratedMap Generate(RegionProfile profile, ulong seed)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }
            var map = new TacticalMap(profile.SizeM, profile.SizeM);
            var heap = new MinHeap(map.CellCount);
            var rng = Pcg32.ForStream(seed, "carte");
            uint noiseSeed = unchecked((uint)seed ^ (uint)(seed >> 32));
            Relief(map, profile, noiseSeed);
            Rivers.Carve(map, profile, heap);
            Grounds(map, profile);

            var reserved = new byte[map.CellCount];
            int[] pois = PointsOfInterest(map, profile, rng);
            var roads = new RoadPlanner(map, profile, heap);
            for (int i = 1; i < pois.Length; i++)
            {
                roads.Connect(pois[i], Nearest(map.Width, pois, i));
            }
            var houses = new List<int>();
            for (int t = 0; t < profile.TownCount; t++)
            {
                Settlements.Build(map, profile, pois[t], rng, reserved, houses);
            }
            byte[] woods = Woodland.Mask(map, profile, reserved, unchecked(noiseSeed ^ 0x5BD1E995u));
            int[] trees = Woodland.Trees(map, woods, profile.TreeSpacingM, rng);
            int[] forts = Fortifications(map, profile, rng, reserved, woods);
            int[] spawns = { NearestDry(map, 0, map.Height / 2), NearestDry(map, map.Width - 1, map.Height / 2) };
            return new GeneratedMap(profile.Id, seed, map, woods, trees, houses.ToArray(), pois, spawns, forts);
        }

        private static void Relief(TacticalMap map, RegionProfile p, uint noiseSeed)
        {
            Span<int> heights = map.Heights;
            Span<byte> wetness = map.Wetness;
            int half = ValueNoise.One / 2;
            for (int i = 0; i < map.CellCount; i++)
            {
                int noise = ValueNoise.Fractal(i % map.Width, i / map.Width, p.ReliefWavelengthM, p.ReliefOctaves, noiseSeed);
                heights[i] = p.ReliefBaseCm + (int)((long)(noise - half) * p.ReliefAmplitudeCm / half);
                wetness[i] = (byte)p.Wetness;
            }
        }

        /// <summary>Hors de l'eau : neige au-dessus de sa ligne, sinon roche au-dessus de la sienne, sinon boue si humide, sinon herbe.</summary>
        private static void Grounds(TacticalMap map, RegionProfile p)
        {
            Span<GroundType> grounds = map.Grounds;
            for (int i = 0; i < map.CellCount; i++)
            {
                if (IsWater(grounds[i]))
                {
                    continue;
                }
                int h = map.Heights[i];
                grounds[i] = h >= p.SnowLineCm ? GroundType.Snow
                    : h >= p.RockLineCm ? GroundType.Rock
                    : map.Wetness[i] >= p.MudWetness ? GroundType.Mud
                    : GroundType.Grass;
            }
        }

        /// <summary>Centres des villages (hors de l'eau, emprises disjointes si possible) puis entrées sur les bords (ouest, est, sud, nord…).</summary>
        private static int[] PointsOfInterest(TacticalMap map, RegionProfile p, Pcg32 rng)
        {
            int w = map.Width, h = map.Height, r = p.TownRadiusM;
            var pois = new int[p.TownCount + p.RoadEntries];
            for (int t = 0; t < p.TownCount; t++)
            {
                int cell = 0;
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    cell = NearestDry(map, rng.NextInt(r, w - r), rng.NextInt(r, h - r));
                    if (!IsWater(map.Grounds[cell]) && Apart(w, pois, t, cell, 2 * r + 1))
                    {
                        break;
                    }
                }
                pois[t] = cell;
            }
            for (int e = 0; e < p.RoadEntries; e++)
            {
                int side = e % 4, along = rng.NextInt(0, side < 2 ? h : w);
                pois[p.TownCount + e] = side switch
                {
                    0 => NearestDry(map, 0, along),
                    1 => NearestDry(map, w - 1, along),
                    2 => NearestDry(map, along, 0),
                    _ => NearestDry(map, along, h - 1),
                };
            }
            return pois;
        }

        private static bool Apart(int w, int[] cells, int count, int cell, int distance)
        {
            for (int k = 0; k < count; k++)
            {
                if (Math.Max(Math.Abs(cells[k] % w - cell % w), Math.Abs(cells[k] / w - cell / w)) < distance)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Point d'intérêt déjà relié (rang inférieur à <paramref name="i"/>) le plus proche de <c>cells[i]</c>.</summary>
        private static int Nearest(int w, int[] cells, int i)
        {
            int best = cells[0];
            long bestD = long.MaxValue;
            for (int k = 0; k < i; k++)
            {
                long dx = cells[k] % w - cells[i] % w, dy = cells[k] / w - cells[i] / w, d = dx * dx + dy * dy;
                if (d < bestD)
                {
                    bestD = d;
                    best = cells[k];
                }
            }
            return best;
        }

        private static int[] Fortifications(TacticalMap map, RegionProfile p, Pcg32 rng, byte[] reserved, byte[] woods)
        {
            var forts = new int[p.FortificationCount];
            for (int f = 0; f < forts.Length; f++)
            {
                int cell = 0;
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    cell = NearestDry(map, rng.NextInt(0, map.Width), rng.NextInt(0, map.Height));
                    GroundType g = map.Grounds[cell];
                    if (g != GroundType.Road && g != GroundType.Cobblestone && reserved[cell] == 0 && woods[cell] == 0)
                    {
                        break;
                    }
                }
                forts[f] = cell;
            }
            return forts;
        }

        /// <summary>Cellule hors de l'eau la plus proche de (x, y), par anneaux de Tchebychev parcourus dans un ordre fixe.</summary>
        private static int NearestDry(TacticalMap map, int x, int y)
        {
            int limit = Math.Max(map.Width, map.Height);
            for (int r = 0; r < limit; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        bool ring = Math.Abs(dx) == r || Math.Abs(dy) == r;
                        if (ring && map.InBounds(x + dx, y + dy) && !IsWater(map.Grounds[(y + dy) * map.Width + x + dx]))
                        {
                            return (y + dy) * map.Width + x + dx;
                        }
                    }
                }
            }
            return map.Index(x, y);
        }

        private static bool IsWater(GroundType g) => g == GroundType.ShallowWater || g == GroundType.DeepWater;
    }
}
