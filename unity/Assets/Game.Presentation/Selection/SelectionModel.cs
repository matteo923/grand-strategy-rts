// T-S3-06 : sélection des soldats à la souris, logique pure (sans UnityEngine, testée dans tests/unit/SelectionTests.cs).
// Clic : soldat le plus proche sous le curseur ; cadre au-delà du seuil de glissé ; double-clic : tous les soldats visibles
// du même rôle ; Maj ajoute (ou retire au clic) ; groupes 1 à 9 (Ctrl+n assigne, n rappelle). Seuls les vivants comptent.
// La sélection est une liste d'indices de soldats triée par indice croissant : ordre stable, jamais de dictionnaire.
using System;
using Sim.Tactical.Units;

namespace Game.Presentation.Selection
{
    public sealed class SelectionModel
    {
        /// <summary>Groupes de contrôle : Ctrl+1 à Ctrl+9.</summary>
        public const int GroupCount = 9;

        private readonly Soldiers _soldiers;
        private readonly ScreenPositions _screen;
        private readonly SelectionSettings _settings;
        private readonly bool[] _selected;
        private readonly int[] _list;
        private readonly bool[][] _groups;
        private int _count;

        private bool _pressed;
        private float _downX, _downY, _curX, _curY;
        private int _lastClicked = -1;
        private float _lastClickTime, _lastClickX, _lastClickY;

        public SelectionModel(Soldiers soldiers, ScreenPositions screen, SelectionSettings settings)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _selected = new bool[soldiers.Capacity];
            _list = new int[soldiers.Capacity];
            _groups = new bool[GroupCount][];
            for (int g = 0; g < GroupCount; g++)
            {
                _groups[g] = new bool[soldiers.Capacity];
            }
        }

        /// <summary>Soldats sélectionnés, par indice croissant.</summary>
        public ReadOnlySpan<int> Selected => _list.AsSpan(0, _count);

        public bool IsSelected(int soldier) => (uint)soldier < (uint)_selected.Length && _selected[soldier];

        /// <summary>Vrai pendant le tracé d'un cadre (appui maintenu au-delà du seuil de glissé).</summary>
        public bool IsDragging => _pressed && Beyond(_curX - _downX, _curY - _downY, _settings.DragThresholdPx);

        /// <summary>Cadre en cours, en pixels (coins min et max), pour le dessin.</summary>
        public void DragRect(out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = Math.Min(_downX, _curX);
            maxX = Math.Max(_downX, _curX);
            minY = Math.Min(_downY, _curY);
            maxY = Math.Max(_downY, _curY);
        }

        public void PointerDown(float x, float y)
        {
            _pressed = true;
            _downX = _curX = x;
            _downY = _curY = y;
        }

        public void PointerMove(float x, float y)
        {
            _curX = x;
            _curY = y;
        }

        /// <summary>Relâchement du bouton gauche : cadre ou clic (double-clic si assez proche du précédent).</summary>
        /// <param name="time">Temps réel en secondes (non mis à l'échelle).</param>
        /// <param name="additive">Maj enfoncée.</param>
        public void PointerUp(float x, float y, float time, bool additive)
        {
            PointerMove(x, y);
            bool drag = IsDragging;
            _pressed = false;
            if (drag)
            {
                DragRect(out float minX, out float minY, out float maxX, out float maxY);
                SelectBox(minX, minY, maxX, maxY, additive);
                _lastClicked = -1;
                return;
            }

            int picked = Pick(x, y);
            bool doubleClick = picked >= 0 && picked == _lastClicked && time - _lastClickTime <= _settings.DoubleClickSeconds
                && !Beyond(x - _lastClickX, y - _lastClickY, _settings.DoubleClickPx);
            if (doubleClick)
            {
                SelectSameRole(picked, additive);
                _lastClicked = -1; // un troisième clic recommence
                return;
            }

            _lastClicked = picked;
            _lastClickTime = time;
            _lastClickX = x;
            _lastClickY = y;
            if (picked < 0)
            {
                if (!additive)
                {
                    Clear();
                }
            }
            else if (additive)
            {
                _selected[picked] = !_selected[picked];
                Rebuild();
            }
            else
            {
                Clear();
                _selected[picked] = true;
                Rebuild();
            }
        }

