using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Dégâts des véhicules (T-S5-04), tableaux de capacité fixe (règles : <see cref="DamageRules"/>). Par véhicule : type
    /// (rang dans le registre), camp, <see cref="VehicleCondition"/>, points de vie de chaque composant et
    /// <see cref="CrewStatus"/> de chaque poste (ordre de la définition), incendie, explosion, réparation, attelage, capture.
    /// <para><see cref="ApplyShot"/> consomme un <see cref="ShotResult"/> de <see cref="Ballistics.ResolveShot"/>. Tirages sur
    /// le flux <c>tir</c>, dans cet ordre, seulement si la face est percée et le véhicule pas détruit : pour chaque composant
    /// (ordre de la trajectoire), les dégâts, puis, pour des munitions d'un véhicule cité, l'explosion (qui arrête tout :
    /// véhicule détruit, équipiers à bord tués), ou, pour un moteur ou un réservoir pas encore en feu, l'incendie ; puis pour
    /// chaque équipier à bord touché (valide ou blessé), la mort (sinon blessure ; un blessé touché meurt). Enfin l'abandon :
    /// incendie, au moins <see cref="DamageRules.AbandonOutOfAction"/> équipiers hors de combat, un poste tenant une fonction
    /// de <see cref="DamageRules.AbandonKeyRoles"/> tué, ou plus aucun valide ; les valides sortent (<see cref="CrewStatus.BailedOut"/>),
    /// les blessés restent à bord.</para>
    /// <para><see cref="Step"/>, par indice croissant : incendie (épave au bout du délai, blessés à bord tués), réparation
    /// (composant rendu à ses points de vie pleins), capture d'un abandonné (troupes d'un seul camp ennemi dans le rayon,
    /// propriétaire absent, pendant le délai). Les explosions ne se propagent pas aux voisins (pas de réaction en chaîne).</para>
    /// </summary>
    public sealed class VehicleDamage
    {
        /// <summary>Composants et postes au plus par véhicule (limite de structure, pas une valeur de jeu).</summary>
        public const int MaxSlots = 16;

        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly DamageRules _rules;
        private readonly int[] _type, _side, _burnTicks, _repairing, _repairTicks, _towedBy, _claimSide, _claimTicks, _hp;
        private readonly VehicleCondition[] _condition;
        private readonly bool[] _exploded, _repairExternal;
        private readonly CrewStatus[] _crew;

        public VehicleDamage(DataRegistry<VehicleDefinition> vehicles, DamageRules rules, int capacity)
        {
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _type = new int[capacity];
            _side = new int[capacity];
            _burnTicks = new int[capacity];
            _repairing = new int[capacity];
            _repairTicks = new int[capacity];
            _towedBy = new int[capacity];
            _claimSide = new int[capacity];
            _claimTicks = new int[capacity];
            _condition = new VehicleCondition[capacity];
            _exploded = new bool[capacity];
            _repairExternal = new bool[capacity];
            _hp = new int[capacity * MaxSlots];
            _crew = new CrewStatus[capacity * MaxSlots];
        }

        public int Count { get; private set; }

        public int Capacity => _type.Length;

        /// <summary>Ajoute un véhicule intact et équipé du type <paramref name="vehicleType"/> (rang du registre) ; rend son indice.</summary>
        public int Add(int vehicleType, int side)
        {
            if (vehicleType < 0 || vehicleType >= _vehicles.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicleType));
            }
            if (side < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(side));
            }
            VehicleDefinition def = _vehicles[vehicleType];
            if (def.Components.Count > MaxSlots || def.Crew.Count > MaxSlots)
            {
                throw new ArgumentException(def.Id + $" : plus de {MaxSlots} composants ou postes", nameof(vehicleType));
            }
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"capacité de {Capacity} véhicules atteinte");
            }
            int v = Count++;
            _type[v] = vehicleType;
            _side[v] = side;
            _condition[v] = VehicleCondition.Crewed;
            _burnTicks[v] = 0;
            _exploded[v] = false;
            _repairing[v] = -1;
            _repairTicks[v] = 0;
            _repairExternal[v] = false;
            _towedBy[v] = -1;
            _claimSide[v] = -1;
            _claimTicks[v] = 0;
            for (int c = 0; c < MaxSlots; c++)
            {
                _hp[(v * MaxSlots) + c] = c < def.Components.Count ? _rules.ComponentHitPoints(def.Components[c].Kind) : 0;
                _crew[(v * MaxSlots) + c] = CrewStatus.Active;
            }
            return v;
        }

        public int TypeOf(int vehicle) => _type[Check(vehicle)];

        /// <summary>Camp propriétaire (change à la capture).</summary>
        public int SideOf(int vehicle) => _side[Check(vehicle)];

        public VehicleCondition ConditionOf(int vehicle) => _condition[Check(vehicle)];

        public bool IsBurning(int vehicle) => _burnTicks[Check(vehicle)] > 0;

        public bool HasExploded(int vehicle) => _exploded[Check(vehicle)];

        public int ComponentHitPointsOf(int vehicle, int component) => _hp[Slot(vehicle, component, Def(vehicle).Components.Count)];

        public bool IsComponentDestroyed(int vehicle, int component) => ComponentHitPointsOf(vehicle, component) == 0;

        public CrewStatus CrewStatusOf(int vehicle, int station) => _crew[Slot(vehicle, station, Def(vehicle).Crew.Count)];

        /// <summary>Composant en réparation (-1 : aucun) et ticks restants.</summary>
        public int RepairingOf(int vehicle) => _repairing[Check(vehicle)];

        public int RepairTicksLeftOf(int vehicle) => _repairTicks[Check(vehicle)];

        /// <summary>Véhicule qui remorque <paramref name="towed"/> (-1 : aucun).</summary>
        public int TowerOf(int towed) => _towedBy[Check(towed)];

        /// <summary>
        /// Vrai si le véhicule ne peut pas rouler par lui-même : pas équipé, sans moteur (pièce tractée), moteur, transmission,
        /// chenilles ou roues détruits, ou aucun pilote valide.
        /// </summary>
        public bool IsImmobilized(int vehicle)
        {
            VehicleDefinition def = Def(vehicle);
            if (_condition[vehicle] != VehicleCondition.Crewed || !def.HasEngine || !HasActive(vehicle, CrewRole.Driver))
            {
                return true;
            }
            for (int c = 0; c < def.Components.Count; c++)
            {
                ComponentKind k = def.Components[c].Kind;
                bool drive = k == ComponentKind.Engine || k == ComponentKind.Transmission || k == ComponentKind.Tracks || k == ComponentKind.Wheels;
                if (drive && _hp[(vehicle * MaxSlots) + c] == 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vrai si le canon principal peut tirer : véhicule équipé, canon présent et intact, tireur valide.</summary>
        public bool CanFireMainGun(int vehicle)
        {
            VehicleDefinition def = Def(vehicle);
            if (_condition[vehicle] != VehicleCondition.Crewed || !HasActive(vehicle, CrewRole.Gunner))
            {
                return false;
            }
            for (int c = 0; c < def.Components.Count; c++)
            {
                if (def.Components[c].Kind == ComponentKind.MainGun && _hp[(vehicle * MaxSlots) + c] > 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Applique au véhicule le tir <paramref name="shot"/> : composants (rangs) et postes touchés en tête de
        /// <paramref name="components"/> et <paramref name="crew"/> (tampons de <see cref="Ballistics.ResolveShot"/>). Sans
        /// effet ni tirage si la face n'est pas percée ou si le véhicule est détruit. Ordre des tirages : voir la classe.
        /// </summary>
        public void ApplyShot(int vehicle, in ShotResult shot, ReadOnlySpan<int> components, ReadOnlySpan<int> crew, Pcg32 rng)
        {
            VehicleDefinition def = Def(vehicle);
            if (shot.Outcome != ShotOutcome.Penetrated || _condition[vehicle] == VehicleCondition.Destroyed)
            {
                return;
            }
            int b = vehicle * MaxSlots;
            for (int i = 0; i < shot.ComponentHits; i++)
            {
                int c = components[i];
                Slot(vehicle, c, def.Components.Count);
                int damage = rng.NextInt(_rules.MinHitDamage, _rules.MaxHitDamage + 1);
                _hp[b + c] = damage >= _hp[b + c] ? 0 : _hp[b + c] - damage;
                ComponentKind kind = def.Components[c].Kind;
                Fix explosion = _rules.AmmoExplosionChance(_type[vehicle]);
                if (kind == ComponentKind.AmmoRack && explosion > Fix.Zero)
                {
                    if (rng.NextFix() < explosion)
                    {
                        _exploded[vehicle] = true;
                        Destroy(vehicle);
                        return;
                    }
                }
                else if ((kind == ComponentKind.Engine || kind == ComponentKind.FuelTank) && _burnTicks[vehicle] == 0
                    && rng.NextFix() < _rules.FireChance)
                {
                    _burnTicks[vehicle] = _rules.FireBurnOutTicks;
                }
            }
            for (int i = 0; i < shot.CrewHits; i++)
            {
                int s = crew[i];
                Slot(vehicle, s, def.Crew.Count);
                CrewStatus status = _crew[b + s];
                if (status == CrewStatus.Active || status == CrewStatus.Wounded)
                {
                    bool killed = status == CrewStatus.Wounded || rng.NextFix() < _rules.CrewKillChance;
                    _crew[b + s] = killed ? CrewStatus.Dead : CrewStatus.Wounded;
                }
            }
            if (_condition[vehicle] == VehicleCondition.Crewed && MustAbandon(vehicle, def))
            {
                Abandon(vehicle, def);
            }
        }

        /// <summary>
        /// Commence la réparation du premier composant détruit (ordre de la définition) ; faux si aucun, si le véhicule est
        /// détruit, en feu ou déjà en réparation, ou, sans <paramref name="externalTeam"/>, s'il n'est pas équipé d'au moins
        /// <see cref="DamageRules.RepairCrewMin"/> valides. Durée : <see cref="DamageRules.RepairTicks"/> du composant.
        /// </summary>
        public bool BeginRepair(int vehicle, bool externalTeam)
        {
            VehicleDefinition def = Def(vehicle);
            if (_condition[vehicle] == VehicleCondition.Destroyed || _burnTicks[vehicle] > 0 || _repairing[vehicle] >= 0
                || (!externalTeam && (_condition[vehicle] != VehicleCondition.Crewed || ActiveCount(vehicle, def) < _rules.RepairCrewMin)))
            {
                return false;
            }
            for (int c = 0; c < def.Components.Count; c++)
            {
                if (_hp[(vehicle * MaxSlots) + c] == 0)
                {
                    _repairing[vehicle] = c;
                    _repairTicks[vehicle] = _rules.RepairTicks(def.Components[c].Kind);
                    _repairExternal[vehicle] = externalTeam;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Attelle <paramref name="towed"/> à <paramref name="tower"/> ; faux si le tracteur n'est pas équipé, est immobilisé,
        /// remorque ou est remorqué, si le remorqué est détruit, en feu, déjà attelé, mobile par lui-même ou tracteur, ou si
        /// les deux sont à plus de <see cref="DamageRules.TowMaxDistanceM"/> (distance horizontale).
        /// </summary>
        public bool Hitch(int tower, int towed, in VehiclePose towerPose, in VehiclePose towedPose)
        {
            Check(tower);
            Check(towed);
            if (tower == towed || IsImmobilized(tower) || _towedBy[tower] >= 0 || IsTowing(tower) || IsTowing(towed)
                || _condition[towed] == VehicleCondition.Destroyed || _burnTicks[towed] > 0 || _towedBy[towed] >= 0 || !IsImmobilized(towed))
            {
                return false;
            }
            var d = new FVec2(towerPose.Position.X - towedPose.Position.X, towerPose.Position.Y - towedPose.Position.Y);
            if (FVec2.Dot(d, d) > _rules.TowMaxDistanceM * _rules.TowMaxDistanceM)
            {
                return false;
            }
            _towedBy[towed] = tower;
            return true;
        }

        public void Unhitch(int towed) => _towedBy[Check(towed)] = -1;

        /// <summary>
        /// Avance d'un tick. <paramref name="poses"/> : pose de chaque véhicule (au moins <see cref="Count"/>) ;
        /// <paramref name="troops"/> et <paramref name="troopSides"/> : positions et camps des troupes à pied qui peuvent
        /// capturer (camp négatif : ignoré).
        /// </summary>
        public void Step(ReadOnlySpan<VehiclePose> poses, ReadOnlySpan<FVec2> troops, ReadOnlySpan<int> troopSides)
        {
            if (poses.Length < Count || troopSides.Length < troops.Length)
            {
                throw new ArgumentException("Step : tableaux trop courts");
            }
            Fix r2 = _rules.CaptureRadiusM * _rules.CaptureRadiusM;
            for (int v = 0; v < Count; v++)
            {
                if (_burnTicks[v] > 0 && --_burnTicks[v] == 0)
                {
                    Destroy(v);
                }
                if (_repairing[v] >= 0)
                {
                    bool stopped = _condition[v] == VehicleCondition.Destroyed || _burnTicks[v] > 0
                        || (!_repairExternal[v] && _condition[v] != VehicleCondition.Crewed);
                    if (stopped || --_repairTicks[v] == 0)
                    {
                        if (!stopped)
                        {
                            _hp[(v * MaxSlots) + _repairing[v]] = _rules.ComponentHitPoints(Def(v).Components[_repairing[v]].Kind);
                        }
                        _repairing[v] = -1;
                        _repairTicks[v] = 0;
                    }
                }
                StepCapture(v, poses[v], troops, troopSides, r2);
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(Count);
            for (int v = 0; v < Count; v++)
            {
                hasher.Write(_type[v]);
                hasher.Write(_side[v]);
                hasher.Write((byte)_condition[v]);
                hasher.Write(_burnTicks[v]);
                hasher.Write(_exploded[v]);
                hasher.Write(_repairing[v]);
                hasher.Write(_repairTicks[v]);
                hasher.Write(_repairExternal[v]);
                hasher.Write(_towedBy[v]);
                hasher.Write(_claimSide[v]);
                hasher.Write(_claimTicks[v]);
                for (int c = 0; c < MaxSlots; c++)
                {
                    hasher.Write(_hp[(v * MaxSlots) + c]);
                    hasher.Write((byte)_crew[(v * MaxSlots) + c]);
                }
            }
        }

        /// <summary>Écrit l'état de chaque véhicule, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteCount(Count);
            for (int v = 0; v < Count; v++)
            {
                writer.WriteInt32(_type[v]);
                writer.WriteInt32(_side[v]);
                writer.WriteByte((byte)_condition[v]);
                writer.WriteInt32(_burnTicks[v]);
                writer.WriteBool(_exploded[v]);
                writer.WriteInt32(_repairing[v]);
                writer.WriteInt32(_repairTicks[v]);
                writer.WriteBool(_repairExternal[v]);
                writer.WriteInt32(_towedBy[v]);
                writer.WriteInt32(_claimSide[v]);
                writer.WriteInt32(_claimTicks[v]);
                for (int c = 0; c < MaxSlots; c++)
                {
                    writer.WriteInt32(_hp[(v * MaxSlots) + c]);
                    writer.WriteByte((byte)_crew[(v * MaxSlots) + c]);
                }
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/> dans cette instance (mêmes registre et règles) ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(4 + 4 + 1 + 4 + 1 + 4 + 4 + 1 + 4 + 4 + 4 + (MaxSlots * 5));
            if (count > Capacity)
            {
                throw new InvalidDataException($"véhicules : {count} pour une capacité de {Capacity}");
            }
            Count = count;
            for (int v = 0; v < count; v++)
            {
                _type[v] = reader.ReadInt32();
                _side[v] = reader.ReadInt32();
                _condition[v] = (VehicleCondition)reader.ReadByte();
                _burnTicks[v] = reader.ReadInt32();
                _exploded[v] = reader.ReadBool();
                _repairing[v] = reader.ReadInt32();
                _repairTicks[v] = reader.ReadInt32();
                _repairExternal[v] = reader.ReadBool();
                _towedBy[v] = reader.ReadInt32();
                _claimSide[v] = reader.ReadInt32();
                _claimTicks[v] = reader.ReadInt32();
                bool bad = false;
                for (int c = 0; c < MaxSlots; c++)
                {
                    _hp[(v * MaxSlots) + c] = reader.ReadInt32();
                    _crew[(v * MaxSlots) + c] = (CrewStatus)reader.ReadByte();
                    bad |= _hp[(v * MaxSlots) + c] < 0 || (byte)_crew[(v * MaxSlots) + c] > (byte)CrewStatus.BailedOut;
                }
                if (bad || _type[v] < 0 || _type[v] >= _vehicles.Count || _side[v] < 0 || (byte)_condition[v] > (byte)VehicleCondition.Destroyed
                    || _burnTicks[v] < 0 || _repairing[v] < -1 || _repairing[v] >= MaxSlots || _repairTicks[v] < 0
                    || _towedBy[v] < -1 || _towedBy[v] >= count || _claimTicks[v] < 0)
                {
                    throw new InvalidDataException($"véhicules : enregistrement {v} invalide");
                }
            }
        }

        private void StepCapture(int v, in VehiclePose pose, ReadOnlySpan<FVec2> troops, ReadOnlySpan<int> troopSides, Fix r2)
        {
            int claimant = -1;
            bool contested = _condition[v] != VehicleCondition.Abandoned || _burnTicks[v] > 0;
            for (int i = 0; i < troops.Length && !contested; i++)
            {
                int side = troopSides[i];
                var d = new FVec2(troops[i].X - pose.Position.X, troops[i].Y - pose.Position.Y);
                if (side < 0 || FVec2.Dot(d, d) > r2)
                {
                    continue;
                }
                contested = side == _side[v] || (claimant >= 0 && claimant != side);
                claimant = side;
            }
            if (contested || claimant < 0)
            {
                _claimSide[v] = -1;
                _claimTicks[v] = 0;
                return;
            }
            _claimTicks[v] = _claimSide[v] == claimant ? _claimTicks[v] + 1 : 1;
            _claimSide[v] = claimant;
            if (_claimTicks[v] >= _rules.CaptureTicks)
            {
                _side[v] = claimant;
                _claimSide[v] = -1;
                _claimTicks[v] = 0;
            }
        }

        private bool MustAbandon(int v, VehicleDefinition def)
        {
            if (_burnTicks[v] > 0)
            {
                return true;
            }
            int outOfAction = 0, active = 0;
            for (int s = 0; s < def.Crew.Count; s++)
            {
                CrewStatus status = _crew[(v * MaxSlots) + s];
                outOfAction += status == CrewStatus.Wounded || status == CrewStatus.Dead ? 1 : 0;
                active += status == CrewStatus.Active ? 1 : 0;
                if (status == CrewStatus.Dead && (def.Crew[s].Roles & _rules.AbandonKeyRoles) != 0)
                {
                    return true;
                }
            }
            return active == 0 || outOfAction >= _rules.AbandonOutOfAction;
        }

        private void Abandon(int v, VehicleDefinition def)
        {
            _condition[v] = VehicleCondition.Abandoned;
            for (int s = 0; s < def.Crew.Count; s++)
            {
                if (_crew[(v * MaxSlots) + s] == CrewStatus.Active)
                {
                    _crew[(v * MaxSlots) + s] = CrewStatus.BailedOut;
                }
            }
        }

        // Détruit : équipiers à bord tués, feu éteint, réparation et attelages rompus.
        private void Destroy(int v)
        {
            _condition[v] = VehicleCondition.Destroyed;
            _burnTicks[v] = 0;
            _repairing[v] = -1;
            _repairTicks[v] = 0;
            _towedBy[v] = -1;
            for (int s = 0; s < MaxSlots; s++)
            {
                CrewStatus status = _crew[(v * MaxSlots) + s];
                if (status == CrewStatus.Active || status == CrewStatus.Wounded)
                {
                    _crew[(v * MaxSlots) + s] = CrewStatus.Dead;
                }
            }
            for (int i = 0; i < Count; i++)
            {
                if (_towedBy[i] == v)
                {
                    _towedBy[i] = -1;
                }
            }
        }

        private bool IsTowing(int v)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_towedBy[i] == v)
                {
                    return true;
                }
            }
            return false;
        }

        private bool HasActive(int v, CrewRole role)
        {
            VehicleDefinition def = _vehicles[_type[v]];
            for (int s = 0; s < def.Crew.Count; s++)
            {
                if (_crew[(v * MaxSlots) + s] == CrewStatus.Active && (def.Crew[s].Roles & role) != 0)
                {
                    return true;
                }
            }
            return false;
        }

        private int ActiveCount(int v, VehicleDefinition def)
        {
            int n = 0;
            for (int s = 0; s < def.Crew.Count; s++)
            {
                n += _crew[(v * MaxSlots) + s] == CrewStatus.Active ? 1 : 0;
            }
            return n;
        }

        private VehicleDefinition Def(int vehicle) => _vehicles[_type[Check(vehicle)]];

        private int Slot(int vehicle, int index, int count)
        {
            if (index < 0 || index >= count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"attendu entre 0 et {count - 1}");
            }
            return (vehicle * MaxSlots) + index;
        }

        private int Check(int vehicle)
        {
            if (vehicle < 0 || vehicle >= Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, $"véhicule inconnu (0 à {Count - 1})");
            }
            return vehicle;
        }
    }
}
