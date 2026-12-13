using System;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Grille de présélection des lancers de rayon contre les véhicules (T-S5-02) : grille uniforme de cellules carrées
    /// (origine 0, cellule (i, j) = [i c, (i + 1) c[ × [j c, (j + 1) c[), chaque véhicule inscrit dans les cellules que
    /// couvre le carré englobant son disque (<see cref="VehicleGeometry.BoundingRadius"/>). Un tir ne teste que les
    /// véhicules des cellules qu'il traverse (<see cref="GridTraversal"/>). Hors de la grille, cellules ramenées au bord :
    /// rien n'est perdu. Capacité fixe ; <see cref="Clear"/>, <see cref="Add"/>, <see cref="Build"/> puis requêtes, sans
    /// allocation. La taille de cellule ne change que le coût, jamais le résultat (test contre la force brute).
    /// </summary>
    public sealed class VehicleGrid
    {
        private readonly int _width, _height;
        private readonly Fix _cellSize, _maxRadius;
        private readonly int[] _vehicle, _minX, _maxX, _minY, _maxY; // par inscription
        private readonly int[] _cellStart, _cursor, _items;
        private readonly int[] _mark, _scratch; // par véhicule
        private int _count, _stamp;
        private bool _built;

        /// <param name="capacity">Nombre de véhicules au plus ; identifiants dans [0, capacity).</param>
        /// <param name="width">Largeur de la grille, en cellules.</param>
        /// <param name="height">Hauteur de la grille, en cellules.</param>
        /// <param name="cellSize">Côté d'une cellule, en m (réglage de coût, sans effet sur le résultat).</param>
        /// <param name="maxRadius">Plus grand rayon englobant accepté par <see cref="Add"/>, en m.</param>
        public VehicleGrid(int capacity, int width, int height, Fix cellSize, Fix maxRadius)
        {
            if (capacity < 1 || width < 1 || height < 1 || cellSize <= Fix.Zero || maxRadius < Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "VehicleGrid : capacité, dimensions et taille de cellule positives");
            }
            _width = width;
            _height = height;
            _cellSize = cellSize;
            _maxRadius = maxRadius;
            int span = System.Math.Min((int)((maxRadius * (Fix)2) / cellSize) + 2, System.Math.Max(width, height));
            _vehicle = new int[capacity];
            _minX = new int[capacity];
            _maxX = new int[capacity];
            _minY = new int[capacity];
            _maxY = new int[capacity];
            _cellStart = new int[(width * height) + 1];
            _cursor = new int[width * height];
            _items = new int[capacity * span * span];
            _mark = new int[capacity];
            _scratch = new int[capacity];
        }

        public int Capacity => _vehicle.Length;

        /// <summary>Retire toutes les inscriptions.</summary>
        public void Clear()
        {
            _count = 0;
            _built = false;
        }

        /// <summary>Inscrit le véhicule <paramref name="vehicle"/> (disque horizontal de centre et de rayon donnés).</summary>
        public void Add(int vehicle, FVec2 center, Fix radius)
        {
            if (_count == _vehicle.Length || (uint)vehicle >= (uint)_vehicle.Length || radius < Fix.Zero || radius > _maxRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), "VehicleGrid.Add : grille pleine, identifiant ou rayon hors bornes");
            }
            _vehicle[_count] = vehicle;
            _minX[_count] = ClampX(GridTraversal.CellOf(center.X - radius, _cellSize));
            _maxX[_count] = ClampX(GridTraversal.CellOf(center.X + radius, _cellSize));
            _minY[_count] = ClampY(GridTraversal.CellOf(center.Y - radius, _cellSize));
            _maxY[_count] = ClampY(GridTraversal.CellOf(center.Y + radius, _cellSize));
            _count++;
            _built = false;
        }

        /// <summary>Range les inscriptions par cellule (tri par comptage, ordre d'inscription dans chaque cellule).</summary>
        public void Build()
        {
            int cells = _width * _height;
            Array.Clear(_cellStart, 0, _cellStart.Length);
            for (int k = 0; k < _count; k++)
            {
                ForEachCell(k, count: true);
            }
            for (int c = 0; c < cells; c++)
            {
                _cellStart[c + 1] += _cellStart[c];
            }
            Array.Copy(_cellStart, _cursor, cells);
            for (int k = 0; k < _count; k++)
            {
                ForEachCell(k, count: false);
            }
            _built = true;
        }

        /// <summary>
        /// Véhicules inscrits dans les cellules traversées par [from, to], chacun une fois, dans l'ordre du parcours ; rend
        /// leur nombre. <paramref name="output"/> doit avoir au moins <see cref="Capacity"/> places.
        /// </summary>
        public int Candidates(FVec2 from, FVec2 to, Span<int> output)
        {
            if (!_built || output.Length < _vehicle.Length)
            {
                throw new InvalidOperationException("VehicleGrid.Candidates : Build() manquant ou tampon trop petit");
            }
            if (++_stamp == int.MaxValue)
            {
                Array.Clear(_mark, 0, _mark.Length);
                _stamp = 1;
            }
            int n = 0;
            var walk = new GridTraversal(from, to, _cellSize);
            while (walk.MoveNext())
            {
                int cell = (ClampY(walk.Y) * _width) + ClampX(walk.X);
                for (int i = _cellStart[cell]; i < _cellStart[cell + 1]; i++)
                {
                    int v = _items[i];
                    if (_mark[v] != _stamp)
                    {
                        _mark[v] = _stamp;
                        output[n++] = v;
                    }
                }
            }
            return n;
        }

        /// <summary>
        /// Premier véhicule touché par [from, to] parmi les candidats de la grille, sauf <paramref name="ignore"/> (le
        /// tireur, -1 pour aucun) : plus petit paramètre d'impact, puis plus petit identifiant. Tableaux indexés par identifiant.
        /// </summary>
        public bool Raycast(FVec3 from, FVec3 to, int ignore, ReadOnlySpan<VehicleDefinition> definitions, ReadOnlySpan<VehicleGeometry> geometries,
            ReadOnlySpan<VehiclePose> poses, out int vehicle, out ArmorHit hit)
        {
            vehicle = -1;
            hit = default;
            int n = Candidates(new FVec2(from.X, from.Y), new FVec2(to.X, to.Y), _scratch);
            for (int i = 0; i < n; i++)
            {
                int v = _scratch[i];
                if (v != ignore && VehicleHitTest.Raycast(definitions[v], geometries[v], poses[v], from, to, out ArmorHit h)
                    && (vehicle < 0 || h.T < hit.T || (h.T == hit.T && v < vehicle)))
                {
                    vehicle = v;
                    hit = h;
                }
            }
            return vehicle >= 0;
        }

        private void ForEachCell(int k, bool count)
        {
            for (int y = _minY[k]; y <= _maxY[k]; y++)
            {
                for (int x = _minX[k]; x <= _maxX[k]; x++)
                {
                    int cell = (y * _width) + x;
                    if (count)
                    {
                        _cellStart[cell + 1]++;
                    }
                    else
                    {
                        _items[_cursor[cell]++] = _vehicle[k];
                    }
                }
            }
        }

        private int ClampX(int x) => x < 0 ? 0 : (x >= _width ? _width - 1 : x);

        private int ClampY(int y) => y < 0 ? 0 : (y >= _height ? _height - 1 : y);
    }
}
