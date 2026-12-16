using System;
using System.IO;
using Core.Math;
using Core.Data;
using Core.Sim;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Navigation;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Simulation tactique de l'infanterie (T-S3-07 partie a, démo jouable) : soldats (<see cref="Units.Soldiers"/>) et
    /// mouvement (<see cref="SoldierMovement"/>) sur une carte, pilotés par des commandes (<see cref="InfantryCommands"/>)
    /// via <see cref="SimRunner"/>. Ordre d'un tick : commandes du tick dans l'ordre de la file (déjà triées), puis un pas
    /// de mouvement. Une commande inconnue, pour un soldat absent ou mort, ou vers une destination hors de la carte est
    /// ignorée (jamais d'exception en cours de partie).
    /// Avec des règles de navigation (T-S3-03) : les ordres passent par <see cref="Navigator"/> (chemins autour des
    /// obstacles), et les ordres <c>Move</c> d'un même joueur, d'une même allure, au même tick forment un groupe (champ de
    /// flux au-delà du seuil). Ordre d'un tick : commandes, <see cref="Navigator.Step"/>, pas de mouvement. Sans elles,
    /// ligne droite (T-S3-02).
    /// Avec des règles de formation (T-S3-04) : les commandes « formation » (<see cref="SquadFormations.Order"/>) passent
    /// avant les ordres de mouvement du tick ; l'ordre d'un membre d'une escouade formée va à son chef ; puis
    /// <see cref="SquadFormations.Step"/> entre la navigation et le mouvement.
    /// Avec des règles d'ordres (T-S3-05) : chaque commande passe d'abord par <see cref="SoldierOrders.Accept"/> (file,
    /// Maj, Hold, Face, Garrison, Retreat, Follow) ; seuls les déplacements immédiats qu'elle rend sont regroupés ; puis
    /// <see cref="SoldierOrders.Step"/> avant la navigation.
    /// Avec des règles de visibilité (T-S4-02) : <see cref="Vision.Visibility.Step"/> après le mouvement (jauges de repérage,
    /// brouillard), pour <see cref="SideCount"/> camps.
    /// Avec des règles de combat (T-S4-03, visibilité requise) : les commandes « mode de tir » (<see cref="FireControl.Apply"/>)
    /// passent en premier ; <see cref="FireControl.Step"/> (cibles, visée, tirs, effets) après la visibilité. Points de couverture
    /// optionnels (T-S4-04, <see cref="FireControl.Cover"/>) : fixés à la construction, hors snapshot (l'appelant les repose à
    /// l'identique), leur état (niveaux après destruction) dans le hash.
    /// Avec des règles de moral (T-S4-05, combat requis) : <see cref="FireControl.Morale"/> (suppression, moral, replis par
    /// <see cref="SoldierOrders"/> s'il y en a) ; un ordre refusé par le moral (<see cref="Combat.Morale.Refuses"/>) est ignoré.
    /// Avec des règles de blessures (T-S4-06, combat requis) : <see cref="FireControl.Casualties"/> (saignement, soins, évacuation).
    /// Avec des règles d'ordres avancés (T-S6-06, combat requis) : <see cref="FireControl.Orders"/> ; commandes 12 à 15 avec le mode de
    /// tir, <see cref="FireOrders.Step"/> entre la visibilité et les tirs.
    /// </summary>
    public sealed class InfantrySimulation : ISimulation
    {
        /// <summary>Version du snapshot de cette simulation (distincte de <see cref="SnapshotWriter.FormatVersion"/>).</summary>
        public const int SnapshotVersion = 12;

        /// <summary>Camps de la visibilité : deux adversaires (structure, pas une valeur de jeu).</summary>
        public const int SideCount = 2;

        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly byte[] _woods;
        private readonly MovementRules _rules;
        private readonly StateHasher _hasher = new StateHasher();
        private readonly NavigationRules _navigationRules;
        private readonly NavGrid _grid;
        private readonly ClusterGraph _graph;
        private readonly int[] _groupSoldiers;
        private readonly FVec2[] _groupGoals;
        private readonly bool[] _grouped;
        private readonly FormationRules _formationRules;
        private readonly OrderRules _orderRules;
        private readonly int[] _houses;
        private readonly VisibilityRules _visibilityRules;
        private readonly CombatRules _combatRules;
        private readonly DataRegistry<WeaponDefinition> _weapons;
        private readonly CoverPoints _cover;
        private readonly MoraleRules _moraleRules;
        private readonly WoundRules _woundRules;
        private readonly DirectControlRules _directRules;
        private readonly FireOrderRules _fireOrderRules;
        private readonly ulong _seed;
        private PathFinder _preview; // aperçu du trajet (T-S3-06) : hors état, ni hash ni snapshot

        /// <param name="houses">Maisons pour <c>Garrison</c> (rectangles x, y, largeur, hauteur, comme
        /// <c>GeneratedMap.Houses</c>), lues seulement avec des règles d'ordres.</param>
        public InfantrySimulation(TacticalMap map, DerivedLayers layers, ReadOnlySpan<byte> denseWoods, MovementRules rules,
            int capacity, NavigationRules navigation = null, FormationRules formations = null, OrderRules orders = null,
            ReadOnlySpan<int> houses = default, VisibilityRules visibility = null, CombatRules combat = null,
            DataRegistry<WeaponDefinition> weapons = null, ulong seed = 0, CoverPoints cover = null, MoraleRules morale = null,
            WoundRules wounds = null, DirectControlRules directControl = null, FireOrderRules fireOrders = null)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _woods = denseWoods.ToArray();
            Soldiers = new Soldiers(capacity);
            Movement = new SoldierMovement(Soldiers, map, layers, _woods, rules);
            _navigationRules = navigation;
            if (navigation != null)
            {
                _grid = new NavGrid(map, layers, _woods, rules);
                _graph = new ClusterGraph(_grid, navigation.ClusterSize);
                Navigation = new Navigator(Soldiers, Movement, _grid, _graph, navigation);
                _groupSoldiers = new int[capacity];
                _groupGoals = new FVec2[capacity];
            }
            _grouped = new bool[256];
            _formationRules = formations;
            if (formations != null)
            {
                Formations = new SquadFormations(Soldiers, Movement, Navigation, formations);
            }
            _orderRules = orders;
            _houses = houses.ToArray();
            if (orders != null)
            {
                Orders = new SoldierOrders(Soldiers, Movement, Navigation, Formations, orders, map, _houses);
            }
            _visibilityRules = visibility;
            if (visibility != null)
            {
                Visibility = new Visibility(Soldiers, map, layers, visibility, SideCount);
            }
            _combatRules = combat;
            _weapons = weapons;
            _cover = cover;
            _moraleRules = morale;
            if (morale != null && combat == null)
            {
                throw new ArgumentException("le moral exige des règles de combat", nameof(morale));
            }
            _woundRules = wounds;
            if (wounds != null && combat == null)
            {
                throw new ArgumentException("les blessures exigent des règles de combat", nameof(wounds));
            }
            _seed = seed;
            if (combat != null)
            {
                if (visibility == null || weapons == null)
                {
                    throw new ArgumentException("le combat exige des règles de visibilité et des armes", nameof(combat));
                }
                Fire = new FireControl(Soldiers, Movement, Visibility, combat, weapons, seed, cover, morale, Orders, wounds);
            }
            _fireOrderRules = fireOrders;
            if (fireOrders != null)
            {
                if (Fire == null)
                {
                    throw new ArgumentException("les ordres avancés exigent des règles de combat", nameof(fireOrders));
                }
                Fire.Orders = new FireOrders(Soldiers, Visibility, fireOrders, combat, Orders, cover);
            }
            _directRules = directControl;
            if (directControl != null)
            {
                Direct = new DirectControl(Soldiers, directControl);
                if (Fire != null)
                {
                    Fire.Direct = Direct;
                }
            }
        }

        /// <summary>Contrôle direct des soldats par les joueurs (T-S6-01), ou null sans ses règles.</summary>
        public DirectControl Direct { get; private set; }

        public Soldiers Soldiers { get; private set; }

        public SoldierMovement Movement { get; private set; }

        /// <summary>Navigation (T-S3-03), ou null sans règles de navigation.</summary>
        public Navigator Navigation { get; private set; }

        /// <summary>Formations d'escouade (T-S3-04), ou null sans règles de formation.</summary>
        public SquadFormations Formations { get; private set; }

        /// <summary>Ordres et file d'ordres (T-S3-05), ou null sans règles d'ordres.</summary>
        public SoldierOrders Orders { get; private set; }

        /// <summary>Visibilité et brouillard (T-S4-02), ou null sans règles de visibilité.</summary>
        public Visibility Visibility { get; private set; }

        /// <summary>Ciblage et tir (T-S4-03), ou null sans règles de combat.</summary>
        public FireControl Fire { get; private set; }

        public long CurrentTick { get; private set; }

        /// <summary>
        /// Aperçu du trajet (T-S3-06) : chemin de <paramref name="start"/> à <paramref name="goal"/>, calculé par un
        /// <see cref="PathFinder"/> à part sur la grille de la simulation. Lecture seule : ni état, ni hash, ni snapshot
        /// touchés. Au plus <paramref name="workBudget"/> unités de travail ; copie les points de passage qui tiennent dans
        /// <paramref name="waypoints"/> et rend leur nombre total, ou −1 (sans navigation, but inaccessible, budget épuisé).
        /// </summary>
        public int PreviewPath(FVec2 start, FVec2 goal, int workBudget, Span<FVec2> waypoints)
        {
            if (_graph == null)
            {
                return -1;
            }
            _preview ??= new PathFinder(_grid, _graph);
            _preview.Begin(start, goal);
            _preview.Advance(workBudget);
            if (_preview.Status != SearchStatus.Found)
            {
                return -1;
            }
            int count = _preview.WaypointCount;
            for (int k = 0; k < count && k < waypoints.Length; k++)
            {
                waypoints[k] = _preview.Waypoint(k);
            }
            return count;
        }

        /// <summary>Vrai si un soldat peut se tenir dans la cellule (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public bool IsPassableCell(int x, int y) =>
            x >= 0 && y >= 0 && x < _map.Width && y < _map.Height
            && Movement.IsPassable(new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2)));

        public void Tick(ReadOnlySpan<Command> commands)
        {
            if (Direct != null)
            {
                Direct.ReleaseDead();
                for (int c = 0; c < commands.Length; c++)
                {
                    int released = Direct.Apply(commands[c]);
                    if (released >= 0)
                    {
                        Movement.ClearDirect(released);
                        Orders?.Resume(released);
                    }
                }
                Direct.Push(Movement);
            }
            for (int c = 0; Fire != null && c < commands.Length; c++)
            {
                Fire.Apply(commands[c]);
                Fire.Orders?.Apply(commands[c]);
                TakeCover(commands[c]);
            }
            for (int c = 0; c < commands.Length; c++)
            {
                ApplyFormation(commands[c]);
            }
            // Commandes déjà traitées (ordres autres qu'un déplacement immédiat) : sautées par le regroupement.
            Span<bool> done = commands.Length <= _grouped.Length ? _grouped.AsSpan(0, commands.Length) : new bool[commands.Length];
            for (int c = 0; c < commands.Length; c++)
            {
                done[c] = (Fire?.Morale != null && Fire.Morale.Refuses(commands[c])) || (Orders != null && !Orders.Accept(commands[c]));
            }
            if (Navigation == null)
            {
                for (int c = 0; c < commands.Length; c++)
                {
                    if (!done[c])
                    {
                        Apply(commands[c]);
                    }
                }
                Orders?.Step();
            }
            else
            {
                ApplyGroups(commands, done);
                Orders?.Step();
                Navigation.Step();
            }
            Formations?.Step();
            Movement.Step();
            Visibility?.Step(CurrentTick);
            Fire?.Orders?.Step();
            Fire?.Step(CurrentTick);
            CurrentTick++;
        }

        public ulong Hash()
        {
            _hasher.Reset(0);
            _hasher.Write(CurrentTick);
            Soldiers.WriteHash(_hasher);
            Movement.WriteHash(_hasher);
            Navigation?.WriteHash(_hasher);
            Formations?.WriteHash(_hasher);
            Orders?.WriteHash(_hasher);
            Visibility?.WriteHash(_hasher);
            Fire?.WriteHash(_hasher);
            Fire?.Orders?.WriteHash(_hasher); // aucun ordre avancé : rien d'écrit (T-S6-06)
            _cover?.WriteHash(_hasher);
            Direct?.WriteHash(_hasher); // rien de contrôlé : rien d'écrit (hash des parties sans contrôle inchangé)
            return _hasher.Digest();
        }

        public void Save(Stream output)
        {
            var writer = new SnapshotWriter(output, SnapshotVersion);
            writer.WriteInt64(CurrentTick);
            Soldiers.Save(writer);
            Movement.Save(writer);
            writer.WriteBool(Navigation != null);
            Navigation?.Save(writer);
            writer.WriteBool(Formations != null);
            Formations?.Save(writer);
            writer.WriteBool(Orders != null);
            Orders?.Save(writer);
            writer.WriteBool(Visibility != null);
            Visibility?.Save(writer);
            writer.WriteBool(Fire != null);
            Fire?.Save(writer);
            writer.WriteBool(Direct != null);
            Direct?.Save(writer);
            writer.WriteBool(Fire?.Orders != null);
            Fire?.Orders?.Save(writer);
            writer.Complete();
        }

        public void Load(Stream input)
        {
            var reader = new SnapshotReader(input);
            if (reader.Version != SnapshotVersion)
            {
                throw new InvalidDataException($"infanterie : snapshot version {reader.Version}, {SnapshotVersion} attendue");
            }
            long tick = reader.ReadInt64();
            if (tick < 0)
            {
                throw new InvalidDataException($"infanterie : tick {tick} négatif");
            }
            Soldiers soldiers = Soldiers.Load(reader);
            var movement = new SoldierMovement(soldiers, _map, _layers, _woods, _rules);
            movement.Load(reader);
            if (reader.ReadBool() != (Navigation != null))
            {
                throw new InvalidDataException("infanterie : navigation présente d'un seul côté du snapshot");
            }
            Navigator navigator = null;
            if (Navigation != null)
            {
                navigator = new Navigator(soldiers, movement, _grid, _graph, _navigationRules);
                navigator.Load(reader);
            }
            if (reader.ReadBool() != (Formations != null))
            {
                throw new InvalidDataException("infanterie : formations présentes d'un seul côté du snapshot");
            }
            SquadFormations formations = null;
            if (Formations != null)
            {
                formations = new SquadFormations(soldiers, movement, navigator, _formationRules);
                formations.Load(reader);
            }
            if (reader.ReadBool() != (Orders != null))
            {
                throw new InvalidDataException("infanterie : ordres présents d'un seul côté du snapshot");
            }
            SoldierOrders orders = null;
            if (Orders != null)
            {
                orders = new SoldierOrders(soldiers, movement, navigator, formations, _orderRules, _map, _houses);
                orders.Load(reader);
            }
            if (reader.ReadBool() != (Visibility != null))
            {
                throw new InvalidDataException("infanterie : visibilité présente d'un seul côté du snapshot");
            }
            Visibility visibility = null;
            if (Visibility != null)
            {
                visibility = new Visibility(soldiers, _map, _layers, _visibilityRules, SideCount);
                visibility.Load(reader);
            }
            if (reader.ReadBool() != (Fire != null))
            {
                throw new InvalidDataException("infanterie : combat présent d'un seul côté du snapshot");
            }
            FireControl fire = null;
            if (Fire != null)
            {
                fire = new FireControl(soldiers, movement, visibility, _combatRules, _weapons, _seed, _cover, _moraleRules, orders,
                    _woundRules);
                fire.Load(reader);
            }
            if (reader.ReadBool() != (Direct != null))
            {
                throw new InvalidDataException("infanterie : contrôle direct présent d'un seul côté du snapshot");
            }
            DirectControl direct = null;
            if (Direct != null)
            {
                direct = new DirectControl(soldiers, _directRules);
                direct.Load(reader);
                if (fire != null)
                {
                    fire.Direct = direct;
                }
                direct.Push(movement); // état dérivé du mouvement, reposé tout de suite
            }
            if (reader.ReadBool() != (_fireOrderRules != null))
            {
                throw new InvalidDataException("infanterie : ordres avancés présents d'un seul côté du snapshot");
            }
            if (_fireOrderRules != null)
            {
                fire.Orders = new FireOrders(soldiers, visibility, _fireOrderRules, _combatRules, orders, _cover);
                fire.Orders.Load(reader);
            }
            reader.ReadEnd();
            Soldiers = soldiers;
            Movement = movement;
            Navigation = navigator;
            Formations = formations;
            Orders = orders;
            Visibility = visibility;
            Fire = fire;
            Direct = direct;
            CurrentTick = tick;
        }

        /// <summary>Allure d'un <c>Move</c> selon D : <c>Sneak</c> marche (la posture accroupie fait la vitesse).</summary>
        private static Gait PaceGait(long pace) => pace == InfantryCommands.SneakPace ? Gait.Walk : (Gait)pace;

        /// <summary>
        /// Mise à couvert (T-S6-06, commande 15) : refusée comme un déplacement par le moral ou en repli ; sinon point de couverture
        /// réservé par <see cref="FireOrders.TryTakeCover"/>, formation de l'escouade rompue (comme la garnison), puis <c>Sneak</c>.
        /// </summary>
        private void TakeCover(in Command command)
        {
            if (command.Type != FireOrders.TakeCoverType || Orders == null || Fire.Orders == null || command.A <= 0 || command.A > int.MaxValue)
            {
                return;
            }
            int uid = (int)command.A, soldier = Soldiers.IndexOf(uid);
            if (soldier < 0 || Orders.CurrentOf(soldier) == OrderKind.Retreat
                || (Fire.Morale != null && Fire.Morale.Refuses(InfantryCommands.Sneak(command.Tick, command.Player, command.Sequence, uid, FVec2.Zero)))
                || !Fire.Orders.TryTakeCover(command, out _, out FVec2 destination))
            {
                return;
            }
            int squad = Soldiers.SquadOf(soldier);
            if (Formations != null && (uint)squad < (uint)Formations.SquadCapacity && Formations.ShapeOf(squad) != FormationShape.None)
            {
                Formations.SetShape(squad, FormationShape.None);
            }
            if (!Orders.Accept(InfantryCommands.Sneak(command.Tick, command.Player, command.Sequence, uid, destination)))
            {
                return;
            }
            if (Navigation == null)
            {
                Movement.SetDestination(soldier, destination, Gait.Walk);
                return;
            }
            _groupSoldiers[0] = soldier;
            _groupGoals[0] = destination;
            Navigation.RequestGroupMove(_groupSoldiers.AsSpan(0, 1), _groupGoals.AsSpan(0, 1), Gait.Walk);
        }

        private void Apply(in Command command)
        {
            if (Valid(command, out int soldier, out FVec2 destination, out _))
            {
                Movement.SetDestination(soldier, destination, PaceGait(command.D));
            }
        }

        /// <summary>
        /// Ordres <c>Move</c> du tick regroupés par (joueur, allure), dans l'ordre de leur première commande ; un soldat cité
        /// deux fois garde la dernière destination. Sans allocation (tableaux de la capacité).
        /// </summary>
        private void ApplyGroups(ReadOnlySpan<Command> commands, Span<bool> done)
        {
            for (int c = 0; c < commands.Length; c++)
            {
                if (done[c])
                {
                    continue;
                }
                int count = 0;
                for (int d = c; d < commands.Length; d++)
                {
                    if (done[d] || commands[d].Player != commands[c].Player || commands[d].D != commands[c].D)
                    {
                        continue;
                    }
                    done[d] = true;
                    if (!Valid(commands[d], out int soldier, out FVec2 destination, out bool redirected))
                    {
                        continue;
                    }
                    int k = 0;
                    while (k < count && _groupSoldiers[k] != soldier)
                    {
                        k++;
                    }
                    if (k < count && redirected)
                    {
                        continue; // ordre d'un membre redirigé vers le chef : ne remplace pas un ordre déjà reçu
                    }
                    _groupSoldiers[k] = soldier;
                    _groupGoals[k] = destination;
                    count = Math.Max(count, k + 1);
                }
                if (count > 0)
                {
                    Navigation.RequestGroupMove(_groupSoldiers.AsSpan(0, count), _groupGoals.AsSpan(0, count), PaceGait(commands[c].D));
                }
            }
        }

        private bool Valid(in Command command, out int soldier, out FVec2 destination, out bool redirected)
        {
            redirected = false;
            soldier = -1;
            destination = FVec2.Zero;
            if ((command.Type & ~InfantryCommands.QueuedFlag) != InfantryCommands.MoveType || command.A <= 0 || command.A > int.MaxValue
                || command.D < 0 || command.D > (Orders != null ? InfantryCommands.SneakPace : (long)Gait.Run))
            {
                return false;
            }
            soldier = Soldiers.IndexOf((int)command.A);
            if (soldier < 0 || Soldiers.IsDead(soldier))
            {
                return false;
            }
            destination = new FVec2(Fix.FromRaw(command.B), Fix.FromRaw(command.C));
            if (destination.X < Fix.Zero || destination.Y < Fix.Zero || destination.X >= (Fix)_map.Width
                || destination.Y >= (Fix)_map.Height)
            {
                return false;
            }
            if (Formations != null)
            {
                int leader = Formations.Redirect(soldier);
                redirected = leader != soldier;
                soldier = leader;
            }
            return true;
        }

        /// <summary>Commande « formation » (T-S3-04) : appliquée avant les ordres de mouvement du même tick ; invalide = ignorée.</summary>
        private void ApplyFormation(in Command command)
        {
            if (Formations == null || command.Type != SquadFormations.OrderType || command.A < 0
                || command.A >= Formations.SquadCapacity || command.B < 0 || command.B > (long)FormationShape.Dispersed)
            {
                return;
            }
            Formations.SetShape((int)command.A, (FormationShape)command.B);
        }
    }
}
