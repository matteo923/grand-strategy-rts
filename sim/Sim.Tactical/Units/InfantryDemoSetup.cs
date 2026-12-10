using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Combat;
using Sim.Tactical.Props;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Mise en place de l'infanterie de la démo jouable de S3 (<c>data/base/units/infantry_demo.json</c>) : escouades
    /// côte à côte autour d'un point, en rangs de <see cref="Columns"/> soldats. Chaque soldat prend la cellule
    /// franchissable libre la plus proche de sa place (recherche en anneaux, ordre fixe) : déterministe.
    /// Le premier soldat d'une escouade est le chef, le deuxième le rôle lourd, les autres des fusiliers.
    /// Armes par rôle et écart entre les deux camps (T-S4-03) : identifiants d'armes et <see cref="SideGap"/>.
    /// Retranchement du second camp (T-S4-04) : <see cref="Entrench"/>. Médecins et évacuation (T-S4-06) : <see cref="DeployMedics"/>,
    /// <see cref="SetEvacuationPoints"/>. Grenades et tireurs d'élite (T-S4-07) : <see cref="Arm"/>.
    /// </summary>
    public sealed class InfantryDemoSetup
    {
        private const int SearchRadius = 64; // cellules : borne technique de la recherche, pas une valeur de jeu

        private InfantryDemoSetup(JsonValue root, MovementRules rules)
        {
            Squads = Positive(root, "squads");
            SoldiersPerSquad = Positive(root, "soldiers_per_squad");
            Columns = Positive(root, "columns");
            Spacing = Positive(root, "spacing_m");
            HitPoints = Positive(root, "hit_points");
            LeaderRole = Role(root, "leader_role", rules);
            HeavyRole = Role(root, "heavy_role", rules);
            RiflemanRole = Role(root, "rifleman_role", rules);
            MedicRole = Role(root, "medic_role", rules);
            LeaderWeapon = root.Get("leader_weapon").AsString();
            HeavyWeapon = root.Get("heavy_weapon").AsString();
            RiflemanWeapon = root.Get("rifleman_weapon").AsString();
            JsonValue gap = root.Get("side_gap_m");
            SideGap = gap.AsInt();
            if (SideGap < 0)
            {
                throw gap.Error("side_gap_m : entier ≥ 0 attendu");
            }
            JsonValue level = root.Get("entrenched_level");
            if (level.AsInt() < 0 || level.AsInt() > (int)CoverLevel.Heavy)
            {
                throw level.Error("entrenched_level : 0, 1 ou 2 attendu");
            }
            EntrenchedLevel = (CoverLevel)level.AsInt();
            JsonValue offset = root.Get("entrenchment_offset_m");
            EntrenchmentOffset = offset.AsInt();
            if (EntrenchmentOffset < 0)
            {
                throw offset.Error("entrenchment_offset_m : entier ≥ 0 attendu");
            }
            EvacuationOffset = Positive(root, "evacuation_offset_m");
            GrenadeWeapon = root.Get("grenade_weapon").AsString();
            JsonValue grenades = root.Get("grenades_per_rifleman");
            GrenadesPerRifleman = grenades.AsInt();
            if (GrenadesPerRifleman < 0)
            {
                throw grenades.Error("grenades_per_rifleman : entier ≥ 0 attendu");
            }
            SniperWeapon = root.Get("sniper_weapon").AsString();
        }

        public int Squads { get; }

        public int SoldiersPerSquad { get; }

        public int Columns { get; }

        /// <summary>Écart entre deux soldats au départ, en m (entier).</summary>
        public int Spacing { get; }

        public int HitPoints { get; }

        public int LeaderRole { get; }

        public int HeavyRole { get; }

        public int RiflemanRole { get; }

        /// <summary>Rôle du médecin ajouté à chaque escouade par <see cref="DeployMedics"/> (T-S4-06).</summary>
        public int MedicRole { get; }

        /// <summary>Distance entre le point d'évacuation d'un camp et son soldat le plus en arrière, en m (T-S4-06).</summary>
        public int EvacuationOffset { get; }

        /// <summary>Identifiants d'armes du chef, du rôle lourd et des fusiliers (T-S4-03).</summary>
        public string LeaderWeapon { get; }

        public string HeavyWeapon { get; }

        public string RiflemanWeapon { get; }

        /// <summary>Grenade des fusiliers et nombre par fusilier ; arme du tireur d'élite de chaque camp (T-S4-07, <see cref="Arm"/>).</summary>
        public string GrenadeWeapon { get; }

        public int GrenadesPerRifleman { get; }

        public string SniperWeapon { get; }

        /// <summary>Écart vers l'est entre la première moitié des escouades et la seconde, en m (passé à <see cref="Spawn"/>).</summary>
        public int SideGap { get; }

        /// <summary>Niveau du pli de terrain devant chaque soldat du second camp (aucun : pas de retranchement).</summary>
        public CoverLevel EntrenchedLevel { get; }

        /// <summary>Distance vers l'ouest entre un soldat du second camp et son pli, en m.</summary>
        public int EntrenchmentOffset { get; }

        /// <summary>
        /// Pose un pli de terrain de niveau <see cref="EntrenchedLevel"/>, normale vers l'ouest, à <see cref="EntrenchmentOffset"/> m
        /// à l'ouest de chaque soldat des escouades de la seconde moitié (camp 1, celui de l'est après <see cref="Spawn"/>) ; rend le
        /// nombre de points posés (0 sans retranchement). Après <see cref="Spawn"/>, avant le premier tick.
        /// </summary>
        public int Entrench(InfantrySimulation simulation, CoverPoints cover)
        {
            if (simulation == null || cover == null)
            {
                throw new ArgumentNullException(simulation == null ? nameof(simulation) : nameof(cover));
            }
            if (EntrenchedLevel == CoverLevel.None)
            {
                return 0;
            }
            int placed = 0;
            Soldiers soldiers = simulation.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (soldiers.SquadOf(i) >= Squads / 2)
                {
                    cover.AddTerrain(soldiers.PositionOf(i) - new FVec2((Fix)EntrenchmentOffset, Fix.Zero), Fix.Pi, EntrenchedLevel);
                    placed++;
                }
            }
            return placed;
        }

        /// <summary>Camp d'une escouade : 0 pour la première moitié (ouest), 1 pour la seconde (est).</summary>
        public int SideOf(int squad) => squad < Squads / 2 ? 0 : 1;

        /// <summary>
        /// Ajoute un médecin (<see cref="MedicRole"/>) à chaque escouade, dans l'ordre des escouades, sur la cellule libre la plus
        /// proche d'une place à <see cref="Spacing"/> m derrière le chef (vers l'ouest pour le camp 0, l'est pour le camp 1) ; rend
        /// le nombre posé. Après <see cref="Spawn"/> ; la capacité doit compter <see cref="Squads"/> soldats de plus.
        /// </summary>
        public int DeployMedics(InfantrySimulation simulation)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }
            Soldiers soldiers = simulation.Soldiers;
            int spawned = soldiers.Count, placed = 0;
            for (int s = 0; s < Squads; s++)
            {
                int leader = -1;
                for (int i = 0; i < spawned && leader < 0; i++)
                {
                    leader = soldiers.SquadOf(i) == s ? i : -1;
                }
                if (leader < 0 || soldiers.Count == soldiers.Capacity)
                {
                    continue;
                }
                FVec2 at = soldiers.PositionOf(leader);
                int x = (int)at.X + (SideOf(s) == 0 ? -Spacing : Spacing);
                if (FindFreeCell(simulation, x, (int)at.Y, out int cx, out int cy))
                {
                    soldiers.Add(0, s, MedicRole, new FVec2((Fix)cx + Fix.FromRatio(1, 2), (Fix)cy + Fix.FromRatio(1, 2)), Fix.Zero, HitPoints);
                    placed++;
                }
            }
            return placed;
        }

        /// <summary>
        /// Point d'évacuation de chaque camp : à <see cref="EvacuationOffset"/> m derrière son soldat le plus en arrière (ouest pour
        /// le camp 0, est pour le camp 1), à la hauteur moyenne de ses soldats. Exige des règles de blessures ; camp sans soldat : rien.
        /// </summary>
        public void SetEvacuationPoints(InfantrySimulation simulation)
        {
            Casualties casualties = simulation?.Fire?.Casualties ?? throw new ArgumentException("blessures absentes", nameof(simulation));
            Soldiers soldiers = simulation.Soldiers;
            for (int side = 0; side < 2; side++)
            {
                Fix rear = Fix.Zero, sumY = Fix.Zero;
                int count = 0;
                for (int i = 0; i < soldiers.Count; i++)
                {
                    if (SideOf(soldiers.SquadOf(i)) != side)
                    {
                        continue;
                    }
                    FVec2 p = soldiers.PositionOf(i);
                    rear = count == 0 ? p.X : side == 0 ? Fix.Min(rear, p.X) : Fix.Max(rear, p.X);
                    sumY += p.Y;
                    count++;
                }
                if (count > 0)
                {
                    Fix x = side == 0 ? rear - (Fix)EvacuationOffset : rear + (Fix)EvacuationOffset;
                    casualties.SetEvacuationPoint(side, new FVec2(Fix.Max(Fix.Zero, x), sumY / (Fix)count));
                }
            }
        }

        /// <summary>
        /// Arme tous les soldats posés (T-S4-07) : camp (<see cref="SideOf"/>), arme du rôle, <see cref="GrenadesPerRifleman"/> grenades
        /// par fusilier, et fusil de précision (<see cref="SniperWeapon"/>, sans grenade) au dernier fusilier de la première escouade de
        /// chaque camp. Après <see cref="Spawn"/> et <see cref="DeployMedics"/> ; exige visibilité et tir.
        /// </summary>
        public void Arm(InfantrySimulation simulation, DataRegistry<WeaponDefinition> weapons)
        {
            if (simulation?.Fire == null || simulation.Visibility == null || weapons == null)
            {
                throw new ArgumentException("visibilité, tir et armes attendus", nameof(simulation));
            }
            Soldiers soldiers = simulation.Soldiers;
            int grenade = weapons.IndexOf(GrenadeWeapon);
            for (int i = 0; i < soldiers.Count; i++)
            {
                int squad = soldiers.SquadOf(i), role = soldiers.RoleOf(i);
                simulation.Visibility.SetSide(i, SideOf(squad));
                bool sniper = role == RiflemanRole && (squad == 0 || squad == Squads / 2) && IsLastRifleman(soldiers, i);
                simulation.Fire.SetWeapon(i, weapons.IndexOf(sniper ? SniperWeapon : WeaponForRole(role)));
                simulation.Fire.SetGrenades(i, role == RiflemanRole && !sniper && GrenadesPerRifleman > 0 ? grenade : -1,
                    role == RiflemanRole && !sniper ? GrenadesPerRifleman : 0);
            }
        }

        /// <summary>Identifiant de l'arme d'un soldat de rôle <paramref name="role"/> (rôle inconnu : celle des fusiliers).</summary>

        public string WeaponForRole(int role) => role == LeaderRole ? LeaderWeapon : role == HeavyRole ? HeavyWeapon : RiflemanWeapon;

        /// <summary>Nombre total de soldats posés par <see cref="Spawn"/>.</summary>
        public int Total => Squads * SoldiersPerSquad;

        public static InfantryDemoSetup Load(IJsonReader reader, string text, string source, MovementRules rules)
        {
            if (reader == null || rules == null)
            {
                throw new ArgumentNullException(reader == null ? nameof(reader) : nameof(rules));
            }
            return new InfantryDemoSetup(reader.Parse(text, source), rules);
        }

        /// <summary>
        /// Pose <see cref="Total"/> soldats autour de la cellule (<paramref name="centerX"/>, <paramref name="centerY"/>),
        /// escouade 0 à l'ouest ; la seconde moitié des escouades est décalée de <paramref name="sideGapM"/> m vers l'est (0 : côte à
        /// côte, comme en S3). Rend le nombre posé (moins si la place manque).
        /// </summary>
        public int Spawn(InfantrySimulation simulation, int centerX, int centerY, int sideGapM = 0)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }
            int rows = (SoldiersPerSquad + Columns - 1) / Columns;
            int squadWidth = (Columns + 1) * Spacing;
            int left = centerX - (Squads * squadWidth / 2) - (sideGapM / 2);
            int top = centerY - (rows * Spacing / 2);
            int placed = 0;
            for (int s = 0; s < Squads; s++)
            {
                for (int m = 0; m < SoldiersPerSquad; m++)
                {
                    int x = left + (s * squadWidth) + (m % Columns * Spacing) + (s >= Squads / 2 ? sideGapM : 0);
                    int y = top + (m / Columns * Spacing);
                    if (!FindFreeCell(simulation, x, y, out int cx, out int cy))
                    {
                        continue;
                    }
                    int role = m == 0 ? LeaderRole : m == 1 ? HeavyRole : RiflemanRole;
                    FVec2 position = new FVec2((Fix)cx + Fix.FromRatio(1, 2), (Fix)cy + Fix.FromRatio(1, 2));
                    simulation.Soldiers.Add(0, s, role, position, Fix.Zero, HitPoints);
                    placed++;
                }
            }
            return placed;
        }

        private bool IsLastRifleman(Soldiers soldiers, int i)
        {
            for (int j = i + 1; j < soldiers.Count; j++)
            {
                if (soldiers.SquadOf(j) == soldiers.SquadOf(i) && soldiers.RoleOf(j) == RiflemanRole)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool FindFreeCell(InfantrySimulation simulation, int x0, int y0, out int x, out int y)
        {
            for (int r = 0; r <= SearchRadius; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                        {
                            continue; // anneau seulement
                        }
                        x = x0 + dx;
                        y = y0 + dy;
                        if (simulation.IsPassableCell(x, y) && !Occupied(simulation.Soldiers, x, y))
                        {
                            return true;
                        }
                    }
                }
            }
            x = y = -1;
            return false;
        }

        private static bool Occupied(Soldiers soldiers, int x, int y)
        {
            for (int i = 0; i < soldiers.Count; i++)
            {
                FVec2 p = soldiers.PositionOf(i);
                if ((int)p.X == x && (int)p.Y == y)
                {
                    return true;
                }
            }
            return false;
        }

        private static int Positive(JsonValue root, string name)
        {
            JsonValue node = root.Get(name);
            int value = node.AsInt();
            if (value < 1)
            {
                throw node.Error($"{name} : entier ≥ 1 attendu");
            }
            return value;
        }

        private static int Role(JsonValue root, string name, MovementRules rules)
        {
            JsonValue node = root.Get(name);
            try
            {
                return rules.RoleIndexOf(node.AsString());
            }
            catch (System.Collections.Generic.KeyNotFoundException)
            {
                throw node.Error($"{name} : rôle « {node.AsString()} » inconnu");
            }
        }
    }
}
