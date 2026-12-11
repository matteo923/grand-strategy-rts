using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Banc de duel (T-S4-09) : joue un <see cref="DuelScenario"/> sur herbe plate avec mouvement, visibilité, tir,
    /// couverture, suppression, moral et blessures (ni ordres, ni navigation, ni médecin), sans aucune commande.
    /// Escouade 0 = attaquant à l'ouest (camp 0), escouade 1 = défenseur à l'est (camp 1) ; ordre par tick :
    /// <c>SoldierMovement.Step</c>, <c>Visibility.Step</c>, <c>FireControl.Step</c>. Fin : un camp sans soldat en état de
    /// combattre (vivant, pas blessé grave, ni en panique ni rendu, escouade pas en rupture), ou nul au plafond de durée.
    /// Le duel de graine g est le même quel que soit l'ordre des appels : tout part de la graine.
    /// </summary>
    public sealed class DuelBench
    {
        private readonly MovementRules _movement;
        private readonly VisibilityRules _visibility;
        private readonly CombatRules _combat;
        private readonly MoraleRules _morale;
        private readonly WoundRules _wounds;
        private readonly DataRegistry<WeaponDefinition> _weapons;

        public DuelBench(MovementRules movement, VisibilityRules visibility, CombatRules combat, MoraleRules morale, WoundRules wounds,
            DataRegistry<WeaponDefinition> weapons)
        {
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
            _morale = morale ?? throw new ArgumentNullException(nameof(morale));
            _wounds = wounds ?? throw new ArgumentNullException(nameof(wounds));
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
        }

        /// <summary>Joue un duel de graine <paramref name="seed"/>. Arme inconnue ou carte trop grande : <see cref="ArgumentException"/>.</summary>
        public DuelResult Run(DuelScenario scenario, ulong seed)
        {
            TacticalMap map = Map(scenario);
            return Run(scenario, seed, map, new DerivedLayers(map, null, null));
        }

        /// <summary>Joue <paramref name="runs"/> duels de graines <paramref name="seed"/>, <paramref name="seed"/> + 1, … (même carte).</summary>
        public DuelSummary RunMany(DuelScenario scenario, ulong seed, int runs)
        {
            if (runs < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(runs), runs, "au moins un duel");
            }
            TacticalMap map = Map(scenario);
            var layers = new DerivedLayers(map, null, null);
            var summary = new DuelSummary();
            for (int i = 0; i < runs; i++)
            {
                summary.Add(Run(scenario, unchecked(seed + (ulong)i), map, layers));
            }
            return summary;
        }

        private DuelResult Run(DuelScenario scenario, ulong seed, TacticalMap map, DerivedLayers layers)
        {
            if (scenario == null)
            {
                throw new ArgumentNullException(nameof(scenario));
            }
            int total = scenario.Attacker.Count + scenario.Defender.Count;
            var soldiers = new Soldiers(total);
            var movement = new SoldierMovement(soldiers, map, layers, ReadOnlySpan<byte>.Empty, _movement);
            var vision = new Visibility(soldiers, map, layers, _visibility, 2);
            var cover = new CoverPoints(_combat, map.Width, map.Height, total);
            var fire = new FireControl(soldiers, movement, vision, _combat, _weapons, seed, cover, _morale, null, _wounds);
            Fix west = scenario.MarginM + Fix.FromRatio(1, 2);
            Place(scenario.Attacker, 0, west, Fix.Zero, scenario, soldiers, vision, fire, cover);
            Place(scenario.Defender, 1, west + scenario.DistanceM, Fix.Pi, scenario, soldiers, vision, fire, cover);

            int[] frozen = new int[total];
            int frozenMax = 0, firstShot = -1, pinned = -1, tick = 0;
            Morale morale = fire.Morale;
            while (tick < scenario.MaxTicks && Fighting(soldiers, fire, 0) > 0 && Fighting(soldiers, fire, 1) > 0)
            {
                movement.Step();
                vision.Step(tick);
                fire.Step(tick);
                tick++;
                if (firstShot < 0 && AttackerShots(soldiers, fire) > 0)
                {
                    firstShot = tick;
                }
                if (pinned < 0 && firstShot >= 0 && morale.IsSquadPinned(1))
                {
                    pinned = tick - firstShot;
                }
                for (int i = 0; i < total; i++)
                {
                    bool stuck = !soldiers.IsDead(i) && morale.SuppressionLevelOf(i) >= SuppressionLevel.Pinned;
                    frozen[i] = stuck ? frozen[i] + 1 : 0;
                    frozenMax = Math.Max(frozenMax, frozen[i]);
                }
            }
            int a = Fighting(soldiers, fire, 0), d = Fighting(soldiers, fire, 1);
            int winner = a == 0 && d > 0 ? 1 : d == 0 && a > 0 ? 0 : -1;
            int[] dead = new int[2], wounded = new int[2];
            for (int i = 0; i < total; i++)
            {
                int side = soldiers.SquadOf(i);
                dead[side] += soldiers.IsDead(i) ? 1 : 0;
                wounded[side] += !soldiers.IsDead(i) && fire.Casualties.IsOutOfCombat(i) ? 1 : 0;
            }
            return new DuelResult(winner, tick, dead[0], wounded[0], dead[1], wounded[1], pinned, frozenMax);
        }

        /// <summary>Herbe plate juste assez grande pour les deux lignes et leur bord (au moins <see cref="TacticalMap.MinSize"/>).</summary>
        private static TacticalMap Map(DuelScenario scenario)
        {
            int longest = Math.Max(scenario.Attacker.Count, scenario.Defender.Count);
            int width = Math.Max(TacticalMap.MinSize, (int)Fix.Ceiling((scenario.MarginM * (Fix)2) + scenario.DistanceM) + 1);
            int height = Math.Max(TacticalMap.MinSize, (int)Fix.Ceiling((scenario.MarginM * (Fix)2) + (scenario.SpacingM * (Fix)(longest - 1))) + 1);
            if (width > TacticalMap.MaxSize || height > TacticalMap.MaxSize)
            {
                throw new ArgumentException($"{scenario.Id} : carte de {width} × {height} m, au plus {TacticalMap.MaxSize}", nameof(scenario));
            }
            var map = new TacticalMap(width, height);
            map.Grounds.Fill(GroundType.Grass);
            return map;
        }

        /// <summary>Ligne nord-sud du camp <paramref name="side"/> à l'abscisse <paramref name="x"/>, tournée vers <paramref name="facing"/>.</summary>
        private void Place(DuelSide line, int side, Fix x, Fix facing, DuelScenario scenario, Soldiers soldiers, Visibility vision,
            FireControl fire, CoverPoints cover)
        {
            Fix front = facing == Fix.Zero ? Fix.One : -Fix.One;
            for (int k = 0; k < line.Count; k++)
            {
                if (!_weapons.TryGetIndex(line.WeaponAt(k), out int weapon))
                {
                    throw new ArgumentException($"{scenario.Id} : arme inconnue « {line.WeaponAt(k)} »", nameof(scenario));
                }
                var at = new FVec2(x, scenario.MarginM + Fix.FromRatio(1, 2) + (scenario.SpacingM * (Fix)k));
                int i = soldiers.Add(1, side, 0, at, facing, scenario.HitPoints);
                vision.SetSide(i, side);
                fire.SetWeapon(i, weapon);
                fire.SetMode(i, line.Mode, FVec2.Zero);
                if (line.Cover != CoverLevel.None)
                {
                    // Pli de terrain à 1 m devant le soldat, normale vers l'ennemi (comme InfantryDemoSetup.Entrench).
                    cover.AddTerrain(new FVec2(x + front, at.Y), facing, line.Cover);
                }
            }
        }

        private static int AttackerShots(Soldiers soldiers, FireControl fire)
        {
            int shots = 0;
            for (int i = 0; i < soldiers.Count; i++)
            {
                shots += soldiers.SquadOf(i) == 0 ? fire.ShotsOf(i) : 0;
            }
            return shots;
        }

        /// <summary>Soldats de l'escouade <paramref name="squad"/> encore en état de combattre (0 si l'escouade est en rupture).</summary>
        private static int Fighting(Soldiers soldiers, FireControl fire, int squad)
        {
            if (fire.Morale.MoraleLevelOf(squad) >= MoraleLevel.Broken)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < soldiers.Count; i++)
            {
                SoldierState state = soldiers.StateOf(i);
                count += soldiers.SquadOf(i) == squad && state != SoldierState.Dead && state != SoldierState.Wounded
                    && fire.Morale.CanFire(i) && !fire.Casualties.IsOutOfCombat(i) ? 1 : 0;
            }
            return count;
        }
    }
}
