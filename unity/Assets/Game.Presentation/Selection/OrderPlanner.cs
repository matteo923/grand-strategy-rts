// T-S3-06 : traduction d'un clic droit (ou d'une touche) en ordres de simulation (T-S3-05), logique pure. Un ordre par
// unité de la sélection (formation, ou soldat isolé), adressé à son exécutant (chef = premier vivant). La présentation ne
// fait que choisir le verbe et le point : la simulation reste seule juge (un ordre invalide y est compté et ignoré).
// Clic droit : sur un soldat d'une autre unité → Follow ; sur un bâtiment → Garrison ; sinon le verbe armé (Move par
// défaut, MoveFast, Sneak, Face). Touches : Hold, Retreat (vers le bord de carte le plus proche de chaque exécutant).
#nullable enable
using System;
using Core.Math;
using Sim.Tactical.Navigation;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Game.Presentation.Selection
{
    public sealed class OrderPlanner
    {
        private const int Centimetres = 100;

        private readonly Soldiers _soldiers;
        private readonly Formations _formations;
        private readonly NavGrid _grid;
        private readonly BuildingLayer? _buildings;
        private readonly SelectionSettings _settings;
        private readonly bool[] _seenFormation;
        private readonly bool[] _seenSoldier;
        private readonly int[] _executors;

        /// <param name="buildings">Bâtiments de la carte, ou <c>null</c> (aucune garnison possible).</param>
        public OrderPlanner(Soldiers soldiers, Formations formations, NavGrid grid, BuildingLayer? buildings, SelectionSettings settings)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _formations = formations ?? throw new ArgumentNullException(nameof(formations));
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _buildings = buildings;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _seenFormation = new bool[formations.Capacity];
            _seenSoldier = new bool[soldiers.Capacity];
            _executors = new int[soldiers.Capacity];
        }

        /// <summary>
        /// Exécutant de chaque unité représentée dans <paramref name="selected"/>, une fois chacun, dans l'ordre de première
        /// apparition : chef vivant d'une formation, ou soldat isolé vivant. Retourne le nombre écrit.
        /// </summary>
        public int Executors(ReadOnlySpan<int> selected, Span<int> output)
        {
            Array.Clear(_seenFormation, 0, _seenFormation.Length);
            Array.Clear(_seenSoldier, 0, _seenSoldier.Length);
            int n = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                int s = selected[i];
                if (_soldiers.IsDead(s))
                {
                    continue;
                }
                int f = _formations.FormationOf(s);
                int exec = s;
                if (f >= 0)
                {
                    if (_seenFormation[f])
                    {
                        continue;
                    }
                    _seenFormation[f] = true;
                    exec = _formations.LeaderOf(f);
                }
                if (exec < 0 || _seenSoldier[exec] || n >= output.Length)
                {
                    continue;
                }
                _seenSoldier[exec] = true;
                output[n++] = exec;
            }
            return n;
        }

        /// <summary>
        /// Clic droit au point <paramref name="point"/> (m, sol de la carte). <paramref name="targetSoldier"/> : soldat sous le
        /// curseur, ou -1. <paramref name="armed"/> : Move, MoveFast, Sneak ou Face. <paramref name="queued"/> : Maj.
        /// Retourne le nombre d'ordres écrits (0 si rien n'est sélectionné ou si le point est hors carte).
        /// </summary>
        public int RightClick(ReadOnlySpan<int> selected, FVec2 point, int targetSoldier, OrderKind armed, bool queued, Span<Order> output)
        {
            if (armed != OrderKind.Move && armed != OrderKind.MoveFast && armed != OrderKind.Sneak && armed != OrderKind.Face)
            {
                throw new ArgumentException($"verbe de clic droit invalide : {armed}", nameof(armed));
            }
            if (!InsideMap(point))
            {
                return 0;
            }
            int count = Executors(selected, _executors);
            int target = targetSoldier >= 0 && targetSoldier < _soldiers.Count && !_soldiers.IsDead(targetSoldier) ? targetSoldier : -1;
            int building = BuildingAt(point);
            int n = 0;
            for (int i = 0; i < count && n < output.Length; i++)
            {
                int exec = _executors[i];
                int uid = _soldiers.UidOf(exec);
                if (target >= 0 && !SameUnit(exec, target))
                {
                    output[n++] = Order.Follow(uid, _soldiers.UidOf(target), queued);
                }
                else if (building >= 0)
                {
                    output[n++] = Order.Garrison(uid, building, queued);
                }
                else
                {
                    output[n++] = armed switch
                    {
                        OrderKind.MoveFast => Order.MoveFast(uid, point, queued),
                        OrderKind.Sneak => Order.Sneak(uid, point, queued),
                        OrderKind.Face => Order.Face(uid, Angle(point - _soldiers.PositionOf(exec)), queued),
                        _ => Order.Move(uid, point, queued),
                    };
                }
            }
            return n;
        }

        /// <summary>Ordre sans point : <c>Hold</c> (Maj possible) ou <c>Retreat</c> (jamais en file) vers le bord le plus proche.</summary>
        public int Immediate(ReadOnlySpan<int> selected, OrderKind kind, bool queued, Span<Order> output)
        {
            if (kind != OrderKind.Hold && kind != OrderKind.Retreat)
            {
                throw new ArgumentException($"ordre immédiat invalide : {kind}", nameof(kind));
            }
            int count = Executors(selected, _executors);
            int n = 0;
            for (int i = 0; i < count && n < output.Length; i++)
            {
                int exec = _executors[i];
                int uid = _soldiers.UidOf(exec);
                output[n++] = kind == OrderKind.Hold ? Order.Hold(uid, queued) : Order.Retreat(uid, RetreatPoint(_soldiers.PositionOf(exec)));
            }
            return n;
        }

        /// <summary>Point de repli : projection sur le bord de carte le plus proche, en retrait (égalité : gauche, droite, bas, haut).</summary>
        public FVec2 RetreatPoint(FVec2 from)
        {
            Fix inset = _settings.RetreatEdgeInset;
            Fix maxX = (Fix)_grid.Width - inset, maxY = (Fix)_grid.Height - inset;
            Fix x = Fix.Max(inset, Fix.Min(maxX, from.X)), y = Fix.Max(inset, Fix.Min(maxY, from.Y));
            Fix left = from.X, right = (Fix)_grid.Width - from.X, bottom = from.Y, top = (Fix)_grid.Height - from.Y;
            Fix best = Fix.Min(Fix.Min(left, right), Fix.Min(bottom, top));
            if (best == left)
            {
                return new FVec2(inset, y);
            }
            if (best == right)
            {
                return new FVec2(maxX, y);
            }
            return best == bottom ? new FVec2(x, inset) : new FVec2(x, maxY);
        }

        /// <summary>Bâtiment dont l'emprise (rectangle tourné, bords inclus) contient le point, ou -1 (premier par indice).</summary>
        public int BuildingAt(FVec2 point)
        {
            if (_buildings == null)
            {
                return -1;
            }
            for (int b = 0; b < _buildings.Count; b++)
            {
                BuildingDefinition type = _buildings.DefinitionOf(b);
                FVec2 d = point - _buildings.PositionOf(b);
                Fix angle = _buildings.OrientationOf(b);
                Fix cos = FixMath.Cos(angle), sin = FixMath.Sin(angle);
                Fix lx = (d.X * cos) + (d.Y * sin), ly = (d.Y * cos) - (d.X * sin); // rotation inverse dans le repère du bâtiment
                if (lx >= Fix.Zero && ly >= Fix.Zero && lx <= Fix.FromRatio(type.WidthCm, Centimetres)
                    && ly <= Fix.FromRatio(type.DepthCm, Centimetres))
                {
                    return b;
                }
            }
            return -1;
        }

        private bool InsideMap(FVec2 p) =>
            p.X >= Fix.Zero && p.Y >= Fix.Zero && p.X < (Fix)_grid.Width && p.Y < (Fix)_grid.Height;

        private bool SameUnit(int a, int b)
        {
            int fa = _formations.FormationOf(a);
            return a == b || (fa >= 0 && fa == _formations.FormationOf(b));
        }

        // Même convention que la simulation : angle dans [0, 2 pi), 0 vers les x croissants.
        private static Fix Angle(FVec2 direction)
        {
            Fix a = FixMath.Atan2(direction.Y, direction.X);
            if (a < Fix.Zero)
            {
                a += Fix.TwoPi;
            }
            return a >= Fix.TwoPi ? Fix.Zero : a;
        }
    }
}
