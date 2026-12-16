using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Ciblage et tir (T-S4-03). Par soldat : arme (rang dans le registre, −1 sans arme), entraînement (0 à 100), mode de
    /// tir (<see cref="FireMode"/>, secteur), cible, visée restante, délai avant le coup suivant, munitions du chargeur,
    /// rechargement, compteurs de coups et de touches, dernier coup (tick, cible : traceurs de la vue).
    /// <para>
    /// Cible possible : soldat vivant non blessé d'un autre camp, repéré par notre camp (<see cref="Visibility.IsVisibleTo"/>),
    /// à une distance où l'arme a une chance de toucher, en ligne de vue (vérifiée au choix de la cible), filtrée par le
    /// mode. Score = <see cref="CombatRules.Threat"/> (cadence de son arme / distance, prime si elle vise notre escouade).
    /// Tous les <see cref="CombatRules.TargetUpdateTicks"/> ticks, le meilleur score est choisi ; la cible actuelle n'est
    /// quittée que pour un score <see cref="CombatRules.SwitchFactor"/> fois plus grand. Une nouvelle cible coûte
    /// <see cref="CombatRules.AimTicks"/> ticks de visée (état <see cref="SoldierState.Aiming"/>), puis le soldat tire à la
    /// cadence de son arme (état <see cref="SoldierState.Firing"/>) ; chargeur vide : rechargement (état
    /// <see cref="SoldierState.Reloading"/>).
    /// </para>
    /// <para>
    /// Un tick (<see cref="Step"/>) : tirs de chaque soldat par indice croissant (tirages sur le flux PCG32 <c>tir</c> : touche
    /// selon <see cref="CombatRules.HitChance"/>, couverture de la cible comprise (<see cref="Cover"/>), puis effet selon la létalité de l'arme), effets retenus par cible (le pire),
    /// puis appliqués : tué (mort), blessure grave (état <see cref="SoldierState.Wounded"/>, hors de combat), blessure légère
    /// (sans effet sans <see cref="Casualties"/>). Tous tirent donc sur l'état du début du tick. Aucune allocation par tick.
    /// Avec des règles de blessures (T-S4-06) : les effets passent par <see cref="Casualties"/> (saignement, soins, évacuation).
    /// </para>
    /// </summary>
    public sealed class FireControl
    {
        /// <summary>Type de la commande « mode de tir » : A = uid, B et C = point du secteur (brut), D = <see cref="FireMode"/>.</summary>
        public const int OrderType = 8;

        private const byte NoHit = 0, Light = 1, Severe = 2, Kill = 3;

        internal const byte LightEffect = Light, SevereEffect = Severe, KillEffect = Kill;

        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Visibility _visibility;
        private readonly DataRegistry<WeaponDefinition> _weapons;
        private readonly Pcg32 _rng;
        private readonly int[] _weapon;
        private readonly int[] _training;
        private readonly FireMode[] _mode;
        private readonly FVec2[] _sector;
        private readonly int[] _target;
        private readonly int[] _aim;
        private readonly Fix[] _cooldown;
        private readonly int[] _ammo;
        private readonly int[] _reload;
        private readonly int[] _deploy; // ticks de mise en batterie restants (T-S4-07)
        private readonly int[] _shots;
        private readonly int[] _hits;
        private readonly long[] _lastShotTick;
        private readonly int[] _lastShotTarget;
        private readonly byte[] _incoming; // effet le plus grave reçu pendant le tick (dérivé, remis à zéro)
        private readonly FVec2[] _lastImpact; // T-S4-08 : point d'impact du dernier coup (dérivé, ni hash ni snapshot)
        private readonly bool[] _lastHit;
        private DirectControl _direct;

        /// <param name="morale">Règles de suppression et de moral (T-S4-05) : crée <see cref="Morale"/> ; null : ni l'un ni l'autre.</param>
        /// <param name="orders">Ordres pour les replis du moral (<c>Retreat</c>) ; null : course directe.</param>
        /// <param name="wounds">Règles des blessures (T-S4-06) : crée <see cref="Casualties"/> ; null : blessure légère sans effet.</param>
        public FireControl(Soldiers soldiers, SoldierMovement movement, Visibility visibility, CombatRules rules,
            DataRegistry<WeaponDefinition> weapons, ulong seed, CoverPoints cover = null, MoraleRules morale = null,
            SoldierOrders orders = null, WoundRules wounds = null)
        {
            Morale = morale == null ? null : new Morale(soldiers, movement, visibility, morale, orders);
            Casualties = wounds == null ? null : new Casualties(soldiers, movement, visibility, wounds, Morale);
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
            Cover = cover;
            _rng = Pcg32.ForStream(seed, "tir");
            int capacity = soldiers.Capacity;
            _weapon = new int[capacity];
            _training = new int[capacity];
            _mode = new FireMode[capacity];
            _sector = new FVec2[capacity];
            _target = new int[capacity];
            _aim = new int[capacity];
            _cooldown = new Fix[capacity];
            _ammo = new int[capacity];
            _reload = new int[capacity];
            _deploy = new int[capacity];
            _shots = new int[capacity];
            _hits = new int[capacity];
            _lastShotTick = new long[capacity];
            _lastShotTarget = new int[capacity];
            _incoming = new byte[capacity];
            _lastImpact = new FVec2[capacity];
            _lastHit = new bool[capacity];
            Grenades = new Grenades(soldiers, weapons, _rng, Morale, Casualties);
            for (int i = 0; i < capacity; i++)
            {
                _weapon[i] = _target[i] = _lastShotTarget[i] = -1;
                _lastShotTick[i] = -1;
                _training[i] = rules.DefaultTraining;
                _mode[i] = rules.DefaultMode;
            }
        }

        public CombatRules Rules { get; }

        /// <summary>
        /// Contrôle direct (T-S6-01), ou null (aussi posé sur <see cref="Morale"/>). Soldat contrôlé : cible = ennemi possible
        /// (mode de tir ignoré) en ligne de vue le plus proche de l'axe de visée, dans le cône des règles, revue à chaque tick (une
        /// nouvelle cible coûte la visée habituelle) ; tir seulement gâchette tenue, rechargement sur demande, ni grenade
        /// automatique ni orientation vers la cible (le lacet du joueur).
        /// </summary>
        public DirectControl Direct
        {
            get => _direct;
            set
            {
                _direct = value;
                if (Morale != null)
                {
                    Morale.Direct = value;
                }
            }
        }

        /// <summary>Points de couverture (T-S4-04) : couverture de la cible face au tireur à chaque coup ; null : aucune.</summary>
        public CoverPoints Cover { get; }

        /// <summary>Ordres avancés (T-S6-06) : arc, embuscade, tir au sol, couverture en garnison ; null : aucun.</summary>
        public FireOrders Orders { get; set; }

        /// <summary>
        /// Suppression et moral (T-S4-05), ou null : pas au début du tick, avant les tirs ; chaque balle supprime les adversaires
        /// proches de son passage (sur la cible si elle touche, sinon à un écart latéral tiré sur le flux <c>tir</c>) ; un soldat
        /// qui panique ou dont l'escouade s'est rendue ne tire pas et n'est pas visé s'il s'est rendu ; pertes signalées avant
        /// d'être appliquées.
        /// </summary>
        public Morale Morale { get; }

        /// <summary>
        /// Blessures et soins (T-S4-06), ou null : pas au début du tick, après le moral ; un blessé léger tire moins juste, un blessé
        /// grave, stabilisé ou évacué ne tire pas et n'est pas visé, un médecin qui soigne ne tire pas.
        /// </summary>
        public Casualties Casualties { get; }

        /// <summary>Grenades à main (T-S4-07) : stock, jets en arc, explosions.</summary>
        public Grenades Grenades { get; }

        public int WeaponOf(int soldier) => _weapon[Check(soldier)];

        public int TrainingOf(int soldier) => _training[Check(soldier)];

        public FireMode ModeOf(int soldier) => _mode[Check(soldier)];

        /// <summary>Cible du soldat, ou −1.</summary>
        public int TargetOf(int soldier) => _target[Check(soldier)];

        public int AmmoOf(int soldier) => _ammo[Check(soldier)];

        /// <summary>Vrai si l'arme est en batterie (T-S4-07) : toujours, sauf une arme à mise en batterie qui a bougé depuis moins de son délai.</summary>
        public bool IsDeployed(int soldier) => _deploy[Check(soldier)] == 0;

        /// <summary>Temps de visée d'une nouvelle cible, en ticks : entraînement × <see cref="WeaponDefinition.AimFactor"/> de l'arme.</summary>
        public int AimTicksOf(int soldier)
        {
            int aim = Rules.AimTicks(_training[Check(soldier)]);
            return _weapon[soldier] < 0 ? aim : (int)(((Fix)aim * _weapons[_weapon[soldier]].AimFactor) + Fix.FromRatio(1, 2));
        }

        public int GrenadesOf(int soldier) => Grenades.CountOf(Check(soldier));

        /// <summary>Donne <paramref name="count"/> grenades du type <paramref name="weapon"/> (rang d'une arme de type grenade, −1 : aucune).</summary>
        public void SetGrenades(int soldier, int weapon, int count) => Grenades.Set(Check(soldier), weapon, count);

        /// <summary>
        /// Ordre de jet vers <paramref name="point"/> au tick <paramref name="tick"/> : refusé (faux) pour un soldat hors de combat ou qui
        /// ne peut pas tirer, sans grenade, avant la cadence, avec une grenade déjà en vol ou au-delà de la portée de jet.
        /// </summary>
        public bool Throw(int soldier, FVec2 point, long tick)
        {
            if (!CanAct(Check(soldier)) || !Grenades.CanThrow(soldier, point, automatic: false))
            {
                return false;
            }
            Grenades.Throw(soldier, point, tick, ThrowAccuracy(soldier));
            return true;
        }

        /// <summary>Coups tirés depuis le début de la bataille.</summary>
        public int ShotsOf(int soldier) => _shots[Check(soldier)];

        /// <summary>Coups au but depuis le début de la bataille.</summary>
        public int HitsOf(int soldier) => _hits[Check(soldier)];

        /// <summary>Tick du dernier coup tiré, ou −1.</summary>
        public long LastShotTickOf(int soldier) => _lastShotTick[Check(soldier)];

        /// <summary>Cible du dernier coup tiré, ou −1.</summary>
        public int LastShotTargetOf(int soldier) => _lastShotTarget[Check(soldier)];

        /// <summary>
        /// Point d'impact du dernier coup tiré (T-S4-08, pour la vue) : la cible si le coup a touché, sinon le passage de la balle
        /// (écart latéral de la suppression, aucun tirage de plus). État dérivé, ni hash ni snapshot : perdu au rechargement.
        /// </summary>
        public FVec2 LastImpactOf(int soldier) => _lastImpact[Check(soldier)];

        /// <summary>Vrai si le dernier coup tiré a touché (dérivé, comme <see cref="LastImpactOf"/>).</summary>
        public bool LastShotHitOf(int soldier) => _lastHit[Check(soldier)];

        /// <summary>
        /// Lecture de visée pour le réticule (T-S6-02), sans rien écrire ni allouer : P_touche du prochain coup sur la cible
        /// courante (même calcul que le tir), sinon contre un homme debout à découvert à <paramref name="fallbackDistanceM"/>.
        /// </summary>
        public DirectAim ReadDirectAim(int soldier, Fix fallbackDistanceM)
        {
            int i = Check(soldier);
            if (fallbackDistanceM < Fix.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(fallbackDistanceM), fallbackDistanceM, "distance de repli négative");
            }
            int target = _target[i] >= 0 && !_soldiers.IsDead(_target[i]) ? _target[i] : -1;
            FVec2 from = _soldiers.PositionOf(i);
            Fix distance = target < 0 ? fallbackDistanceM : (_soldiers.PositionOf(target) - from).Length;
            Fix p = _weapon[i] < 0 ? Fix.Zero : target < 0
                ? Rules.HitChance(_weapons[_weapon[i]], distance, _soldiers.PostureOf(i), _soldiers.VelocityOf(i) != FVec2.Zero,
                    _movement.GaitOf(i), CoverLevel.None, ShooterFactor(i, Posture.Standing))
                : ShotChance(i, target, _weapons[_weapon[i]], distance);
            return new DirectAim(target, distance, p, _aim[i], _reload[i], _ammo[i]);
        }

        /// <summary>
        /// Jauge de survol (T-S6-07), lecture seule sans allocation : P_touche d'un coup de <paramref name="shooter"/> sur
        /// <paramref name="target"/> (même calcul que le tir) ; 0 sans arme, hors de la courbe de précision, sans ligne de vue,
        /// sur un mort ou un soldat du même camp.
        /// </summary>
        public Fix PreviewHitChance(int shooter, int target)
        {
            int i = Check(shooter), j = Check(target);
            if (_weapon[i] < 0 || _soldiers.IsDead(i) || _soldiers.IsDead(j) || _visibility.SideOf(i) == _visibility.SideOf(j))
            {
                return Fix.Zero;
            }
            WeaponDefinition weapon = _weapons[_weapon[i]];
            Fix distance = (_soldiers.PositionOf(j) - _soldiers.PositionOf(i)).Length;
            return weapon.BaseHitChance(distance) <= Fix.Zero || !_visibility.HasLineOfSight(i, j) ? Fix.Zero : ShotChance(i, j, weapon, distance);
        }

        /// <summary>Arme (rang dans le registre, −1 : aucune) ; chargeur plein, rechargement et cible annulés.</summary>
        public void SetWeapon(int soldier, int weapon)
        {
            if (weapon < -1 || weapon >= _weapons.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(weapon), weapon, $"{_weapons.Count} armes");
            }
            _weapon[Check(soldier)] = weapon;
            _ammo[soldier] = weapon < 0 ? 0 : _weapons[weapon].Magazine;
            _reload[soldier] = 0;
            _cooldown[soldier] = Fix.Zero;
            _target[soldier] = -1;
            _deploy[soldier] = weapon < 0 ? 0 : _weapons[weapon].DeployTicks;
            _visibility.SetConcealment(soldier, weapon < 0 ? Fix.One : _weapons[weapon].Concealment);
        }

        public void SetTraining(int soldier, int training)
        {
            if ((uint)training > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(training), training, "entraînement de 0 à 100");
            }
            _training[Check(soldier)] = training;
        }

        /// <summary>Mode de tir ; <paramref name="sectorPoint"/> (point de la carte) ne sert qu'à <see cref="FireMode.CoverSector"/>.</summary>
        public void SetMode(int soldier, FireMode mode, FVec2 sectorPoint)
        {
            if ((byte)mode > (byte)FireMode.CoverSector)
            {
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "mode inconnu");
            }
            _mode[Check(soldier)] = mode;
            _sector[soldier] = mode == FireMode.CoverSector ? sectorPoint : FVec2.Zero;
        }

        /// <summary>Commande « mode de tir » horodatée.</summary>
        public static Command Order(long tick, int player, int sequence, int soldierUid, FireMode mode, FVec2 sectorPoint) =>
            new Command(tick, player, sequence, OrderType, soldierUid, sectorPoint.X.Raw, sectorPoint.Y.Raw, (long)mode);

        /// <summary>Applique une commande « mode de tir » ; une commande d'un autre type, invalide ou pour un mort est ignorée.</summary>
        public void Apply(in Command command)
        {
            if (command.Type != OrderType || command.A <= 0 || command.A > int.MaxValue || command.D < 0
                || command.D > (long)FireMode.CoverSector)
            {
                return;
            }
            int soldier = _soldiers.IndexOf((int)command.A);
            if (soldier >= 0 && !_soldiers.IsDead(soldier))
            {
                SetMode(soldier, (FireMode)command.D, new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C)));
            }
        }

        /// <summary>Un tick : cibles (si <paramref name="tick"/> est multiple du pas), visée, tirs, puis effets des coups.</summary>
        public void Step(long tick)
        {
            int n = _soldiers.Count;
            bool choose = tick % Rules.TargetUpdateTicks == 0;
            Morale?.Step(tick);
            Casualties?.Step(tick);
            Grenades.Step(tick, _incoming);
            for (int i = 0; i < n; i++)
            {
                SoldierState state = _soldiers.StateOf(i);
                if (state == SoldierState.Dead || state == SoldierState.Wounded || _weapon[i] < 0)
                {
                    _target[i] = -1;
                    continue;
                }
                if ((Morale != null && !Morale.CanFire(i)) || (Casualties != null && !Casualties.CanFire(i)))
                {
                    _target[i] = -1;
                    SetState(i, state, -1);
                    continue;
                }
                WeaponDefinition weapon = _weapons[_weapon[i]];
                if (_reload[i] > 0 && --_reload[i] == 0)
                {
                    _ammo[i] = weapon.Magazine;
                }
                bool moving = _soldiers.VelocityOf(i) != FVec2.Zero;
                if (moving)
                {
                    _deploy[i] = weapon.DeployTicks; // bouger replie l'arme
                }
                bool direct = _direct != null && _direct.IsControlled(i);
                if (direct && (_direct.ButtonsOf(i) & DirectButtons.Reload) != 0 && _reload[i] == 0 && _ammo[i] < weapon.Magazine)
                {
                    _reload[i] = ReloadTicks(weapon);
                }
                FVec2 groundPoint = FVec2.Zero;
                bool ground = !direct && Orders != null && Orders.GroundPointOf(i, out groundPoint)
                    && (groundPoint - _soldiers.PositionOf(i)).Length <= weapon.AccuracyRange(weapon.AccuracyPointCount - 1);
                if (ground)
                {
                    _target[i] = -1; // tir au sol (T-S6-06) : ni cible ni visée
                    _aim[i] = 0;
                }
                bool acquired = direct ? DirectTarget(i, weapon) : !ground && UpdateTarget(i, weapon, choose);
                int target = _target[i];
                if (target >= 0 && !acquired && _aim[i] > 0)
                {
                    _aim[i]--;
                }
                bool throwing = !direct && target >= 0 && _aim[i] == 0 && Grenades.CanThrow(i, _soldiers.PositionOf(target), automatic: true);
                bool ready = !throwing && (target >= 0 || ground) && _aim[i] == 0 && _reload[i] == 0 && _deploy[i] == 0
                    && (!direct || (_direct.ButtonsOf(i) & DirectButtons.Fire) != 0);
                if (throwing)
                {
                    Grenades.Throw(i, _soldiers.PositionOf(target), tick, ThrowAccuracy(i));
                }
                else if (ready)
                {
                    Fire(i, target, weapon, tick, groundPoint);
                }
                if (!moving && _deploy[i] > 0)
                {
                    _deploy[i]--;
                }
                // Délai fractionnaire reporté d'un coup à l'autre tant que le soldat tire ; remis à zéro sinon.
                _cooldown[i] -= Fix.One;
                if (!ready && _cooldown[i] < Fix.Zero)
                {
                    _cooldown[i] = Fix.Zero;
                }
                SetState(i, state, ground ? i : target);
            }
            for (int i = 0; Morale != null && i < n; i++)
            {
                if (_incoming[i] == Kill)
                {
                    Morale.OnKilled(i, tick);
                }
                else if (_incoming[i] != NoHit)
                {
                    Morale.OnWounded(i, tick);
                }
            }
            for (int i = 0; i < n; i++)
            {
                byte effect = _incoming[i];
                _incoming[i] = NoHit;
                if (effect == Kill)
                {
                    _soldiers.ApplyDamage(i, _soldiers.HitPointsOf(i));
                    _target[i] = -1;
                }
                else if (effect == Severe && !_soldiers.IsDead(i))
                {
                    if (Casualties != null)
                    {
                        Casualties.Inflict(i, WoundStatus.Severe);
                    }
                    else
                    {
                        _soldiers.SetState(i, SoldierState.Wounded);
                    }
                    _target[i] = -1;
                }
                else if (effect == Light && Casualties != null && !_soldiers.IsDead(i))
                {
                    Casualties.Inflict(i, WoundStatus.Light);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            Pcg32State rng = _rng.Save();
            hasher.Write(rng.State);
            hasher.Write(rng.Increment);
            int n = _soldiers.Count;
            hasher.Write(n);
            for (int i = 0; i < n; i++)
            {
                hasher.Write(_weapon[i]);
                hasher.Write(_training[i]);
                hasher.Write((byte)_mode[i]);
                hasher.Write(_sector[i].X);
                hasher.Write(_sector[i].Y);
                hasher.Write(_target[i]);
                hasher.Write(_aim[i]);
                hasher.Write(_cooldown[i]);
                hasher.Write(_ammo[i]);
                hasher.Write(_reload[i]);
                hasher.Write(_deploy[i]);
                hasher.Write(_shots[i]);
                hasher.Write(_hits[i]);
                hasher.Write(_lastShotTick[i]);
                hasher.Write(_lastShotTarget[i]);
            }
            Grenades.WriteHash(hasher);
            Morale?.WriteHash(hasher);
            Casualties?.WriteHash(hasher);
        }

        public void Save(SnapshotWriter writer)
        {
            writer.WritePcg32(_rng.Save());
            int n = _soldiers.Count;
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteInt32(_weapon[i]);
                writer.WriteInt32(_training[i]);
                writer.WriteByte((byte)_mode[i]);
                writer.WriteFix(_sector[i].X);
                writer.WriteFix(_sector[i].Y);
                writer.WriteInt32(_target[i]);
                writer.WriteInt32(_aim[i]);
                writer.WriteFix(_cooldown[i]);
                writer.WriteInt32(_ammo[i]);
                writer.WriteInt32(_reload[i]);
                writer.WriteInt32(_deploy[i]);
                writer.WriteInt32(_shots[i]);
                writer.WriteInt32(_hits[i]);
                writer.WriteInt64(_lastShotTick[i]);
                writer.WriteInt32(_lastShotTarget[i]);
            }
            Grenades.Save(writer);
            writer.WriteBool(Morale != null);
            Morale?.Save(writer);
            writer.WriteBool(Casualties != null);
            Casualties?.Save(writer);
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            _rng.Restore(reader.ReadPcg32());
            int n = reader.ReadCount(4);
            if (n != _soldiers.Count)
            {
                throw new InvalidDataException($"tir : {n} soldats, {_soldiers.Count} attendus");
            }
            for (int i = 0; i < n; i++)
            {
                _weapon[i] = reader.ReadInt32();
                _training[i] = reader.ReadInt32();
                _mode[i] = (FireMode)reader.ReadByte();
                _sector[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _target[i] = reader.ReadInt32();
                _aim[i] = reader.ReadInt32();
                _cooldown[i] = reader.ReadFix();
                _ammo[i] = reader.ReadInt32();
                _reload[i] = reader.ReadInt32();
                _deploy[i] = reader.ReadInt32();
                _shots[i] = reader.ReadInt32();
                _hits[i] = reader.ReadInt32();
                _lastShotTick[i] = reader.ReadInt64();
                _lastShotTarget[i] = reader.ReadInt32();
                if (_weapon[i] < -1 || _weapon[i] >= _weapons.Count || (uint)_training[i] > 100
                    || (byte)_mode[i] > (byte)FireMode.CoverSector || _target[i] < -1 || _target[i] >= n || _aim[i] < 0
                    || _cooldown[i] <= -Fix.One || _ammo[i] < 0 || _reload[i] < 0 || _deploy[i] < 0 || _shots[i] < 0 || _hits[i] < 0
                    || _hits[i] > _shots[i] || _lastShotTarget[i] < -1 || _lastShotTarget[i] >= n)
                {
                    throw new InvalidDataException($"tir : enregistrement {i} invalide");
                }
            }
            Grenades.Load(reader);
            if (reader.ReadBool() != (Morale != null))
            {
                throw new InvalidDataException("tir : moral présent d'un seul côté du snapshot");
            }
            Morale?.Load(reader);
            if (reader.ReadBool() != (Casualties != null))
            {
                throw new InvalidDataException("tir : blessures présentes d'un seul côté du snapshot");
            }
            Casualties?.Load(reader);
        }

        /// <summary>Garde, change ou perd la cible ; vrai si une nouvelle cible vient d'être prise (visée qui commence).</summary>
        private bool UpdateTarget(int i, WeaponDefinition weapon, bool choose)
        {
            int current = _target[i];
            if (_mode[i] == FireMode.HoldFire)
            {
                _target[i] = -1;
                return false;
            }
            Fix currentScore = Fix.Zero;
            bool valid = current >= 0 && Candidate(i, current, weapon, out currentScore) && (!choose || _visibility.HasLineOfSight(i, current));
            if (!choose)
            {
                if (!valid)
                {
                    _target[i] = -1;
                }
                return false;
            }
            int best = -1;
            Fix bestScore = Fix.Zero;
            int n = _soldiers.Count;
            for (int j = 0; j < n; j++)
            {
                if (j != current && Candidate(i, j, weapon, out Fix score) && (best < 0 || score > bestScore)
                    && _visibility.HasLineOfSight(i, j))
                {
                    best = j;
                    bestScore = score;
                }
            }
            if (valid && (best < 0 || bestScore < currentScore * Rules.SwitchFactor))
            {
                return false;
            }
            _target[i] = best;
            if (best < 0)
            {
                return false;
            }
            _aim[i] = AimTicksOf(i);
            return true;
        }

        /// <summary>Vrai si <paramref name="j"/> est une cible possible de <paramref name="i"/> (hors ligne de vue) ; rend son score.</summary>
        private bool Candidate(int i, int j, WeaponDefinition weapon, out Fix score, bool ignoreMode = false)
        {
            score = Fix.Zero;
            SoldierState state = _soldiers.StateOf(j);
            if (state == SoldierState.Dead || state == SoldierState.Wounded || _visibility.SideOf(j) == _visibility.SideOf(i)
                || !_visibility.IsVisibleTo(_visibility.SideOf(i), j) || (Morale != null && Morale.HasSurrendered(j))
                || (Casualties != null && Casualties.IsOutOfCombat(j)))
            {
                return false;
            }
            FVec2 to = _soldiers.PositionOf(j) - _soldiers.PositionOf(i);
            Fix distance = to.Length;
            if (weapon.BaseHitChance(distance) <= Fix.Zero)
            {
                return false;
            }
            int aimedAt = _target[j];
            bool firingAtUs = aimedAt >= 0 && _soldiers.SquadOf(aimedAt) == _soldiers.SquadOf(i)
                && _visibility.SideOf(aimedAt) == _visibility.SideOf(i);
            if (!ignoreMode && _mode[i] == FireMode.ReturnFire && !firingAtUs)
            {
                return false;
            }
            if (!ignoreMode && Orders != null && !Orders.Allows(i, to, distance))
            {
                return false;
            }
            if (!ignoreMode && _mode[i] == FireMode.CoverSector)
            {
                FVec2 direction = _sector[i] - _soldiers.PositionOf(i);
                if (FVec2.Dot(direction, to) < Rules.SectorCos * direction.Length * distance)
                {
                    return false;
                }
            }
            Fix firepower = _weapon[j] < 0 ? Rules.UnarmedFirepower : (Fix)_weapons[_weapon[j]].RateRpm;
            score = Rules.Threat(firepower, distance, firingAtUs);
            return true;
        }

        /// <summary>
        /// Tire les coups dus ce tick (cadence, munitions) ; chaque coup tire « touche » puis l'effet. Arme qui balaie
        /// (<see cref="WeaponDefinition.SweepRadius"/>) : chaque coup vise un ennemi tiré au hasard (flux <c>tir</c>) parmi les
        /// cibles possibles à moins du rayon de la cible, la cible comprise ; un seul candidat : aucun tirage.
        /// </summary>
        private void Fire(int i, int target, WeaponDefinition weapon, long tick, FVec2 groundPoint)
        {
            Fix interval = (Fix)(SoldierMovement.TicksPerSecond * 60) / (Fix)weapon.RateRpm;
            FVec2 from = _soldiers.PositionOf(i);
            FVec2 to = target >= 0 ? _soldiers.PositionOf(target) : groundPoint; // sans cible : tir au sol, P = 0 (T-S6-06)
            bool moving = _soldiers.VelocityOf(i) != FVec2.Zero;
            int victim = -2;
            Fix p = Fix.Zero;
            FVec2 at = FVec2.Zero, side = FVec2.Zero;
            while (_cooldown[i] <= Fix.Zero && _ammo[i] > 0)
            {
                _cooldown[i] += interval;
                _ammo[i]--;
                _shots[i]++;
                _lastShotTick[i] = tick;
                _lastShotTarget[i] = target;
                int aimed = target >= 0 && weapon.SweepRadius > Fix.Zero ? SweepVictim(i, target, weapon) : target;
                if (aimed != victim)
                {
                    victim = aimed;
                    at = victim >= 0 ? _soldiers.PositionOf(victim) : to;
                    Fix distance = (at - from).Length;
                    p = victim >= 0 ? ShotChance(i, victim, weapon, distance) : Fix.Zero;
                    side = distance > Fix.Zero ? new FVec2(from.Y - at.Y, at.X - from.X) / distance : FVec2.Zero; // unitaire, à gauche
                }
                bool hit = _rng.NextFix() < p;
                if (hit)
                {
                    _hits[i]++;
                    Fix roll = _rng.NextFix();
                    byte effect = roll < weapon.Kill ? Kill : roll < weapon.Kill + weapon.Severe ? Severe : Light;
                    _incoming[victim] = Math.Max(_incoming[victim], effect);
                }
                if (Morale != null)
                {
                    Fix lateral = hit ? Fix.Zero : ((_rng.NextFix() * (Fix)2) - Fix.One) * Morale.Rules.MissSpread;
                    Morale.NearMiss(i, at + (side * lateral), weapon.Suppression, tick);
                    _lastImpact[i] = at + (side * lateral);
                }
                else
                {
                    _lastImpact[i] = at; // sans moral, aucun écart tiré : impact dessiné sur la cible
                }
                _lastHit[i] = hit;
            }
            if (_ammo[i] == 0)
            {
                _reload[i] = ReloadTicks(weapon);
            }
            if (!moving && to != from && (_direct == null || !_direct.IsControlled(i)))
            {
                Fix angle = FixMath.Atan2(to.Y - from.Y, to.X - from.X);
                _soldiers.SetFacing(i, angle < Fix.Zero ? angle + Fix.TwoPi : angle >= Fix.TwoPi ? Fix.Zero : angle);
            }
        }

        /// <summary>P_touche de <paramref name="i"/> sur <paramref name="victim"/> : tir (<see cref="Fire"/>) et réticule (<see cref="ReadDirectAim"/>).</summary>
        private Fix ShotChance(int i, int victim, WeaponDefinition weapon, Fix distance)
        {
            FVec2 from = _soldiers.PositionOf(i), at = _soldiers.PositionOf(victim);
            CoverLevel cover = Cover == null ? CoverLevel.None : Cover.ProtectionAt(at, from);
            cover = Orders == null ? cover : Orders.CoverOf(victim, cover); // garnison (T-S6-06)
            return Rules.HitChance(weapon, distance, _soldiers.PostureOf(i), _soldiers.VelocityOf(i) != FVec2.Zero, _movement.GaitOf(i),
                cover, ShooterFactor(i, _soldiers.PostureOf(victim)));
        }

        // Ordre des produits du tir de T-S4-06 gardé (le point fixe n'est pas associatif au bit près : replays et golden inchangés).
        private Fix ShooterFactor(int i, Posture target) =>
            Rules.TargetPostureFactor(target) * (Morale == null ? Fix.One : Morale.AccuracyFactor(i))
            * (Casualties == null ? Fix.One : Casualties.AccuracyFactor(i));

        private static int ReloadTicks(WeaponDefinition weapon) =>
            Math.Max(1, (int)(weapon.ReloadSeconds * (Fix)SoldierMovement.TicksPerSecond));

        /// <summary>
        /// Cible du soldat contrôlé (T-S6-01) : ennemi possible en ligne de vue, dans le cône de visée, de plus petit écart à l'axe
        /// (égalité : plus petit indice). Vrai si une nouvelle cible vient d'être prise (visée qui commence).
        /// </summary>
        private bool DirectTarget(int i, WeaponDefinition weapon)
        {
            Fix yaw = _direct.YawOf(i);
            var axis = new FVec2(FixMath.Cos(yaw), FixMath.Sin(yaw));
            FVec2 from = _soldiers.PositionOf(i);
            Fix cone = _direct.Rules.AimConeCos;
            int best = -1;
            Fix bestCos = Fix.Zero;
            for (int j = 0; j < _soldiers.Count; j++)
            {
                FVec2 to = _soldiers.PositionOf(j) - from;
                if (j == i || to == FVec2.Zero)
                {
                    continue;
                }
                Fix cos = FVec2.Dot(axis, to) / to.Length;
                if (cos >= cone && (best < 0 || cos > bestCos) && Candidate(i, j, weapon, out _, ignoreMode: true)
                    && _visibility.HasLineOfSight(i, j))
                {
                    best = j;
                    bestCos = cos;
                }
            }
            if (best == _target[i])
            {
                return false;
            }
            _target[i] = best;
            if (best < 0)
            {
                return false;
            }
            _aim[i] = AimTicksOf(i);
            return true;
        }

        /// <summary>Ennemi visé par un coup de balayage : tiré au hasard parmi les cibles possibles proches de la cible.</summary>
        private int SweepVictim(int i, int target, WeaponDefinition weapon)
        {
            FVec2 center = _soldiers.PositionOf(target);
            Fix radiusSquared = weapon.SweepRadius * weapon.SweepRadius;
            int n = _soldiers.Count, count = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                int pick = pass == 0 ? -1 : (int)_rng.NextUInt((uint)count);
                for (int j = 0; j < n; j++)
                {
                    if (j != target && (!Candidate(i, j, weapon, out _) || FVec2.DistanceSquared(_soldiers.PositionOf(j), center) > radiusSquared))
                    {
                        continue;
                    }
                    if (pass == 1 && pick-- == 0)
                    {
                        return j;
                    }
                    count += pass == 0 ? 1 : 0;
                }
                if (count <= 1)
                {
                    return target;
                }
            }
            return target;
        }

        /// <summary>État affiché : rechargement, visée ou tir selon la cible ; sinon retour à inactif ou en marche.</summary>
        private void SetState(int i, SoldierState state, int target)
        {
            SoldierState next = _reload[i] > 0 ? SoldierState.Reloading
                : target >= 0 ? (_aim[i] > 0 || _deploy[i] > 0 ? SoldierState.Aiming : SoldierState.Firing)
                : state == SoldierState.Aiming || state == SoldierState.Firing || state == SoldierState.Reloading
                    ? (_soldiers.VelocityOf(i) != FVec2.Zero ? SoldierState.Moving : SoldierState.Idle) : state;
            if (next != state)
            {
                _soldiers.SetState(i, next);
            }
        }

        /// <summary>Vrai si le soldat peut agir : vivant, ni blessé grave, ni en panique, rendu, ni occupé à soigner.</summary>
        private bool CanAct(int i)
        {
            SoldierState state = _soldiers.StateOf(i);
            return state != SoldierState.Dead && state != SoldierState.Wounded && (Morale == null || Morale.CanFire(i))
                && (Casualties == null || Casualties.CanFire(i));
        }

        /// <summary>Précision du lanceur de grenade : suppression, vétérance et blessure légère (ni posture ni couverture : jet en arc).</summary>
        private Fix ThrowAccuracy(int i) =>
            (Morale == null ? Fix.One : Morale.AccuracyFactor(i)) * (Casualties == null ? Fix.One : Casualties.AccuracyFactor(i));

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }
    }
}
