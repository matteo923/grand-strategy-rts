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
    /// Retranchement du second camp (T-S4-04) : <see cref="Entrench"/>.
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

        /// <summary>Identifiants d'armes du chef, du rôle lourd et des fusiliers (T-S4-03).</summary>
        public string LeaderWeapon { get; }

        public string HeavyWeapon { get; }

        public string RiflemanWeapon { get; }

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