        /// <summary>Soldat vivant et visible le plus proche du point, dans le rayon de prise ; -1 sinon (égalité : plus petit indice).</summary>
        public int Pick(float x, float y)
        {
            int best = -1;
            float bestDistance = _settings.PickRadiusPx * _settings.PickRadiusPx;
            for (int s = 0; s < _soldiers.Count; s++)
            {
                if (!Selectable(s))
                {
                    continue;
                }
                float dx = _screen.X(s) - x, dy = _screen.Y(s) - y;
                float d = (dx * dx) + (dy * dy);
                if (d <= bestDistance && (best < 0 || d < bestDistance))
                {
                    best = s;
                    bestDistance = d;
                }
            }
            return best;
        }

        public void Clear()
        {
            Array.Clear(_selected, 0, _selected.Length);
            _count = 0;
        }

        /// <summary>Ctrl+<paramref name="group"/> : le groupe devient la sélection courante.</summary>
        public void AssignGroup(int group)
        {
            bool[] g = Group(group);
            Array.Copy(_selected, g, g.Length);
        }

        /// <summary>Touche <paramref name="group"/> : la sélection devient le groupe (Maj : s'y ajoute).</summary>
        public void RecallGroup(int group, bool additive)
        {
            bool[] g = Group(group);
            if (!additive)
            {
                Clear();
            }
            for (int s = 0; s < _soldiers.Count; s++)
            {
                _selected[s] |= g[s] && !_soldiers.IsDead(s);
            }
            Rebuild();
        }

        /// <summary>Membres vivants du groupe.</summary>
        public int GroupSize(int group)
        {
            bool[] g = Group(group);
            int n = 0;
            for (int s = 0; s < _soldiers.Count; s++)
            {
                n += g[s] && !_soldiers.IsDead(s) ? 1 : 0;
            }
            return n;
        }

        /// <summary>Retire les morts de la sélection et des groupes (à chaque image).</summary>
        public void PruneDead()
        {
            for (int s = 0; s < _soldiers.Count; s++)
            {
                if (_soldiers.IsDead(s))
                {
                    _selected[s] = false;
                    for (int g = 0; g < GroupCount; g++)
                    {
                        _groups[g][s] = false;
                    }
                }
            }
            Rebuild();
        }

        private void SelectBox(float minX, float minY, float maxX, float maxY, bool additive)
        {
            if (!additive)
            {
                Clear();
            }
            for (int s = 0; s < _soldiers.Count; s++)
            {
                float x = _screen.X(s), y = _screen.Y(s);
                if (Selectable(s) && x >= minX && x <= maxX && y >= minY && y <= maxY)
                {
                    _selected[s] = true;
                }
            }
            Rebuild();
        }

        // « Même type » = même rôle (fusilier, chef de groupe, mitrailleur…), parmi les soldats visibles à l'écran.
        private void SelectSameRole(int soldier, bool additive)
        {
            int role = _soldiers.RoleOf(soldier);
            if (!additive)
            {
                Clear();
            }
            for (int s = 0; s < _soldiers.Count; s++)
            {
                if (Selectable(s) && _soldiers.RoleOf(s) == role)
                {
                    _selected[s] = true;
                }
            }
            Rebuild();
        }

        private bool Selectable(int s) => _screen.IsVisible(s) && !_soldiers.IsDead(s);

        private void Rebuild()
        {
            _count = 0;
            for (int s = 0; s < _soldiers.Count; s++)
            {
                if (_selected[s])
                {
                    _list[_count++] = s;
                }
            }
        }

        private bool[] Group(int group)
        {
            if (group < 1 || group > GroupCount)
            {
                throw new ArgumentOutOfRangeException(nameof(group), group, $"groupe de 1 à {GroupCount}");
            }
            return _groups[group - 1];
        }

        private static bool Beyond(float dx, float dy, float limit) => (dx * dx) + (dy * dy) > limit * limit;
    }
}
