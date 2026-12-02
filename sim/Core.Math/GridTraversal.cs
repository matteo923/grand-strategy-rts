using System;

namespace Core.Math
{
    /// <summary>
    /// Parcours des cellules d'une grille 2D traversées par le segment [from, to], dans l'ordre, par DDA
    /// (Amanatides et Woo, 1987). Cellule (i, j) = [i c, (i + 1) c[ x [j c, (j + 1) c[ pour une taille c.
    /// Sans division ni allocation : le choix de l'axe compare des produits (bx |dy| contre by |dx|) et le
    /// nombre de pas est fixé d'avance (écart de cellules en x plus en y), donc le parcours finit toujours
    /// sur la cellule d'arrivée. Passage exact par un coin : pas en x d'abord.
    /// Usage : <c>var w = new GridTraversal(a, b, c); while (w.MoveNext()) { … w.X, w.Y … }</c>.
    /// </summary>
    public struct GridTraversal
    {
        private readonly Fix _cellSize, _absDx, _absDy;
        private readonly int _stepX, _stepY;
        private int _remainingX, _remainingY;
        private Fix _boundX, _boundY; // distance restante jusqu'à la prochaine frontière, sur chaque axe
        private bool _started;

        /// <summary>Cellule courante (valide après un <see cref="MoveNext"/> qui a rendu vrai).</summary>
        public int X { get; private set; }

        public int Y { get; private set; }

        public GridTraversal(FVec2 from, FVec2 to, Fix cellSize)
        {
            if (cellSize <= Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize), "GridTraversal : taille de cellule non positive");
            }
            _cellSize = cellSize;
            _absDx = Fix.Abs(to.X - from.X);
            _absDy = Fix.Abs(to.Y - from.Y);
            int x = CellOf(from.X, cellSize), y = CellOf(from.Y, cellSize);
            int endX = CellOf(to.X, cellSize), endY = CellOf(to.Y, cellSize);
            X = x;
            Y = y;
            _stepX = endX >= x ? 1 : -1;
            _stepY = endY >= y ? 1 : -1;
            _remainingX = (endX - x) * _stepX;
            _remainingY = (endY - y) * _stepY;
            _boundX = _stepX > 0 ? ((Fix)(x + 1) * cellSize) - from.X : from.X - ((Fix)x * cellSize);
            _boundY = _stepY > 0 ? ((Fix)(y + 1) * cellSize) - from.Y : from.Y - ((Fix)y * cellSize);
            _started = false;
        }

        /// <summary>Passe à la cellule suivante ; la première fois, donne la cellule de départ.</summary>
        public bool MoveNext()
        {
            if (!_started)
            {
                _started = true;
                return true;
            }
            if (_remainingX == 0 && _remainingY == 0)
            {
                return false;
            }
            // Prochaine frontière en x avant (ou en même temps que) celle en y : bx / |dx| <= by / |dy|.
            if (_remainingY == 0 || (_remainingX != 0 && _boundX * _absDy <= _boundY * _absDx))
            {
                X += _stepX;
                _remainingX--;
                _boundX += _cellSize;
            }
            else
            {
                Y += _stepY;
                _remainingY--;
                _boundY += _cellSize;
            }
            return true;
        }

        /// <summary>Indice de cellule exact (plancher de v / c), corrigé de l'arrondi de la division.</summary>
        public static int CellOf(Fix v, Fix cellSize)
        {
            int cell = (int)Fix.Floor(v / cellSize);
            if ((Fix)cell * cellSize > v)
            {
                cell--;
            }
            else if ((Fix)(cell + 1) * cellSize <= v)
            {
                cell++;
            }
            return cell;
        }
    }
}
