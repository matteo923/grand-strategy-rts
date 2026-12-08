using System;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Sélection des soldats de la démo (T-S3-06), sans <c>UnityEngine</c> : compilée aussi par <c>tests/unit</c>.
    /// Les unités sont des indices de 0 à <see cref="Capacity"/> − 1 ; l'appelant fournit leurs positions à l'écran (pixels)
    /// et un drapeau « éligible » (vivant, devant la caméra…). Sélection au cadre, au clic, par clé commune (escouade au
    /// clic, rôle au double-clic) ; groupes 1 à <see cref="GroupCount"/> (Ctrl+N enregistre une copie de la sélection,
    /// N la rappelle sans les morts). Aucune allocation après la construction.
    /// </summary>
    public sealed class UnitSelection
    {
        /// <summary>Groupes Ctrl+1 à Ctrl+9 : ergonomie fixée par la spécification, pas une valeur de jeu.</summary>
        public const int GroupCount = 9;

        private readonly bool[] _selected;
        private readonly bool[][] _groups;

        public UnitSelection(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "capacité négative");
            }
            _selected = new bool[capacity];
            _groups = new bool[GroupCount][];
            for (int g = 0; g < GroupCount; g++)
            {
                _groups[g] = new bool[capacity];
            }
        }

        public int Capacity => _selected.Length;

        /// <summary>Nombre d'unités sélectionnées.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _selected.Length; i++)
                {
                    n += _selected[i] ? 1 : 0;
                }
                return n;
            }
        }

        public bool IsSelected(int unit) => _selected[unit];

        public void Clear() => Array.Clear(_selected, 0, _selected.Length);

        /// <summary>Indices sélectionnés, croissants, copiés dans <paramref name="into"/> ; rend leur nombre.</summary>
        public int CopySelected(Span<int> into)
        {
            int n = 0;
            for (int i = 0; i < _selected.Length && n < into.Length; i++)
            {
                if (_selected[i])
                {
                    into[n++] = i;
                }
            }
            return n;
        }

        /// <summary>Cadre de sommets opposés quelconques : sélectionne les unités éligibles dedans (bords compris).</summary>
        public void SelectBox(float ax, float ay, float bx, float by, ReadOnlySpan<float> x, ReadOnlySpan<float> y,
            ReadOnlySpan<bool> eligible, bool add)
        {
            Require(x.Length);
            Require(y.Length);
            Require(eligible.Length);
            float minX = Math.Min(ax, bx), maxX = Math.Max(ax, bx), minY = Math.Min(ay, by), maxY = Math.Max(ay, by);
            if (!add)
            {
                Clear();
            }
            for (int i = 0; i < _selected.Length; i++)
            {
                _selected[i] |= eligible[i] && x[i] >= minX && x[i] <= maxX && y[i] >= minY && y[i] <= maxY;
            }
        }

        /// <summary>Sélectionne les unités éligibles dont la clé vaut <paramref name="key"/> (escouade, rôle).</summary>
        public void SelectMatching(int key, ReadOnlySpan<int> keys, ReadOnlySpan<bool> eligible, bool add)
        {
            Require(keys.Length);
            Require(eligible.Length);
            if (!add)
            {
                Clear();
            }
            for (int i = 0; i < _selected.Length; i++)
            {
                _selected[i] |= eligible[i] && keys[i] == key;
            }
        }

        /// <summary>Unité éligible la plus proche du point, à moins de <paramref name="radius"/> pixels ; −1 sinon.</summary>
        public static int Pick(float px, float py, float radius, ReadOnlySpan<float> x, ReadOnlySpan<float> y,
            ReadOnlySpan<bool> eligible)
        {
            int nearest = -1;
            float best = radius * radius;
            int n = Math.Min(Math.Min(x.Length, y.Length), eligible.Length);
            for (int i = 0; i < n; i++)
            {
                float dx = x[i] - px, dy = y[i] - py, d = (dx * dx) + (dy * dy);
                if (eligible[i] && d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            return nearest;
        }

        /// <summary>Retire de la sélection les unités qui ne sont plus vivantes.</summary>
        public void Prune(ReadOnlySpan<bool> alive)
        {
            Require(alive.Length);
            for (int i = 0; i < _selected.Length; i++)
            {
                _selected[i] &= alive[i];
            }
        }

        /// <summary>Ctrl+<paramref name="group"/> : le groupe devient une copie de la sélection.</summary>
        public void AssignGroup(int group) => Array.Copy(_selected, Group(group), _selected.Length);

        public int GroupSize(int group)
        {
            bool[] members = Group(group);
            int n = 0;
            for (int i = 0; i < members.Length; i++)
            {
                n += members[i] ? 1 : 0;
            }
            return n;
        }

        /// <summary>
        /// Rappel du groupe : ses membres vivants remplacent la sélection (ou s'y ajoutent) ; s'il n'en a aucun, la
        /// sélection reste telle quelle et la méthode rend faux.
        /// </summary>
        public bool RecallGroup(int group, ReadOnlySpan<bool> alive, bool add)
        {
            bool[] members = Group(group);
            Require(alive.Length);
            bool any = false;
            for (int i = 0; i < members.Length && !any; i++)
            {
                any = members[i] && alive[i];
            }
            if (!any)
            {
                return false;
            }
            if (!add)
            {
                Clear();
            }
            for (int i = 0; i < members.Length; i++)
            {
                _selected[i] |= members[i] && alive[i];
            }
            return true;
        }

        private bool[] Group(int group)
        {
            if (group < 1 || group > GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(group), group, $"groupes de 1 à {GroupCount}");
            }
            return _groups[group - 1];
        }

        private void Require(int length)
        {
            if (length < _selected.Length)
            {
                throw new ArgumentException($"{length} valeurs pour {_selected.Length} unités");
            }
        }
    }
}
