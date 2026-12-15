// T-S6-05 : tests d'acceptation de l'interface tactique, écrits depuis la roadmap (S6) avant le code : « panneau de l'escouade
// sélectionnée (icônes de soldats avec santé, munitions, suppression), barre d'ordres (arcs de tir, formations, comportements),
// objectifs et points de commandement en haut, mini-carte avec brouillard, fil d'événements ». Le modèle est sans Unity
// (Infantry/Core) : il lit la simulation sans l'écrire (hash inchangé) ; le texte visible vient de data/loc (FR et EN).
using System;
using System.IO;
using System.Linq;
using System.Text;
using Core.Data;
using Core.Math;
using Game.Presentation.Infantry;
using Game.Presentation.Terrain;
using NUnit.Framework;
using Sim.Tactical.Combat;
using Sim.Tactical.Map;
using Sim.Tactical.Units;

namespace Tests.Unit
{
    [TestFixture]
    public class TacticalHudTests
    {
        private const string Kar = "weapon.ger.kar98k";
        private const int MaxHp = 100;

        private static FVec2 Cell(int x, int y) => NavigationTests.Cell(x, y);

        internal static HudSettings Settings() => HudSettings.Load(new StrictJsonReader(),
            NavigationTests.RepoFile("data", "base", "render", "tactical_hud.json"), "tactical_hud.json");

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        public void Layout_FiveZones_InsideScreenAndDisjoint(int width, int height)
        {
            HudLayout layout = HudLayout.Compute(width, height, Settings());
            HudRect[] zones = { layout.TopBar, layout.Panel, layout.OrderBar, layout.Minimap, layout.Feed };
            foreach (HudRect r in zones)
            {
                Assert.That(r.Width > 0 && r.Height > 0 && r.X >= 0 && r.Y >= 0 && r.X + r.Width <= width && r.Y + r.Height <= height,
                    $"zone {r.X},{r.Y} {r.Width}×{r.Height} hors de l'écran");
            }
            for (int a = 0; a < zones.Length; a++)
            {
                for (int b = a + 1; b < zones.Length; b++)
                {
                    Assert.That(Overlap(zones[a], zones[b]), Is.False, $"zones {a} et {b} se chevauchent");
                }
            }
            Assert.That(layout.TopBar.Y, Is.EqualTo(0f), "objectifs et points de commandement en haut");
            Assert.That(layout.Contains(layout.Panel.X + 1, layout.Panel.Y + 1), Is.True);
            Assert.That(layout.Contains(width / 2f, height / 2f), Is.False, "le centre de l'écran reste à la carte");
        }

