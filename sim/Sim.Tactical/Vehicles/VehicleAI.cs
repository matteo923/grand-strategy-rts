using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// IA subordonnée des véhicules (T-S5-08), règles dans <see cref="VehicleAIRules"/>. Indices partagés avec
    /// <see cref="VehicleDamage"/> ; l'appelant donne ses ordres par <see cref="MoveTo"/> et <see cref="Halt"/> (jamais
    /// directement au mouvement), l'IA les exécute par <see cref="VehicleMovement"/> et règle le canon de
    /// <see cref="VehicleGunnery"/>. Seul un véhicule posé et équipé réfléchit ; immobilisé, il ne manœuvre plus.
    /// <para>
    /// Menace : véhicule ennemi équipé, portant un canon, le plus proche dans la portée (plus petit indice à égalité). Un
    /// canon sans cible valide prend la menace. Obus : rapport r = pénétration de l'explosif / épaisseur effective de la face
    /// de coque présentée par la cible (avant, flanc ou arrière selon le relèvement, t × K_mat / cos pente) ; explosif si
    /// r ≥ seuil haut (face non blindée comprise), perforant si r ≤ seuil bas, rien entre les deux (hystérésis), jamais
    /// avant la tenue minimale ; sans cible, explosif si l'appelant engage de l'infanterie (<see cref="EngageInfantry"/>).
    /// </para>
    /// <para>
    /// Manœuvres (<see cref="VehicleManeuver"/>), par priorité : 1) repli, une fois, du véhicule endommagé (canon hors
    /// d'usage, équipiers hors de combat ou composants détruits aux seuils), à l'opposé de la menace ; 2) recul sous le feu
    /// (touché par un canon ennemi au tick précédent), à l'opposé du tireur ; 3) dégagement : bloqué en marche avant,
    /// marche arrière puis détour de côté (côté alterné, décalage croissant à chaque essai), puis reprise de l'ordre ; 4) à
    /// l'arrêt face à une menace : une fois par ordre, position défilée la plus proche (crête vers la menace qui domine le
    /// sol de la plage voulue), sinon avant de la coque tourné à l'angle voulu de la menace (pivot, réorienté seulement
    /// au-delà de la tolérance : jamais de rotation sans fin). Tout trajet qui s'écarte de la menace de plus de la limite
    /// arrière, recul et repli compris, se fait en marche arrière : jamais de dos à l'ennemi.
    /// </para>
    /// <para>
    /// Ordre d'un tick (avant <see cref="VehicleMovement.Step"/>) : 1) coups reçus depuis le tick précédent, canons par
    /// indice croissant ; 2) chaque véhicule par indice croissant : menace, cible et obus, manœuvre. Sans tirage aléatoire,
    /// sans allocation.
    /// </para>
    /// </summary>
    public sealed class VehicleAI
    {
        private const int RecordSize = 1 + 1 + 16 + 16 + 16 + 4 + 1 + 4 + 4 + 1 + 1 + 4;

        private static readonly Fix KmhToMps = Fix.FromRatio(10, 36);
        private static readonly Fix QuarterPi = Fix.Pi / (Fix)4;
        private static readonly Fix ThreeQuarterPi = Fix.Pi * Fix.FromRatio(3, 4);
        private static readonly Fix DegToRad = Fix.Pi / (Fix)180;
        private static readonly Fix Half = Fix.FromRatio(1, 2);

        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly BallisticsRules _ballistics;
        private readonly VehicleAIRules _rules;
        private readonly MobilityRules _mobility;
        private readonly VehicleDamage _damage;
        private readonly VehicleMovement _movement;
        private readonly VehicleGunnery _gunnery;
        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;

        private readonly int[] _apLine;
        private readonly int[] _heLine;
        private readonly Fix[] _hePenetration;
        private readonly Fix[] _reverseSpeed;

        private readonly VehicleManeuver[] _maneuver;
        private readonly bool[] _hasOrder;
        private readonly FVec2[] _order;
        private readonly FVec2[] _goal;
        private readonly FVec2[] _anchor;
        private readonly int[] _shellHold;
        private readonly bool[] _infantry;
        private readonly int[] _seenShots;
        private readonly int[] _threat;
        private readonly bool[] _defiladeTried;
        private readonly bool[] _retreated;
        private readonly int[] _attempts;
        private readonly bool[] _hit;
        private readonly FVec2[] _hitFrom;
        private readonly bool[] _direct; // T-S6-03 : contrôle direct, état dérivé (ni hash ni snapshot)

        public VehicleAI(DataRegistry<VehicleDefinition> vehicles, DataRegistry<ShellDefinition> shells, BallisticsRules ballistics, VehicleAIRules rules,
            MobilityRules mobility, VehicleDamage damage, VehicleMovement movement, VehicleGunnery gunnery, TacticalMap map, DerivedLayers layers)
        {
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _mobility = mobility ?? throw new ArgumentNullException(nameof(mobility));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _gunnery = gunnery ?? throw new ArgumentNullException(nameof(gunnery));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            if (shells == null)
            {
                throw new ArgumentNullException(nameof(shells));
            }

            int types = vehicles.Count;
            _apLine = new int[types];
            _heLine = new int[types];
            _hePenetration = new Fix[types];
            _reverseSpeed = new Fix[types];
            for (int t = 0; t < types; t++)
            {
                _apLine[t] = -1;
                _heLine[t] = -1;
                _reverseSpeed[t] = vehicles[t].OffroadSpeedKmh * KmhToMps * rules.ReverseSpeedFraction;
                VehicleWeapon gun = GunneryRules.MainGun(vehicles[t]);
                for (int a = 0; gun != null && a < gun.AmmoCount; a++)
                {
                    ShellDefinition shell = shells[shells.IndexOf(gun.AmmoShell(a))];
                    if (shell.Kind == ShellKind.HighExplosive && _heLine[t] < 0)
                    {
                        _heLine[t] = a;
                        _hePenetration[t] = shell.CaliberMm * ballistics.HighExplosiveMmPerCaliberMm;
                    }
                    else if (shell.Kind != ShellKind.HighExplosive && _apLine[t] < 0)
                    {
                        _apLine[t] = a;
                    }
                }
            }

            int capacity = damage.Capacity;
            _maneuver = new VehicleManeuver[capacity];
            _hasOrder = new bool[capacity];
            _order = new FVec2[capacity];
            _goal = new FVec2[capacity];
            _anchor = new FVec2[capacity];
            _shellHold = new int[capacity];
            _shellHold.AsSpan().Fill(rules.MinHoldTicks);
            _infantry = new bool[capacity];
            _seenShots = new int[capacity];
            _threat = new int[capacity];
            _threat.AsSpan().Fill(-1);
            _defiladeTried = new bool[capacity];
            _retreated = new bool[capacity];
            _attempts = new int[capacity];
            _hit = new bool[capacity];
            _hitFrom = new FVec2[capacity];
            _direct = new bool[capacity];
        }

        /// <summary>Ordre de déplacement : l'IA choisit le sens de marche et se dégage des obstacles en route.</summary>
        public void MoveTo(int vehicle, FVec2 destination)
        {
            CheckPlaced(vehicle);
            _hasOrder[vehicle] = true;
            _order[vehicle] = destination;
            _defiladeTried[vehicle] = false;
            _attempts[vehicle] = 0;
            Go(vehicle, VehicleManeuver.Moving, destination, _threat[vehicle]);
        }

        /// <summary>Oublie l'ordre et la manœuvre : le véhicule s'arrête.</summary>
        public void Halt(int vehicle)
        {
            CheckPlaced(vehicle);
            _hasOrder[vehicle] = false;
            _maneuver[vehicle] = VehicleManeuver.Idle;
            _movement.Stop(vehicle);
        }

        /// <summary>Le véhicule engage de l'infanterie (sans cible véhicule) : explosif.</summary>
        public void EngageInfantry(int vehicle, bool engaged) => _infantry[Check(vehicle)] = engaged;

        public VehicleManeuver ManeuverOf(int vehicle) => _maneuver[Check(vehicle)];

        /// <summary>Menace retenue au dernier tick, -1 pour aucune.</summary>
        public int ThreatOf(int vehicle) => _threat[Check(vehicle)];

        public bool HasOrder(int vehicle) => _hasOrder[Check(vehicle)];

        /// <summary>Contrôle direct (T-S6-03, posé à chaque tick par <see cref="VehicleControl.Push"/>) : l'IA ne pense plus pour ce véhicule.</summary>
        public void SetDirect(int vehicle, bool direct) => _direct[Check(vehicle)] = direct;

        /// <summary>Avance d'un tick, avant <see cref="VehicleMovement.Step"/>. Ordre : voir la classe.</summary>
        public void Step()
        {
            int count = _damage.Count;
            for (int s = 0; s < count; s++)
            {
                if (!_gunnery.IsArmed(s) || _gunnery.ShotsFiredOf(s) == _seenShots[s])
                {
                    continue;
                }
                _seenShots[s] = _gunnery.ShotsFiredOf(s);
                int hit = _gunnery.LastShotOf(s).Vehicle;
                if (hit >= 0 && hit != s && _damage.SideOf(hit) != _damage.SideOf(s))
                {
                    _hit[hit] = true;
                    _hitFrom[hit] = _movement.PositionOf(s);
                }
            }
            for (int v = 0; v < count; v++)
            {
                if (_movement.IsPlaced(v) && _damage.ConditionOf(v) == VehicleCondition.Crewed && !_direct[v])
                {
                    Think(v);
                }
                _hit[v] = false;
            }
        }

        private void Think(int v)
        {
            int previous = _threat[v];
            int threat = FindThreat(v);
            _threat[v] = threat;
            if (_gunnery.IsArmed(v))
            {
                int target = _gunnery.TargetOf(v);
                if (target != threat && (target < 0 || _damage.ConditionOf(target) != VehicleCondition.Crewed))
                {
                    _gunnery.SetTarget(v, threat);
                }
                ChooseShell(v);
            }
            if (!_damage.IsImmobilized(v))
            {
                Maneuver(v, threat, previous);
            }
        }

        private int FindThreat(int v)
        {
            FVec2 pos = _movement.PositionOf(v);
            int side = _damage.SideOf(v);
            Fix best = _rules.ThreatRange * _rules.ThreatRange;
            int found = -1;
            for (int u = 0; u < _damage.Count; u++)
            {
                if (u == v || _damage.SideOf(u) == side || !_movement.IsPlaced(u) || _damage.ConditionOf(u) != VehicleCondition.Crewed
                    || !_gunnery.Rules.HasGun(_damage.TypeOf(u)))
                {
                    continue;
                }
                Fix d = FVec2.DistanceSquared(pos, _movement.PositionOf(u));
                if (d < best || (d == best && found < 0))
                {
                    best = d;
                    found = u;
                }
            }
            return found;
        }

        private void ChooseShell(int v)
        {
            int type = _damage.TypeOf(v);
            int ap = _apLine[type], he = _heLine[type];
            if (_shellHold[v] < _rules.MinHoldTicks)
            {
                _shellHold[v]++;
            }
            if (ap < 0 || he < 0)
            {
                return;
            }
            int current = _gunnery.SelectedShellOf(v);
            int want = current;
            int target = _gunnery.TargetOf(v);
            if (target >= 0)
            {
                Fix thickness = PresentedThickness(target, _movement.PositionOf(v));
                Fix ratio = thickness == Fix.Zero ? _rules.HighExplosiveAbove : _hePenetration[type] / thickness;
                want = ratio >= _rules.HighExplosiveAbove ? he : ratio <= _rules.ArmorPiercingBelow ? ap : current;
            }
            else if (_infantry[v])
            {
                want = he;
            }
            if (_gunnery.RoundsOf(v, want) == 0)
            {
                want = want == he ? ap : he;
            }
            if (want != current && _shellHold[v] >= _rules.MinHoldTicks && _gunnery.RoundsOf(v, want) > 0)
            {
                _gunnery.SelectShell(v, want);
                _shellHold[v] = 0;
            }
        }

        /// <summary>Épaisseur effective (mm) de la face de coque que <paramref name="target"/> présente à un tireur en <paramref name="from"/>.</summary>
        private Fix PresentedThickness(int target, FVec2 from)
        {
            FVec2 at = _movement.PositionOf(target);
            Fix relative = Wrap(FixMath.Atan2(from.Y - at.Y, from.X - at.X) - _movement.YawOf(target));
            Fix abs = Fix.Abs(relative);
            ArmorSide side = abs <= QuarterPi ? ArmorSide.Front : abs >= ThreeQuarterPi ? ArmorSide.Rear : ArmorSide.Side;
            ArmorFace face = _vehicles[_damage.TypeOf(target)].Armor(VehiclePart.Hull, side);
            if (face.ThicknessMm == Fix.Zero)
            {
                return Fix.Zero;
            }
            return face.ThicknessMm * _ballistics.MaterialFactor(face.Material) / FixMath.Cos(face.SlopeDeg * DegToRad);
        }

        private void Maneuver(int v, int threat, int previous)
        {
            FVec2 pos = _movement.PositionOf(v);
            VehicleManeuver m = _maneuver[v];
            if (!_retreated[v] && Damaged(v))
            {
                _retreated[v] = true;
                _hasOrder[v] = false;
                Go(v, VehicleManeuver.Retreat, pos + (Away(v, threat >= 0, threat >= 0 ? _movement.PositionOf(threat) : pos) * _rules.RetreatMetres), threat);
                return;
            }
            if (_hit[v] && (m == VehicleManeuver.Idle || m == VehicleManeuver.Moving || m == VehicleManeuver.Defilade))
            {
                Go(v, VehicleManeuver.Recoil, pos + (Away(v, true, _hitFrom[v]) * _rules.RecoilMetres), -1);
                return;
            }
            bool blocked = _movement.BlockedTicksOf(v) >= _rules.UnstickTicks;
            switch (m)
            {
                case VehicleManeuver.Idle:
                    if (threat >= 0)
                    {
                        Hold(v, threat);
                    }
                    return;
                case VehicleManeuver.Unstick:
                    if (!_movement.HasDestination(v) || blocked)
                    {
                        Fix yaw = _movement.YawOf(v);
                        var across = new FVec2(-FixMath.Sin(yaw), FixMath.Cos(yaw));
                        Fix offset = _rules.UnstickOffsetMetres * (Fix.One + ((Fix)_attempts[v] * Half));
                        FVec2 aside = _anchor[v] + (across * ((_attempts[v] & 1) == 0 ? offset : -offset));
                        _attempts[v]++;
                        Go(v, VehicleManeuver.Detour, aside, threat);
                    }
                    return;
            }
            if (blocked && !_movement.IsReversing(v) && (m == VehicleManeuver.Moving || m == VehicleManeuver.Detour || m == VehicleManeuver.Defilade))
            {
                Fix yaw = _movement.YawOf(v);
                _anchor[v] = pos;
                _maneuver[v] = VehicleManeuver.Unstick;
                _goal[v] = Clamp(pos - (new FVec2(FixMath.Cos(yaw), FixMath.Sin(yaw)) * _rules.UnstickReverseMetres));
                _movement.SetReverse(v, _goal[v], _reverseSpeed[_damage.TypeOf(v)]);
                return;
            }
            if (!_movement.HasDestination(v) || blocked)
            {
                // Arrivée (ou marche arrière bloquée : la manœuvre s'arrête là).
                bool resume = _hasOrder[v] && (m == VehicleManeuver.Recoil || m == VehicleManeuver.Detour);
                if (m == VehicleManeuver.Moving)
                {
                    _hasOrder[v] = false;
                }
                _movement.Stop(v);
                _maneuver[v] = VehicleManeuver.Idle;
                if (resume)
                {
                    Go(v, VehicleManeuver.Moving, _order[v], threat);
                }
                return;
            }
            if (m == VehicleManeuver.Moving && threat != previous)
            {
                Go(v, VehicleManeuver.Moving, _goal[v], threat);
            }
        }

        /// <summary>À l'arrêt face à <paramref name="threat"/> : position défilée (une fois par ordre), sinon orientation de la coque.</summary>
        private void Hold(int v, int threat)
        {
            FVec2 pos = _movement.PositionOf(v);
            FVec2 enemy = _movement.PositionOf(threat);
            if (!_defiladeTried[v])
            {
                _defiladeTried[v] = true;
                if (FindDefilade(pos, enemy, out FVec2 cell) && FVec2.DistanceSquared(cell, pos) > _mobility.ArrivalMetres * _mobility.ArrivalMetres)
                {
                    Go(v, VehicleManeuver.Defilade, cell, threat);
                    return;
                }
            }
            if (_movement.HasFacing(v))
            {
                return;
            }
            Fix bearing = FixMath.Atan2(enemy.Y - pos.Y, enemy.X - pos.X);
            Fix offset = Wrap(_movement.YawOf(v) - bearing);
            Fix error = Fix.Abs(Fix.Abs(offset) - _rules.FacingAngle);
            if (error > _rules.FacingTolerance)
            {
                _movement.Face(v, bearing + (offset >= Fix.Zero ? _rules.FacingAngle : -_rules.FacingAngle));
            }
        }

        /// <summary>
        /// Cellule franchissable la plus proche (carré de recherche, rangées puis colonnes croissantes, première trouvée à
        /// égalité) dont la crête, entre les distances voulues vers <paramref name="enemy"/>, domine le sol de la plage voulue.
        /// </summary>
        private bool FindDefilade(FVec2 pos, FVec2 enemy, out FVec2 cell)
        {
            cell = pos;
            FVec2 toward = enemy - pos;
            Fix length = toward.Length;
            if (length == Fix.Zero)
            {
                return false;
            }
            FVec2 dir = toward / length;
            int cx = (int)Fix.Floor(pos.X), cy = (int)Fix.Floor(pos.Y);
            int search = _rules.DefiladeSearchMetres, step = _rules.DefiladeStepMetres;
            Mobility mobility = Mobility.Tracked;
            int best = int.MaxValue;
            for (int dy = -search; dy <= search; dy += step)
            {
                for (int dx = -search; dx <= search; dx += step)
                {
                    int x = cx + dx, y = cy + dy, d = (dx * dx) + (dy * dy);
                    if (d >= best || !_map.InBounds(x, y) || _mobility.GroundMultiplier(mobility, _map.GetGround(x, y)) == Fix.Zero
                        || (_layers.BlockersAt(x, y) & BlockerFlags.Movement) != 0)
                    {
                        continue;
                    }
                    var center = new FVec2((Fix)x + Half, (Fix)y + Half);
                    int ground = _map.GetHeight(x, y), crest = int.MinValue;
                    for (int k = _rules.CrestMinMetres; k <= _rules.CrestMaxMetres; k++)
                    {
                        FVec2 p = center + (dir * (Fix)k);
                        int px = (int)Fix.Floor(p.X), py = (int)Fix.Floor(p.Y);
                        if (_map.InBounds(px, py))
                        {
                            crest = Math.Max(crest, _map.GetHeight(px, py));
                        }
                    }
                    int rise = crest - ground;
                    if (crest != int.MinValue && rise >= _rules.RiseMinCm && rise <= _rules.RiseMaxCm)
                    {
                        best = d;
                        cell = center;
                    }
                }
            }
            return best != int.MaxValue;
        }

        /// <summary>Part vers <paramref name="goal"/> ; en marche arrière si le trajet s'écarte de la menace au-delà de la limite (ou pour un recul).</summary>
        private void Go(int v, VehicleManeuver maneuver, FVec2 goal, int threat)
        {
            FVec2 pos = _movement.PositionOf(v);
            goal = Clamp(goal);
            _maneuver[v] = maneuver;
            _goal[v] = goal;
            bool reverse = maneuver == VehicleManeuver.Recoil;
            FVec2 way = goal - pos;
            if (!reverse && threat >= 0 && way.LengthSquared > Fix.Zero)
            {
                FVec2 enemy = _movement.PositionOf(threat);
                Fix off = Fix.Abs(Wrap(FixMath.Atan2(way.Y, way.X) - FixMath.Atan2(enemy.Y - pos.Y, enemy.X - pos.X)));
                reverse = off > _rules.BackLimit;
            }
            if (reverse)
            {
                _movement.SetReverse(v, goal, _reverseSpeed[_damage.TypeOf(v)]);
            }
            else
            {
                _movement.SetDestination(v, goal);
            }
        }

        /// <summary>Direction qui s'éloigne de <paramref name="from"/> (ou l'arrière de la coque sans point).</summary>
        private FVec2 Away(int v, bool hasFrom, FVec2 from)
        {
            FVec2 away = _movement.PositionOf(v) - from;
            Fix length = away.Length;
            if (!hasFrom || length == Fix.Zero)
            {
                Fix yaw = _movement.YawOf(v);
                return new FVec2(-FixMath.Cos(yaw), -FixMath.Sin(yaw));
            }
            return away / length;
        }

        private bool Damaged(int v)
        {
            int type = _damage.TypeOf(v);
            VehicleDefinition def = _vehicles[type];
            if (_gunnery.Rules.HasGun(type) && !_damage.CanFireMainGun(v))
            {
                return true;
            }
            int crewOut = 0, destroyed = 0;
            for (int s = 0; s < def.Crew.Count; s++)
            {
                crewOut += _damage.CrewStatusOf(v, s) == CrewStatus.Active ? 0 : 1;
            }
            for (int c = 0; c < def.Components.Count; c++)
            {
                destroyed += _damage.IsComponentDestroyed(v, c) ? 1 : 0;
            }
            return crewOut >= _rules.RetreatCrewOut || destroyed >= _rules.RetreatComponentsDestroyed;
        }

        private FVec2 Clamp(FVec2 p)
        {
            Fix maxX = (Fix)(_map.Width - 1), maxY = (Fix)(_map.Height - 1);
            return new FVec2(Fix.Max(Fix.One, Fix.Min(maxX, p.X)), Fix.Max(Fix.One, Fix.Min(maxY, p.Y)));
        }

        /// <summary>Écrit l'état de chaque véhicule ajouté, dans l'ordre des indices.</summary>
        public void WriteHash(StateHasher hasher)
        {
            int count = _damage.Count;
            hasher.Write(count);
            for (int v = 0; v < count; v++)
            {
                hasher.Write((byte)_maneuver[v]);
                hasher.Write(_hasOrder[v]);
                hasher.Write(_order[v].X);
                hasher.Write(_order[v].Y);
                hasher.Write(_goal[v].X);
                hasher.Write(_goal[v].Y);
                hasher.Write(_anchor[v].X);
                hasher.Write(_anchor[v].Y);
                hasher.Write(_shellHold[v]);
                hasher.Write(_infantry[v]);
                hasher.Write(_seenShots[v]);
                hasher.Write(_threat[v]);
                hasher.Write(_defiladeTried[v]);
                hasher.Write(_retreated[v]);
                hasher.Write(_attempts[v]);
            }
        }

        /// <summary>Écrit l'état de chaque véhicule, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            int count = _damage.Count;
            writer.WriteCount(count);
            for (int v = 0; v < count; v++)
            {
                writer.WriteByte((byte)_maneuver[v]);
                writer.WriteBool(_hasOrder[v]);
                writer.WriteFix(_order[v].X);
                writer.WriteFix(_order[v].Y);
                writer.WriteFix(_goal[v].X);
                writer.WriteFix(_goal[v].Y);
                writer.WriteFix(_anchor[v].X);
                writer.WriteFix(_anchor[v].Y);
                writer.WriteInt32(_shellHold[v]);
                writer.WriteBool(_infantry[v]);
                writer.WriteInt32(_seenShots[v]);
                writer.WriteInt32(_threat[v]);
                writer.WriteBool(_defiladeTried[v]);
                writer.WriteBool(_retreated[v]);
                writer.WriteInt32(_attempts[v]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, après <see cref="VehicleGunnery.Load"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count != _damage.Count)
            {
                throw new InvalidDataException($"IA des véhicules : {count} véhicules pour {_damage.Count} dans les dégâts");
            }
            for (int v = 0; v < count; v++)
            {
                byte maneuver = reader.ReadByte();
                _maneuver[v] = (VehicleManeuver)maneuver;
                _hasOrder[v] = reader.ReadBool();
                _order[v] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _goal[v] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _anchor[v] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _shellHold[v] = reader.ReadInt32();
                _infantry[v] = reader.ReadBool();
                _seenShots[v] = reader.ReadInt32();
                _threat[v] = reader.ReadInt32();
                _defiladeTried[v] = reader.ReadBool();
                _retreated[v] = reader.ReadBool();
                _attempts[v] = reader.ReadInt32();
                bool bad = maneuver > (byte)VehicleManeuver.Retreat || _shellHold[v] < 0 || _shellHold[v] > _rules.MinHoldTicks
                    || _seenShots[v] < 0 || _threat[v] < -1 || _threat[v] >= count || _threat[v] == v || _attempts[v] < 0;
                if (bad)
                {
                    throw new InvalidDataException($"IA des véhicules : enregistrement {v} invalide");
                }
            }
        }

        private static Fix Wrap(Fix angle)
        {
            while (angle > Fix.Pi)
            {
                angle -= Fix.TwoPi;
            }
            while (angle <= -Fix.Pi)
            {
                angle += Fix.TwoPi;
            }
            return angle;
        }

        private int Check(int vehicle)
        {
            if ((uint)vehicle >= (uint)_damage.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, "véhicule inconnu");
            }
            return vehicle;
        }

        private void CheckPlaced(int vehicle)
        {
            if (!_movement.IsPlaced(Check(vehicle)))
            {
                throw new InvalidOperationException($"véhicule {vehicle} pas encore posé");
            }
        }
    }
}
