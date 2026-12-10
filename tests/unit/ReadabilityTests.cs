// T-S4-08 : tests d'acceptation de la lisibilité, écrits depuis la roadmap (S4) avant le code. « Traceurs, éclats de bouche,
// impacts, icône de suppression et de couverture au-dessus de l'escouade, couleur de moral. Un joueur doit comprendre qui perd
// en 2 secondes. » La vue lit l'état ; on teste ici ce qu'elle lit : le point d'impact de chaque coup (touché = sur la cible,
// manqué = au passage de la balle, à moins de 3 m de la cible, de côté) et le relevé d'escouade (combattants, suppression et
// couverture de la majorité, moral, force), dont le camp désigné comme perdant doit être le vrai perdant.
using System;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class ReadabilityTests
    {
        private const string Kar = "weapon.ger.kar98k";

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        private static double D(Fix f) => f.Raw / 4294967296.0;

        private static int Runs(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out int n) && n > 0 ? n : fallback;

        [Test]
        public void Impact_OnTargetWhenHit_BesideTargetWhenMissed()
        {
            var w = new World(seed: 5);
            int shooter = w.Add(Cell(100, 100), 0, 0, Kar);
            int target = w.Add(Cell(200, 100), 1, 1, Kar, FireMode.HoldFire);
            int hits = 0, misses = 0, beside = 0;
            for (int t = 0; t < 20 * 120 && !w.Soldiers.IsDead(target) && misses < 20; t++)
            {
                int before = w.Fire.HitsOf(shooter);
                w.Run(1);
                if (w.Fire.LastShotTickOf(shooter) != w.Tick - 1)
                {
                    continue;
                }
                FVec2 at = w.Soldiers.PositionOf(target), impact = w.Fire.LastImpactOf(shooter);
                bool hit = w.Fire.HitsOf(shooter) > before;
                Assert.That(w.Fire.LastShotHitOf(shooter), Is.EqualTo(hit));
                if (hit)
                {
                    hits++;
                    Assert.That(impact, Is.EqualTo(at), "touché : impact sur la cible");
                    continue;
                }
                misses++;
                FVec2 off = impact - at, line = at - w.Soldiers.PositionOf(shooter);
                beside += D(off.Length) > 0.1 ? 1 : 0;
                Assert.That(D(off.Length), Is.LessThanOrEqualTo(3.001), "manqué : à moins de 3 m de la cible");
                Assert.That(Math.Abs(D(FVec2.Dot(off, line))), Is.LessThan(0.01), "manqué : de côté, perpendiculaire au tir");
            }
            Assert.That(beside, Is.GreaterThan(misses / 2), "manqué : la balle passe à côté, pas sur la cible");
            Assert.That(w.Fire.LastShotHitOf(target), Is.False, "soldat qui n'a pas tiré");
        }

        [Test]
        public void Readout_CountsFighters_MajoritySuppression_Morale()
        {
            var w = new World(seed: 1);
            for (int k = 0; k < 4; k++)
            {
                w.Add(Cell(100, 100 + (k * 3)), 0, 0, Kar, FireMode.HoldFire);
            }
            int enemy = w.Add(Cell(300, 100), 1, 1, Kar, FireMode.HoldFire);
            var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 4);
            r.Update();
            Assert.That(r.TotalOf(0), Is.EqualTo(4));
            Assert.That(r.FightingOf(0), Is.EqualTo(4));
            Assert.That(r.SideOf(0), Is.EqualTo(0));
            Assert.That(r.SideOf(1), Is.EqualTo(1));
            Assert.That(r.SideOf(2), Is.EqualTo(-1), "escouade vide");
            Assert.That(r.SuppressionOf(0), Is.EqualTo(SuppressionLevel.Calm));
            Assert.That(r.MoraleLevelOf(0), Is.EqualTo(MoraleLevel.Steady));
            Assert.That(r.StrengthOf(0), Is.EqualTo((Fix)4), "4 combattants × moral 100 %");

            // Un seul soldat cloué sur 4 : la majorité est calme ; deux sur 4 (la moitié) : l'escouade est clouée.
            w.Morale.Suppress(0, (Fix)60, w.Tick);
            Refresh(w, r);
            Assert.That(r.SuppressionOf(0), Is.EqualTo(SuppressionLevel.Calm));
            w.Morale.Suppress(1, (Fix)30, w.Tick);
            Refresh(w, r);
            Assert.That(r.SuppressionOf(0), Is.EqualTo(SuppressionLevel.Tense), "deux sur 4 au moins tendus");
            w.Morale.Suppress(1, (Fix)30, w.Tick);
            Refresh(w, r);
            Assert.That(r.SuppressionOf(0), Is.EqualTo(SuppressionLevel.Pinned), "deux sur 4 cloués");

            // Mort et blessé grave ne combattent plus ; le moral divise la force.
            w.Soldiers.ApplyDamage(2, 100);
            w.Soldiers.SetState(3, SoldierState.Wounded);
            w.Morale.SetMorale(0, (Fix)30);
            Refresh(w, r);
            Assert.That(r.FightingOf(0), Is.EqualTo(2));
            Assert.That(r.MoraleLevelOf(0), Is.EqualTo(MoraleLevel.Shaken));
            Assert.That(D(r.StrengthOf(0)), Is.EqualTo(0.6).Within(0.01), "2 × 30 % (plus la récupération d'un tick)");
            Assert.That(r.SideStrength(1), Is.EqualTo((Fix)1));
            Assert.That(r.LosingSide(), Is.EqualTo(0), "0,6 contre 1");

            // Rupture : plus personne ne combat.
            w.Morale.SetMorale(0, (Fix)10);
            Refresh(w, r);
            Assert.That(r.FightingOf(0), Is.Zero);
            Assert.That(r.StrengthOf(0), Is.EqualTo(Fix.Zero));
            w.Soldiers.ApplyDamage(enemy, 100);
            Refresh(w, r);
            Assert.That(r.LosingSide(), Is.EqualTo(-1), "deux camps à 0 : égalité");
        }

        /// <summary>Un pas (les niveaux de suppression et de moral sont posés par <c>Morale.Step</c>), puis le relevé.</summary>
        private static void Refresh(World w, SquadReadout r)
        {
            w.Run(1);
            r.Update();
        }

        [Test]
        public void Readout_Cover_OfMajority_FacingNearestEnemy()
        {
            var cover = new CoverPoints(FireControlTests.Rules(), 512, 512, 8);
            var w = new World(seed: 1, cover: cover);
            for (int k = 0; k < 3; k++)
            {
                w.Add(Cell(200, 100 + (k * 3)), 0, 0, Kar, FireMode.HoldFire);
            }
            w.Add(Cell(100, 103), 1, 1, Kar, FireMode.HoldFire); // ennemi à l'ouest
            var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 2);
            r.Update();
            Assert.That(r.CoverOf(0), Is.EqualTo(CoverLevel.None));
            cover.AddTerrain(Cell(199, 100), Fix.Pi, CoverLevel.Heavy); // face à l'ouest
            cover.AddTerrain(Cell(199, 103), Fix.Pi, CoverLevel.Light);
            r.Update();
            Assert.That(r.CoverOf(0), Is.EqualTo(CoverLevel.Light), "2 sur 3 au moins légers, 1 seul lourd");
            cover.AddTerrain(Cell(199, 106), Fix.Pi, CoverLevel.Heavy);
            r.Update();
            Assert.That(r.CoverOf(0), Is.EqualTo(CoverLevel.Heavy), "2 sur 3 lourds");
            Assert.That(r.CoverOf(1), Is.EqualTo(CoverLevel.None), "l'ennemi n'a pas d'abri");
        }

        [Test]
        public void Readout_OutOfRangeSquad_Throws()
        {
            var w = new World(seed: 1);
            w.Add(Cell(100, 100), 0, 3, Kar);
            var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 2);
            Assert.Throws<InvalidOperationException>(() => r.Update());
            Assert.Throws<ArgumentOutOfRangeException>(() => r.TotalOf(2));
        }

        [Test]
        public void Readout_AttackersInOpen_ShownLosing_Within20s()
        {
            // 8 à découvert contre 8 en couverture lourde à 100 m (critère du sprint) : relevé toutes les 2 s ; dès 20 s, le
            // camp désigné perdant est l'attaquant dans au moins 70 % des duels, et c'est bien lui qui perd à la fin.
            int duels = Runs("DUELS", 5), shown = 0, right = 0;
            for (int d = 0; d < duels; d++)
            {
                var cover = new CoverPoints(FireControlTests.Rules(), 512, 512, 8);
                var w = new World(seed: 1000 + (ulong)d, cover: cover);
                for (int k = 0; k < 8; k++)
                {
                    w.Add(Cell(100, 90 + (k * 3)), 0, 0, Kar);
                    w.Add(Cell(200, 90 + (k * 3)), 1, 1, Kar);
                    cover.AddTerrain(Cell(199, 90 + (k * 3)), Fix.Pi, CoverLevel.Heavy);
                }
                var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 2);
                int at20 = -1;
                for (int t = 1; t <= 20 * 600; t++)
                {
                    w.Run(1);
                    r.Update();
                    if (t == 20 * 20)
                    {
                        at20 = r.LosingSide();
                    }
                    if (r.FightingOf(0) == 0 || r.FightingOf(1) == 0)
                    {
                        break;
                    }
                }
                shown += at20 == 0 ? 1 : 0;
                right += at20 >= 0 && r.FightingOf(at20) <= r.FightingOf(1 - at20) ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"lisibilité : attaquant désigné perdant à 20 s dans {shown} duels sur {duels}, à raison dans {right}");
            Assert.That(shown, Is.GreaterThanOrEqualTo((int)Math.Ceiling(duels * 0.7)));
            Assert.That(right, Is.GreaterThanOrEqualTo((int)Math.Ceiling(duels * 0.7)));
        }

        [Test]
        public void Readout_EqualDuels_LoserShownAtHalfTime()
        {
            // Escouades égales : le camp désigné perdant à mi-combat est le perdant final dans au moins 70 % des duels tranchés.
            int duels = Runs("DUELS", 10), decided = 0, right = 0;
            for (int d = 0; d < duels; d++)
            {
                var w = new World(seed: 2000 + (ulong)d);
                for (int k = 0; k < 8; k++)
                {
                    w.Add(Cell(100, 90 + (k * 3)), 0, 0, Kar);
                    w.Add(Cell(200, 90 + (k * 3)), 1, 1, Kar);
                }
                var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 2);
                var losing = new int[20 * 600 + 1];
                int t = 0;
                while (t < 20 * 600)
                {
                    w.Run(1);
                    r.Update();
                    losing[++t] = r.LosingSide();
                    if (r.FightingOf(0) == 0 || r.FightingOf(1) == 0)
                    {
                        break;
                    }
                }
                int loser = r.FightingOf(0) == r.FightingOf(1) ? -1 : r.FightingOf(0) < r.FightingOf(1) ? 0 : 1;
                if (loser < 0)
                {
                    continue;
                }
                decided++;
                right += losing[t / 2] == loser ? 1 : 0;
            }
            TestContext.Progress.WriteLine($"lisibilité : perdant désigné à mi-combat juste dans {right} duels tranchés sur {decided}");
            Assert.That(decided, Is.GreaterThan(0));
            Assert.That(right, Is.GreaterThanOrEqualTo((int)Math.Ceiling(decided * 0.7)));
        }

        [Test]
        public void Readout_Update_DoesNotAllocate()
        {
            var w = new World(seed: 3);
            for (int k = 0; k < 6; k++)
            {
                w.Add(Cell(100, 100 + (k * 3)), 0, 0, Kar);
                w.Add(Cell(180, 100 + (k * 3)), 1, 1, Kar);
            }
            var r = new SquadReadout(w.Soldiers, w.Vision, w.Fire, 2);
            w.Run(100);
            r.Update();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < 100; t++)
            {
                w.Run(1);
                r.Update();
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - bytes, Is.Zero);
        }

        /// <summary>Monde de tir sur herbe avec suppression et moral ; camp et escouade donnés à part.</summary>
        private sealed class World
        {
            public World(ulong seed, CoverPoints? cover = null)
            {
                TacticalMap map = NavigationTests.Grass();
                var layers = new DerivedLayers(map, null, null);
                Soldiers = new Soldiers(17);
                Movement = new SoldierMovement(Soldiers, map, layers, Array.Empty<byte>(), NavigationTests.Movement());
                Vision = new Visibility(Soldiers, map, layers, VisibilityTests.Rules(), 2);
                Registry = FireControlTests.Weapons();
                Fire = new FireControl(Soldiers, Movement, Vision, FireControlTests.Rules(), Registry, seed, cover, MoraleTests.Rules());
            }

            public Soldiers Soldiers { get; }

            public SoldierMovement Movement { get; }

            public Visibility Vision { get; }

            public DataRegistry<WeaponDefinition> Registry { get; }

            public FireControl Fire { get; }

            public Morale Morale => Fire.Morale!;

            public long Tick { get; private set; }

            public int Add(FVec2 at, int side, int squad, string weapon, FireMode mode = FireMode.FireAtWill)
            {
                int i = Soldiers.Add(1, squad, 0, at, Fix.Zero, 100);
                Vision.SetSide(i, side);
                Fire.SetWeapon(i, Registry.IndexOf(weapon));
                Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }

            public void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    Movement.Step();
                    Vision.Step(Tick);
                    Fire.Step(Tick);
                    Tick++;
                }
            }
        }
    }
}
