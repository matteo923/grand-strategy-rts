using System;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.MapGen
{
    /// <summary>
    /// Résultat de <see cref="MapGenerator.Generate"/> (T-S2-03) : la <see cref="TacticalMap"/> (hauteur, sol, humidité)
    /// et ce que la carte ne porte pas encore : masque des bois, arbres, maisons, points d'intérêt, points d'apparition
    /// et fortifications. Les positions sont des indices de cellule (<c>y * Width + x</c>) ; une maison est un rectangle
    /// de quatre entiers (x, y, largeur, profondeur, en m). La conversion en décors et bâtiments (T-S2-02) et les
    /// obstacles par cellule (T-S2-04) se font hors du générateur.
    /// </summary>
    public sealed class GeneratedMap
    {
        private readonly byte[] _woods;
        private readonly int[] _trees;
        private readonly int[] _houses;
        private readonly int[] _pointsOfInterest;
        private readonly int[] _spawns;
        private readonly int[] _fortifications;

        internal GeneratedMap(string profileId, ulong seed, TacticalMap map, byte[] woods, int[] trees, int[] houses,
            int[] pointsOfInterest, int[] spawns, int[] fortifications)
        {
            ProfileId = profileId;
            Seed = seed;
            Map = map;
            _woods = woods;
            _trees = trees;
            _houses = houses;
            _pointsOfInterest = pointsOfInterest;
            _spawns = spawns;
            _fortifications = fortifications;
        }

        public string ProfileId { get; }

        public ulong Seed { get; }

        public TacticalMap Map { get; }

        /// <summary>1 si la cellule est boisée, 0 sinon ; une valeur par cellule.</summary>
        public ReadOnlySpan<byte> Woods => _woods;

        /// <summary>Cellule de chaque arbre, deux arbres à au moins <see cref="RegionProfile.TreeSpacingM"/> l'un de l'autre.</summary>
        public ReadOnlySpan<int> Trees => _trees;

        /// <summary>Maisons, quatre entiers chacune : x, y, largeur, profondeur (m).</summary>
        public ReadOnlySpan<int> Houses => _houses;

        /// <summary>Centres des villages puis entrées de route, tous sur la route.</summary>
        public ReadOnlySpan<int> PointsOfInterest => _pointsOfInterest;

        /// <summary>Points d'apparition, ouest puis est, hors de l'eau.</summary>
        public ReadOnlySpan<int> Spawns => _spawns;

        public ReadOnlySpan<int> Fortifications => _fortifications;

        /// <summary>Hash 64 bits de la carte et de tous les calques générés (même graine et profil, même hash).</summary>
        public ulong ComputeHash()
        {
            var h = new StateHasher();
            h.Write(ProfileId);
            h.Write(Seed);
            h.Write(Map.Width);
            h.Write(Map.Height);
            for (int i = 0; i < Map.CellCount; i++)
            {
                h.Write(Map.Heights[i]);
                h.Write((byte)Map.Grounds[i]);
                h.Write(Map.Wetness[i]);
                h.Write((byte)Map.Blockers[i]);
            }
            h.Write(_woods);
            WriteInts(h, _trees);
            WriteInts(h, _houses);
            WriteInts(h, _pointsOfInterest);
            WriteInts(h, _spawns);
            WriteInts(h, _fortifications);
            return h.Digest();
        }

        private static void WriteInts(StateHasher h, int[] values)
        {
            h.Write(values.Length);
            foreach (int v in values)
            {
                h.Write(v);
            }
        }
    }
}