        [Test]
        public void Panel_OneIconPerSoldier_HealthAmmoSuppressionFromSimulation()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0), b = w.Add(Cell(102, 100), 0), enemy = w.Add(Cell(160, 100), 1);
            w.Sim.Soldiers.ApplyDamage(b, 40);
            var icons = new SoldierIcon[8];
            Fill(w, icons, out int n);
            Assert.That(n, Is.EqualTo(2), "escouade 0 : deux soldats, l'ennemi n'y est pas");
            Assert.That(icons[0].Soldier, Is.EqualTo(a));
            Assert.That(icons[0].HealthPercent, Is.EqualTo(100));
            Assert.That(icons[1].HealthPercent, Is.EqualTo(60));
            Assert.That(icons[0].AmmoPercent, Is.EqualTo(100), "chargeur plein au départ");
            bool dropped = false;
            for (int t = 0; t < 600 && !dropped; t++)
            {
                w.Sim.Tick(ReadOnlySpan<Core.Sim.Command>.Empty);
                Fill(w, icons, out n);
                int magazine = w.Kar98k.Magazine, ammo = w.Sim.Fire!.AmmoOf(a);
                Assert.That(icons[0].AmmoPercent, Is.EqualTo(ammo * 100 / magazine));
                Assert.That(icons[0].Suppression, Is.EqualTo(w.Sim.Fire.Morale!.SuppressionLevelOf(a)));
                dropped = icons[0].AmmoPercent < 100;
            }
            Assert.That(dropped, Is.True, "le tireur a vidé une partie de son chargeur");
            Assert.That(enemy, Is.EqualTo(2));
        }

        [Test]
        public void Panel_DeadAndControlled_Flagged_ReadOnly()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0), b = w.Add(Cell(102, 100), 0);
            w.Sim.Tick(new[] { DirectControl.Take(0, 0, 0, w.Uid(a)) });
            w.Sim.Soldiers.ApplyDamage(b, 1000);
            ulong before = w.Sim.Hash();
            var icons = new SoldierIcon[8];
            Fill(w, icons, out int n);
            Assert.That(w.Sim.Hash(), Is.EqualTo(before), "lecture seule");
            Assert.That(n, Is.EqualTo(2), "le mort garde son icône (grisée)");
            Assert.That(icons[0].Controlled && !icons[0].Dead, Is.True);
            Assert.That(icons[1].Dead && icons[1].HealthPercent == 0 && !icons[1].Controlled, Is.True);
        }

        [Test]
        public void OrderBar_ArcsFormationsBehaviours_AllLocalized()
        {
            Assert.That(Enumerable.Range(0, OrderBar.Count).Select(i => OrderBar.At(i).Group).Distinct().Count(), Is.EqualTo(3),
                "trois groupes : arcs de tir, formations, comportements");
            Assert.That(OrderBar.At(0).Action, Is.EqualTo(OrderAction.FireArc));
            Assert.That(OrderBar.At(0).Enabled, Is.False, "arcs de tir : ordre de T-S6-06, bouton présent mais grisé");
            for (int s = 0; s <= (int)FormationShape.Dispersed; s++)
            {
                Assert.That(Enumerable.Range(0, OrderBar.Count).Count(i => OrderBar.At(i).Formation == (FormationShape)s
                    && OrderBar.At(i).Group == OrderGroup.Formation), Is.EqualTo(1), $"formation {(FormationShape)s}");
            }
            foreach (OrderAction act in new[] { OrderAction.Hold, OrderAction.Garrison, OrderAction.Retreat, OrderAction.Follow,
                OrderAction.FireAtWill, OrderAction.ReturnFire, OrderAction.HoldFire, OrderAction.CoverSector })
            {
                Assert.That(Enumerable.Range(0, OrderBar.Count).Count(i => OrderBar.At(i).Action == act), Is.EqualTo(1), act.ToString());
            }
            LocalizationTable fr = Loc("fr"), en = Loc("en");
            var keys = Enumerable.Range(0, OrderBar.Count).Select(i => OrderBar.At(i).LabelKey)
                .Concat(Enum.GetValues(typeof(TacticalEventKind)).Cast<TacticalEventKind>().Select(TacticalEventFeed.KeyOf))
                .Concat(TacticalHudText.Keys);
            foreach (string key in keys)
            {
                Assert.That(fr.TryGet(key, out _) && en.TryGet(key, out _), Is.True, $"clé {key} absente de data/loc/fr ou en");
            }
        }

        [Test]
        public void Feed_FirstObservationSilent_ThenDeathsWoundsContactNewestFirst()
        {
            var w = new World();
            int a = w.Add(Cell(100, 100), 0, FireMode.HoldFire), b = w.Add(Cell(102, 100), 0, FireMode.HoldFire);
            int enemy = w.Add(Cell(130, 100), 1, FireMode.HoldFire);
            w.Add(Cell(104, 100), 0, FireMode.HoldFire); // trois soldats : un blessé ne cloue pas l'escouade (fraction 0,5)
            var feed = new TacticalEventFeed(16, 2, Settings().FeedCapacity);
            feed.Observe(w.Sim, 0);
            Assert.That(feed.Count, Is.Zero, "première lecture : état de référence, aucun événement");
            for (int t = 0; t < 200 && feed.Count == 0; t++)
            {
                w.Sim.Tick(ReadOnlySpan<Core.Sim.Command>.Empty);
                feed.Observe(w.Sim, 0);
            }
            Assert.That(feed.Count, Is.EqualTo(1));
            Assert.That(feed.Get(0).Kind, Is.EqualTo(TacticalEventKind.Contact), "ennemi repéré");
            w.Sim.Soldiers.SetState(b, SoldierState.Wounded);
            w.Sim.Soldiers.ApplyDamage(enemy, 1000);
            feed.Observe(w.Sim, 0);
            feed.Observe(w.Sim, 0);
            Assert.That(feed.Count, Is.EqualTo(3), "chaque changement ne compte qu'une fois");
            Assert.That(feed.Get(0).Kind, Is.EqualTo(TacticalEventKind.EnemyKilled), "plus récent d'abord ; à tick égal, ordre des indices");
            Assert.That(feed.Get(1).Kind, Is.EqualTo(TacticalEventKind.SoldierWounded));
            Assert.That(feed.Get(1).Squad, Is.EqualTo(0));
            w.Sim.Soldiers.ApplyDamage(a, 1000);
            feed.Observe(w.Sim, 0);
            Assert.That(feed.Get(0).Kind, Is.EqualTo(TacticalEventKind.SquadPinned), "deux sur trois hors de combat : escouade clouée");
            Assert.That(feed.Get(1).Kind, Is.EqualTo(TacticalEventKind.SoldierKilled));
            Assert.That(feed.Get(1).Tick, Is.EqualTo(w.Sim.CurrentTick));
        }

        [Test]
        public void Feed_FullRing_KeepsNewestOnly()
        {
            var w = new World();
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                w.Add(Cell(100 + (2 * i), 100), 0, FireMode.HoldFire);
            }
            var feed = new TacticalEventFeed(16, 2, 4);
            feed.Observe(w.Sim, 0);
            for (int i = 0; i < n; i++)
            {
                w.Sim.Soldiers.ApplyDamage(i, 1000);
                feed.Observe(w.Sim, 0);
            }
            Assert.That(feed.Count, Is.EqualTo(4));
            Assert.That(Enumerable.Range(0, 4).All(i => feed.Get(i).Kind == TacticalEventKind.SoldierKilled), Is.True);
        }

        [Test]
        public void Minimap_FogDarkSeenLight_HiddenEnemyAbsentVisibleEnemyDrawn()
        {
            var w = new World();
            HudSettings s = Settings();
            int a = w.Add(Cell(100, 100), 0, FireMode.HoldFire), near = w.Add(Cell(130, 100), 1, FireMode.HoldFire);
            int far = w.Add(Cell(400, 400), 1, FireMode.HoldFire);
            for (int t = 0; t < 200 && !w.Sim.Visibility!.IsVisibleTo(0, near); t++)
            {
                w.Sim.Tick(ReadOnlySpan<Core.Sim.Command>.Empty);
            }
            var fog = w.Sim.Visibility!.Fog;
            var rgba = new byte[fog.Width * fog.Height * 4];
            ulong before = w.Sim.Hash();
            MinimapRaster.Render(w.Sim, 0, null, s, rgba);
            Assert.That(w.Sim.Hash(), Is.EqualTo(before), "lecture seule");
            Assert.That(Pixel(rgba, fog, Cell(100, 140)), Is.EqualTo(s.MinimapSeen), "cellule vue, sans unité");
            Assert.That(Pixel(rgba, fog, Cell(300, 100)), Is.EqualTo(s.MinimapFog), "cellule dans le brouillard");
            Assert.That(Pixel(rgba, fog, w.Sim.Soldiers.PositionOf(a)), Is.EqualTo(s.MinimapFriend));
            Assert.That(Pixel(rgba, fog, w.Sim.Soldiers.PositionOf(near)), Is.EqualTo(s.MinimapEnemy), "ennemi repéré");
            Assert.That(Pixel(rgba, fog, w.Sim.Soldiers.PositionOf(far)), Is.EqualTo(s.MinimapFog), "ennemi caché : rien");
            var selection = new UnitSelection(3);
            selection.SelectMatching(0, new[] { 0, 1, 1 }, new[] { true, true, true }, false);
            MinimapRaster.Render(w.Sim, 0, selection, s, rgba);
            Assert.That(Pixel(rgba, fog, w.Sim.Soldiers.PositionOf(a)), Is.EqualTo(s.MinimapSelected));
        }

        private static void Fill(World w, SoldierIcon[] icons, out int n) =>
            n = SquadPanel.Fill(w.Sim, 0, MaxHp, w.Weapons, icons);

        private static bool Overlap(HudRect a, HudRect b) =>
            a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

        private static RgbColor Pixel(byte[] rgba, Sim.Tactical.Vision.FogOfWar fog, FVec2 p)
        {
            int cx = (int)p.X / fog.CellSize, cy = (int)p.Y / fog.CellSize, o = ((cy * fog.Width) + cx) * 4;
            return new RgbColor(rgba[o], rgba[o + 1], rgba[o + 2]);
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
            public World()
            {
                TacticalMap map = NavigationTests.Grass();
                Weapons = FireControlTests.Weapons();
                Sim = new InfantrySimulation(map, new DerivedLayers(map, null, null), Array.Empty<byte>(), NavigationTests.Movement(), 16,
                    orders: OrderTests.Rules(), visibility: VisibilityTests.Rules(), combat: FireControlTests.Rules(), weapons: Weapons,
                    seed: 9, morale: MoraleTests.Rules(), directControl: DirectControlTests.Rules());
            }

            public InfantrySimulation Sim { get; }

            public DataRegistry<WeaponDefinition> Weapons { get; }

            public WeaponDefinition Kar98k => Weapons[Weapons.IndexOf(Kar)];

            public int Uid(int soldier) => Sim.Soldiers.UidOf(soldier);

            public int Add(FVec2 at, int squad, FireMode mode = FireMode.FireAtWill)
            {
                int i = Sim.Soldiers.Add(1, squad, 0, at, Fix.Zero, MaxHp);
                Sim.Visibility!.SetSide(i, squad);
                Sim.Fire!.SetWeapon(i, Weapons.IndexOf(Kar));
                Sim.Fire.SetMode(i, mode, FVec2.Zero);
                return i;
            }
        }
    }
}
