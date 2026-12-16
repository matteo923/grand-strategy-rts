// T-S6-07 : tests d'acceptation des aides de lisibilité, écrits depuis la roadmap (S6) avant le code : « jauge de chance de
// toucher ou de percer au survol d'une cible, aperçu de la ligne de vue le long d'un trajet, dernières positions ennemies connues
// qui s'estompent ». La jauge doit rendre la probabilité qu'utiliserait le tir (lecture seule de la simulation) ; l'aperçu ne
// doit se fonder que sur ce que le camp sait (positions vues ou mémorisées, jamais la position réelle d'un ennemi caché) et sur
// la même ligne de vue que le repérage ; la mémoire garde la dernière position vue, puis l'estompe jusqu'à l'oublier.
// La chance de percer existe déjà au survol d'un véhicule (T-S5-09, Ballistics.EstimatePenetrationChance, démo F9).
using System;
using System.IO;
using System.Linq;
using System.Text;
using Core.Data;
using Core.Math;
using Core.Sim;
using Game.Presentation.Infantry;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Tests.Unit
{
    [TestFixture]
    public class LegibilityTests
    {
        private const string Kar = "weapon.ger.kar98k";

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        internal static LegibilitySettings Settings() => LegibilitySettings.Load(new StrictJsonReader(),
            NavigationTests.RepoFile("data", "base", "render", "legibility.json"), "legibility.json");

        // Mur de terre de 10 m, vertical (x fixe) de y0 à y1.
        private static void EarthWall(TacticalMap map, int x, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                map.SetHeight(x, y, 1000);
            }
        }

        [Test]
        public void PreviewHitChance_SameChanceAsTheShot()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            w.Sim.Soldiers.SetPosture(b, Posture.Crouched);
            Fix distance = (w.Sim.Soldiers.PositionOf(b) - w.Sim.Soldiers.PositionOf(a)).Length;
            Fix expected = w.Sim.Fire!.Rules.HitChance(w.Kar98k, distance, Posture.Standing, false, Gait.Walk, CoverLevel.None,
                w.Sim.Fire.Rules.TargetPostureFactor(Posture.Crouched) * w.Sim.Fire.Morale!.AccuracyFactor(a));
            Assert.That(w.Sim.Fire.PreviewHitChance(a, b), Is.EqualTo(expected));
            Assert.That(expected, Is.GreaterThan(Fix.Zero));
        }

        [Test]
        public void PreviewHitChance_ZeroWithoutSightWeaponOrEnemy()
        {
            TacticalMap map = NavigationTests.Grass();
            EarthWall(map, 120, 180, 220);
            var w = new World(map);
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1, FireMode.HoldFire);
            int hidden = w.Add(Cell(140, 200), 1, FireMode.HoldFire);
            int shooterBehind = w.Add(Cell(100, 200), 0);
            int friend = w.Add(Cell(110, 100), 0);
            Assert.That(w.Sim.Fire!.PreviewHitChance(shooterBehind, hidden), Is.EqualTo(Fix.Zero), "mur : pas de ligne de vue");
            Assert.That(w.Sim.Fire.PreviewHitChance(a, friend), Is.EqualTo(Fix.Zero), "même camp");
            Assert.That(w.Sim.Fire.PreviewHitChance(a, a), Is.EqualTo(Fix.Zero), "soi-même");
            w.Sim.Fire.SetWeapon(a, -1);
            Assert.That(w.Sim.Fire.PreviewHitChance(a, b), Is.EqualTo(Fix.Zero), "sans arme");
            w.Sim.Fire.SetWeapon(a, w.Weapons.IndexOf(Kar));
            w.Sim.Soldiers.SetState(b, SoldierState.Dead);
            Assert.That(w.Sim.Fire.PreviewHitChance(a, b), Is.EqualTo(Fix.Zero), "cible morte");
            Assert.Throws<ArgumentOutOfRangeException>(() => w.Sim.Fire.PreviewHitChance(a, 99));
        }

        [Test]
        public void PreviewHitChance_ReadOnly_HashUnchangedAndNoAllocation()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1);
            w.Tick();
            ulong hash = w.Sim.Hash();
            w.Sim.Fire!.PreviewHitChance(a, b);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 100; k++)
            {
                w.Sim.Fire.PreviewHitChance(a, b);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, "aucune allocation");
            Assert.That(w.Sim.Hash(), Is.EqualTo(hash), "lecture seule");
        }

        [Test]
        public void HitGauge_MeanOfSelectedShootersAbleToHit_OnlyOnTargetSeenBySide()
        {
            TacticalMap map = NavigationTests.Grass();
            EarthWall(map, 120, 150, 400);
            var w = new World(map);
            int a = w.Add(Cell(100, 100), 0);
            int c = w.Add(Cell(100, 110), 0);
            int behind = w.Add(Cell(100, 300), 0);
            int target = w.Add(Cell(140, 110), 1, FireMode.HoldFire);
            var selection = new UnitSelection(w.Sim.Soldiers.Capacity);
            var keys = new int[selection.Capacity];
            var eligible = new bool[selection.Capacity];
            eligible[a] = eligible[c] = eligible[behind] = true;
            selection.SelectMatching(0, keys, eligible, add: false);
            Assert.That(selection.Count, Is.EqualTo(3), "hypothèse : les trois soldats du camp 0 sélectionnés");
            HitGaugeReading unseen = HitGauge.Read(w.Sim, 0, selection, target);
            Assert.That(unseen.Shooters, Is.Zero, "cible pas encore repérée par le camp : pas de jauge");
            for (int t = 0; t < 200 && !w.Sim.Visibility!.IsVisibleTo(0, target); t++)
            {
                w.Tick();
            }
            HitGaugeReading r = HitGauge.Read(w.Sim, 0, selection, target);
            Fix pa = w.Sim.Fire!.PreviewHitChance(a, target), pc = w.Sim.Fire.PreviewHitChance(c, target);
            Assert.That(w.Sim.Fire.PreviewHitChance(behind, target), Is.EqualTo(Fix.Zero), "hypothèse : le troisième est caché");
            Assert.That(r.Shooters, Is.EqualTo(2), "le tireur sans ligne de vue ne compte pas");
            Assert.That(r.MeanChance, Is.EqualTo((pa + pc) / (Fix)2));
            Assert.That(r.BestChance, Is.EqualTo(Fix.Max(pa, pc)));
            Assert.That(HitGauge.Read(w.Sim, 0, selection, a).Shooters, Is.Zero, "survol d'un ami : pas de jauge");
        }

        [Test]
        public void PointLineOfSight_SameAsBetweenSoldiers()
        {
            TacticalMap map = NavigationTests.Grass();
            EarthWall(map, 120, 90, 110);
            for (int y = 140; y <= 160; y++)
            {
                map.SetHeight(120, y, 120); // muret de 1,2 m : couché caché, debout vu
            }
            var w = new World(map);
            Visibility v = w.Sim.Visibility!;
            int a = w.Add(Cell(100, 100), 0);
            int b = w.Add(Cell(140, 100), 1);
            int c = w.Add(Cell(100, 150), 0);
            int d = w.Add(Cell(140, 150), 1);
            int e = w.Add(Cell(100, 300), 0);
            int f = w.Add(Cell(150, 330), 1);
            foreach (Posture p in new[] { Posture.Standing, Posture.Crouched, Posture.Prone })
            {
                foreach (var (x, y) in new[] { (a, b), (c, d), (e, f), (a, d) })
                {
                    w.Sim.Soldiers.SetPosture(x, p);
                    w.Sim.Soldiers.SetPosture(y, Posture.Standing);
                    bool expected = v.HasLineOfSight(x, y);
                    Assert.That(v.HasLineOfSight(w.Sim.Soldiers.PositionOf(x), p, w.Sim.Soldiers.PositionOf(y), Posture.Standing),
                        Is.EqualTo(expected), $"{x} ({p}) vers {y}");
                }
            }
            Assert.That(v.HasLineOfSight(Cell(100, 100), Posture.Standing, Cell(140, 100), Posture.Standing), Is.False, "mur de 10 m");
            Assert.That(v.HasLineOfSight(Cell(100, 300), Posture.Standing, Cell(150, 330), Posture.Standing), Is.True, "terrain plat");
            Assert.That(v.HasLineOfSight(Cell(100, 150), Posture.Prone, Cell(140, 150), Posture.Prone), Is.False, "couchés derrière le muret");
            Assert.That(v.HasLineOfSight(Cell(100, 150), Posture.Standing, Cell(140, 150), Posture.Standing), Is.True, "debout au-dessus");
        }

        [Test]
        public void PathSight_SamplesEveryStep_ExposedWhereAKnownEnemySeesThePoint()
        {
            TacticalMap map = NavigationTests.Grass();
            EarthWall(map, 140, 90, 140);
            var w = new World(map);
            Visibility v = w.Sim.Visibility!;
            FVec2 start = Cell(100, 100);
            FVec2[] waypoints = { Cell(100, 160), Cell(100, 220) };
            FVec2[] threats = { Cell(160, 120) };
            Posture[] threatPostures = { Posture.Standing };
            var samples = new FVec2[64];
            var exposed = new bool[64];
            int n = PathSightPreview.Compute(v, start, waypoints, Posture.Standing, threats, threatPostures, (Fix)4, samples, exposed);
            Assert.That(n, Is.EqualTo(31), "120 m au pas de 4 m : 31 échantillons, départ et arrivée compris");
            Assert.That(samples[0], Is.EqualTo(start));
            Assert.That(samples[n - 1], Is.EqualTo(waypoints[1]));
            Fix gap = (samples[1] - samples[0]).Length - (Fix)4;
            Assert.That(gap < Fix.FromRatio(1, 1000) && gap > -Fix.FromRatio(1, 1000), Is.True, "pas de 4 m (arrondi du point fixe)");
            for (int k = 0; k < n; k++)
            {
                Assert.That(exposed[k], Is.EqualTo(v.HasLineOfSight(samples[k], Posture.Standing, threats[0], Posture.Standing)), $"échantillon {k}");
            }
            Assert.That(exposed[0], Is.False, "départ caché par le mur");
            Assert.That(exposed[n - 1], Is.True, "arrivée en vue de l'ennemi connu");
            int none = PathSightPreview.Compute(v, start, waypoints, Posture.Standing, ReadOnlySpan<FVec2>.Empty,
                ReadOnlySpan<Posture>.Empty, (Fix)4, samples, exposed);
            Assert.That(exposed.Take(none).Any(x => x), Is.False, "aucun ennemi connu : rien d'exposé");
            int capped = PathSightPreview.Compute(v, start, waypoints, Posture.Standing, threats, threatPostures, (Fix)4,
                samples.AsSpan(0, 5), exposed.AsSpan(0, 5));
            Assert.That(capped, Is.EqualTo(5), "plafond : le reste du trajet n'est pas évalué");
        }

        [Test]
        public void PathSight_EnemyBeyondVisionRange_NotExposing()
        {
            var w = new World();
            Visibility v = w.Sim.Visibility!;
            var samples = new FVec2[8];
            var exposed = new bool[8];
            FVec2 far = Cell(100, 100 + 20 + (int)v.Rules.MaxRange);
            int n = PathSightPreview.Compute(v, Cell(100, 100), new[] { Cell(100, 110) }, Posture.Standing, new[] { far },
                new[] { Posture.Standing }, (Fix)5, samples, exposed);
            Assert.That(n, Is.EqualTo(3));
            Assert.That(exposed.Take(n).Any(x => x), Is.False, "au-delà de la portée de vue");
        }

        [Test]
        public void EnemyMemory_KeepsLastSeenPosition_FadesThenForgets()
        {
            TacticalMap map = NavigationTests.Grass();
            var w = new World(map);
            int a = w.Add(Cell(100, 100), 0, FireMode.HoldFire);
            int b = w.Add(Cell(130, 100), 1, FireMode.HoldFire);
            int fadeTicks = 40;
            var memory = new EnemyMemory(w.Sim.Soldiers.Capacity, fadeTicks);
            memory.Observe(w.Sim, 0);
            Assert.That(memory.IsKnown(b), Is.False, "pas encore repéré");
            for (int t = 0; t < 200 && !w.Sim.Visibility!.IsVisibleTo(0, b); t++)
            {
                w.Tick();
                memory.Observe(w.Sim, 0);
            }
            Assert.That(memory.IsSeen(b) && memory.IsKnown(b), Is.True);
            Assert.That(memory.IsKnown(a), Is.False, "un ami n'est jamais mémorisé");
            Assert.That(memory.Opacity(b, w.Sim.CurrentTick), Is.EqualTo(Fix.One), "vu : pleine opacité");
            FVec2 seenAt = w.Sim.Soldiers.PositionOf(b);
            EarthWall(map, 115, 80, 120); // l'ennemi passe derrière un mur, puis s'éloigne
            w.Sim.Soldiers.SetPosition(b, Cell(130, 110));
            for (int t = 0; t < 200 && w.Sim.Visibility!.IsVisibleTo(0, b); t++)
            {
                w.Tick();
                memory.Observe(w.Sim, 0);
            }
            Assert.That(memory.IsSeen(b), Is.False);
            Assert.That(memory.IsKnown(b), Is.True, "perdu de vue : position gardée");
            long lost = memory.LastSeenTick(b);
            Assert.That(seenAt, Is.Not.EqualTo(Cell(130, 110)));
            Assert.That(memory.PositionOf(b), Is.EqualTo(Cell(130, 110)), "dernière position tenue pour vue par le camp");
            Assert.That(lost, Is.LessThan(w.Sim.CurrentTick));
            w.Sim.Soldiers.SetPosition(b, Cell(300, 300));
            Fix previous = memory.Opacity(b, w.Sim.CurrentTick);
            Assert.That(previous, Is.LessThan(Fix.One));
            FVec2 remembered = memory.PositionOf(b);
            while (true)
            {
                w.Tick();
                memory.Observe(w.Sim, 0);
                Fix o = memory.Opacity(b, w.Sim.CurrentTick);
                if (w.Sim.CurrentTick - lost >= fadeTicks)
                {
                    Assert.That(o, Is.EqualTo(Fix.Zero));
                    Assert.That(memory.IsKnown(b), Is.False, "oublié au bout de l'estompage");
                    break;
                }
                Assert.That(o, Is.LessThan(previous).And.GreaterThan(Fix.Zero), $"s'estompe au tick {w.Sim.CurrentTick}");
                Assert.That(memory.PositionOf(b), Is.EqualTo(remembered), "jamais la position réelle d'un ennemi caché");
                previous = o;
            }
        }

        [Test]
        public void EnemyMemory_CopiesThreats_ForgetsTheDead_NoAllocation()
        {
            var w = new World();
            w.Add(Cell(100, 100), 0, FireMode.HoldFire);
            int b = w.Add(Cell(130, 100), 1, FireMode.HoldFire);
            int c = w.Add(Cell(100, 130), 1, FireMode.HoldFire);
            w.Sim.Soldiers.SetPosture(c, Posture.Prone);
            var memory = new EnemyMemory(w.Sim.Soldiers.Capacity, 100);
            for (int t = 0; t < 200 && !(w.Sim.Visibility!.IsVisibleTo(0, b) && w.Sim.Visibility.IsVisibleTo(0, c)); t++)
            {
                w.Tick();
                memory.Observe(w.Sim, 0);
            }
            var positions = new FVec2[4];
            var postures = new Posture[4];
            Assert.That(memory.CopyThreats(positions, postures), Is.EqualTo(2));
            Assert.That(positions[0], Is.EqualTo(w.Sim.Soldiers.PositionOf(b)), "par indice croissant");
            Assert.That(postures[1], Is.EqualTo(Posture.Prone));
            Assert.That(memory.CopyThreats(positions.AsSpan(0, 1), postures.AsSpan(0, 1)), Is.EqualTo(1), "plafond de la copie");
            w.Sim.Soldiers.SetState(b, SoldierState.Dead);
            memory.Observe(w.Sim, 0);
            Assert.That(memory.IsKnown(b), Is.False, "mort : plus une menace");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 50; k++)
            {
                memory.Observe(w.Sim, 0);
                memory.CopyThreats(positions, postures);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, "aucune allocation par image");
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyMemory(4, 0));
        }

        [Test]
        public void Settings_LoadedFromData_TextsInFrenchAndEnglish()
        {
            LegibilitySettings s = Settings();
            Assert.That(s.MemoryFadeSeconds, Is.GreaterThan(0));
            Assert.That(s.MemoryFadeTicks, Is.EqualTo(s.MemoryFadeSeconds * SoldierMovement.TicksPerSecond));
            Assert.That(s.PathSampleM, Is.GreaterThan(Fix.Zero));
            Assert.That(s.PathMaxSamples, Is.GreaterThanOrEqualTo(2));
            Assert.That(s.GaugeLow, Is.Not.EqualTo(s.GaugeHigh));
            Assert.That(s.PathHidden, Is.Not.EqualTo(s.PathExposed));
            foreach (string language in new[] { "fr", "en" })
            {
                LocalizationTable table = Loc(language);
                foreach (string key in LegibilityText.Keys)
                {
                    Assert.That(table.TryGet(key, out string text) && !string.IsNullOrWhiteSpace(text), Is.True, $"{language} : {key}");
                }
            }
            Assert.That(s.GaugeColor(Fix.Zero), Is.EqualTo(s.GaugeLow));
            Assert.That(s.GaugeColor(Fix.One), Is.EqualTo(s.GaugeHigh));
        }

        private static LocalizationTable Loc(string language)
        {
            var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (!File.Exists(Path.Combine(root.FullName, "CLAUDE.md")))
            {
                root = root.Parent!;
            }
            string dir = Path.Combine(root.FullName, "data", "loc", language);
            string[] files = Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
            var utf8 = new UTF8Encoding(false, true);
            return LocalizationTable.Load(new StrictJsonReader(), language, files, files.Select(f => utf8.GetString(File.ReadAllBytes(f))).ToArray());
        }

        private sealed class World
        {
            public World(TacticalMap? map = null)
            {
                map ??= NavigationTests.Grass();
                Weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: Weapons,
                    seed: 9, morale: MoraleTests.Rules());
            }

            public InfantrySimulation Sim { get; }

            public DataRegistry<WeaponDefinition> Weapons { get; }

            public WeaponDefinition Kar98k => Weapons[Weapons.IndexOf(Kar)];

            public int Add(FVec2 at, int side, FireMode mode = FireMode.FireAtWill)
            {
                int i = Sim.Soldiers.Add(1, side, 0, at, Fix.Zero, 100);
                Sim.Visibility!.SetSide(i, side);
                Sim.Fire!.SetWeapon(i, Weapons.IndexOf(Kar));
                Sim.Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }

            public void Tick() => Sim.Tick(ReadOnlySpan<Command>.Empty);
        }
    }
}
