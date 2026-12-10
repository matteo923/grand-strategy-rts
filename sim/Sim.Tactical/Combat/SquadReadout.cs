using System;
using Core.Math;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Relevé d'escouade pour la lisibilité (T-S4-08) : ce que la vue affiche au-dessus de chaque escouade pour qu'un joueur voie
    /// « qui perd » d'un coup d'œil. Lecture seule de l'état (aucun tirage, aucune écriture, aucune allocation après
    /// construction) ; recalculé par <see cref="Update"/>, à appeler après un tick. Ce n'est pas un état de simulation : ni hash
    /// ni snapshot.
    /// <para>
    /// Par escouade : soldats (<see cref="TotalOf"/>), combattants (<see cref="FightingOf"/> : vivant, ni blessé grave ni hors
    /// de combat, ni en panique ni rendu, escouade ni en rupture ni rendue), suppression et couverture « de la majorité »
    /// (niveau le plus haut atteint ou dépassé par au moins la moitié des combattants ; couverture de chacun face à l'ennemi
    /// combattant le plus proche, <see cref="CoverPoints.ProtectionAt"/>), moral (<see cref="Morale"/>), force =
    /// combattants × moral / moral maximal (combattants seuls sans moral). Camp d'une escouade = camp de son premier soldat.
    /// Camp perdant = celui dont la somme des forces est la plus basse (−1 à égalité).
    /// </para>
    /// </summary>
    public sealed class SquadReadout
    {
        private readonly Soldiers _soldiers;
        private readonly Visibility _visibility;
        private readonly FireControl _fire;
        private readonly int[] _total;
        private readonly int[] _fighting;
        private readonly int[] _side;
        private readonly int[] _count; // effectifs par niveau (dérivé, remis à zéro à chaque escouade)
        private readonly SuppressionLevel[] _suppression;
        private readonly CoverLevel[] _cover;
        private readonly Fix[] _strength;
        private readonly Fix[] _sideStrength = new Fix[2];

        /// <param name="squads">Nombre d'escouades suivies (indices 0 à <paramref name="squads"/> − 1).</param>
        public SquadReadout(Soldiers soldiers, Visibility visibility, FireControl fire, int squads)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            _fire = fire ?? throw new ArgumentNullException(nameof(fire));
            if (squads <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(squads), squads, "au moins une escouade");
            }
            _total = new int[squads];
            _fighting = new int[squads];
            _side = new int[squads];
            _count = new int[4];
            _suppression = new SuppressionLevel[squads];
            _cover = new CoverLevel[squads];
            _strength = new Fix[squads];
        }

        public int SquadCount => _total.Length;

        /// <summary>Camp de l'escouade (celui de son premier soldat), ou −1 si elle n'a aucun soldat.</summary>
        public int SideOf(int squad) => _side[Check(squad)];

        public int TotalOf(int squad) => _total[Check(squad)];

        public int FightingOf(int squad) => _fighting[Check(squad)];

        public SuppressionLevel SuppressionOf(int squad) => _suppression[Check(squad)];

        public CoverLevel CoverOf(int squad) => _cover[Check(squad)];

        public MoraleLevel MoraleLevelOf(int squad) => _fire.Morale == null ? MoraleLevel.Steady : _fire.Morale.MoraleLevelOf(Check(squad));

        /// <summary>Combattants × moral / moral maximal.</summary>
        public Fix StrengthOf(int squad) => _strength[Check(squad)];

        /// <summary>Somme des forces des escouades du camp (0 ou 1).</summary>
        public Fix SideStrength(int side)
        {
            if ((uint)side > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, "camp 0 ou 1");
            }
            return _sideStrength[side];
        }

        /// <summary>Camp de plus petite force, ou −1 à égalité.</summary>
        public int LosingSide() => _sideStrength[0] == _sideStrength[1] ? -1 : _sideStrength[0] < _sideStrength[1] ? 0 : 1;

        /// <summary>Recalcule le relevé depuis l'état courant ; un soldat d'une escouade non suivie lève une exception.</summary>
        public void Update()
        {
            int n = _soldiers.Count;
            Array.Clear(_total, 0, _total.Length);
            Array.Clear(_fighting, 0, _fighting.Length);
            _sideStrength[0] = _sideStrength[1] = Fix.Zero;
            for (int q = 0; q < _side.Length; q++)
            {
                _side[q] = -1;
            }
            for (int i = 0; i < n; i++)
            {
                int q = _soldiers.SquadOf(i);
                if ((uint)q >= (uint)_total.Length)
                {
                    throw new InvalidOperationException($"relevé : escouade {q} du soldat {i} non suivie ({_total.Length} escouades)");
                }
                _total[q]++;
                _side[q] = _side[q] < 0 ? _visibility.SideOf(i) : _side[q];
                _fighting[q] += Fights(i) ? 1 : 0;
            }
            for (int q = 0; q < _total.Length; q++)
            {
                _suppression[q] = (SuppressionLevel)Majority(q, cover: false);
                _cover[q] = (CoverLevel)Majority(q, cover: true);
                Fix fighting = (Fix)_fighting[q];
                _strength[q] = _fire.Morale == null ? fighting : fighting * _fire.Morale.MoraleOf(q) / _fire.Morale.Rules.MaxMorale;
                if (_side[q] == 0 || _side[q] == 1)
                {
                    _sideStrength[_side[q]] += _strength[q];
                }
            }
        }

        /// <summary>Niveau le plus haut atteint ou dépassé par au moins la moitié des combattants de l'escouade (0 sans combattant).</summary>
        private int Majority(int q, bool cover)
        {
            if (_fighting[q] == 0)
            {
                return 0;
            }
            Array.Clear(_count, 0, _count.Length);
            int n = _soldiers.Count;
            for (int i = 0; i < n; i++)
            {
                if (_soldiers.SquadOf(i) == q && Fights(i))
                {
                    _count[cover ? (int)CoverFacingEnemy(i) : _fire.Morale == null ? 0 : (int)_fire.Morale.SuppressionLevelOf(i)]++;
                }
            }
            int atLeast = 0;
            for (int level = _count.Length - 1; level > 0; level--)
            {
                atLeast += _count[level];
                if (2 * atLeast >= _fighting[q])
                {
                    return level;
                }
            }
            return 0;
        }

        /// <summary>Couverture du soldat face à l'ennemi combattant le plus proche (aucune sans ennemi ou sans points de couverture).</summary>
        private CoverLevel CoverFacingEnemy(int i)
        {
            if (_fire.Cover == null)
            {
                return CoverLevel.None;
            }
            FVec2 at = _soldiers.PositionOf(i);
            int side = _visibility.SideOf(i), nearest = -1;
            Fix best = Fix.Zero;
            int n = _soldiers.Count;
            for (int j = 0; j < n; j++)
            {
                if (_visibility.SideOf(j) == side || !Fights(j))
                {
                    continue;
                }
                Fix d = FVec2.DistanceSquared(_soldiers.PositionOf(j), at);
                if (nearest < 0 || d < best)
                {
                    nearest = j;
                    best = d;
                }
            }
            return nearest < 0 ? CoverLevel.None : _fire.Cover.ProtectionAt(at, _soldiers.PositionOf(nearest));
        }

        private bool Fights(int i)
        {
            SoldierState state = _soldiers.StateOf(i);
            if (state == SoldierState.Dead || state == SoldierState.Wounded)
            {
                return false;
            }
            Morale morale = _fire.Morale;
            if (morale != null && (!morale.CanFire(i) || morale.MoraleLevelOf(_soldiers.SquadOf(i)) >= MoraleLevel.Broken))
            {
                return false;
            }
            return _fire.Casualties == null || !_fire.Casualties.IsOutOfCombat(i);
        }

        private int Check(int squad)
        {
            if ((uint)squad >= (uint)_total.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(squad), squad, $"escouade inconnue ({_total.Length} suivies)");
            }
            return squad;
        }
    }
}
