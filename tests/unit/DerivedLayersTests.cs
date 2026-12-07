// T-S2-04 : tests d'acceptation des calques dérivés, écrits depuis la spécification du ticket : pente, couverture par
// cellule, obstacles à la vue, recalcul par zones sales de 32×32. Pente en pour cent : écart de hauteur en cm pour 1 m.
// Types de décors et de bâtiments de test : voir PropDataTests (mur : couverture lourde, bloque le passage ; buisson :
// couverture légère, bloque la vue ; poteau : rien ; maison 8 m × 6 m, mur du rez-de-chaussée en segment 0).
using System;
using Core.Data;
using Core.Math;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.Props;

namespace Tests.Unit
{
    [TestFixture]
    public class DerivedLayersTests
    {
        private static readonly DataRegistry<PropDefinition> PropTypes =
            PropDefinition.Load(new StrictJsonReader(), PropDataTests.Props, "props.json");

        private static readonly DataRegistry<BuildingDefinition> BuildingTypes =
            BuildingDefinition.Load(new StrictJsonReader(), PropDataTests.Buildings, "buildings.json");

        private static FVec2 At(int x, int y) => new FVec2((Fix)x, (Fix)y);

        private static FVec2 CellCentre(int x, int y) => new FVec2((Fix)x + Fix.FromRatio(1, 2), (Fix)y + Fix.FromRatio(1, 2));

        private static void Fill(TacticalMap map, Func<int, int, int> heightCm)
        {
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    map.Heights[y * map.Width + x] = heightCm(x, y);
                }
            }
        }

        [Test]
        public void Pente_CartePlate_ZeroPartout()
        {
            var layers = new DerivedLayers(new TacticalMap(512, 512), null, null);
            foreach (ushort s in layers.Slopes)
            {
                Assert.That(s, Is.Zero);
            }
        }

        [Test]
        public void Pente_PlanIncline_PourcentExactJusqueSurLesBords()
        {
            var map = new TacticalMap(512, 600);
            Fill(map, (x, y) => 30 * x + 40 * y); // 30 % vers l'est, 40 % vers le nord : 50 % en tout
            var layers = new DerivedLayers(map, null, null);
            Assert.That(layers.SlopeAt(100, 100), Is.EqualTo(50));
            Assert.That(layers.SlopeAt(0, 0), Is.EqualTo(50));
            Assert.That(layers.SlopeAt(511, 599), Is.EqualTo(50));
            Assert.That(layers.SlopeAt(0, 300), Is.EqualTo(50));
        }

        [Test]
        public void Pente_Falaise_Saturee()
        {
            var map = new TacticalMap(512, 512);
            Fill(map, (x, y) => x < 256 ? 0 : 2_000_000_000);
            var layers = new DerivedLayers(map, null, null);
            Assert.That(layers.SlopeAt(256, 10), Is.EqualTo(ushort.MaxValue));
            Assert.That(layers.SlopeAt(10, 10), Is.Zero);
        }

        [Test]
        public void Couverture_DecorsPoses_NiveauMaximalDeLaCelluleEtObstaclesDuType()
        {
            var map = new TacticalMap(512, 512);
            var props = new PropLayer(PropTypes, 8);
            props.Add(PropTypes.IndexOf("prop.bush"), CellCentre(10, 10), Fix.Zero);
            props.Add(PropTypes.IndexOf("prop.wall"), CellCentre(10, 10), Fix.Zero);
            props.Add(PropTypes.IndexOf("prop.bush"), CellCentre(20, 10), Fix.Zero);
            props.Add(PropTypes.IndexOf("prop.post"), CellCentre(30, 10), Fix.Zero);
            var layers = new DerivedLayers(map, props, null);

            Assert.That(layers.CoverAt(10, 10), Is.EqualTo(CoverLevel.Heavy));
            Assert.That(layers.BlockersAt(10, 10), Is.EqualTo(BlockerFlags.Vision | BlockerFlags.Movement));
            Assert.That(layers.CoverAt(20, 10), Is.EqualTo(CoverLevel.Light));
            Assert.That(layers.BlockersAt(20, 10), Is.EqualTo(BlockerFlags.Vision));
            Assert.That(layers.CoverAt(30, 10), Is.EqualTo(CoverLevel.None));
            Assert.That(layers.BlockersAt(30, 10), Is.EqualTo(BlockerFlags.None));
            Assert.That(layers.CoverAt(11, 10), Is.EqualTo(CoverLevel.None));
        }

        [Test]
        public void Obstacles_CalqueDeLaCarte_Conserves()
        {
            var map = new TacticalMap(512, 512);
            map.SetBlockers(5, 6, BlockerFlags.Vision);
            var layers = new DerivedLayers(map, null, null);
            Assert.That(layers.BlockersAt(5, 6), Is.EqualTo(BlockerFlags.Vision));
            Assert.That(layers.BlockersAt(6, 6), Is.EqualTo(BlockerFlags.None));
        }

        [Test]
        public void Batiment_Emprise_BloqueeEtCouvertureLourde()
        {
            var buildings = new BuildingLayer(BuildingTypes, 2);
            buildings.Add(0, At(100, 100), Fix.Zero); // 8 m × 6 m : x 100..107, y 100..105
            var layers = new DerivedLayers(new TacticalMap(512, 512), null, buildings);
            for (int y = 98; y <= 108; y++)
            {
                for (int x = 98; x <= 110; x++)
                {
                    bool inside = x >= 100 && x <= 107 && y >= 100 && y <= 105;
                    Assert.That(layers.CoverAt(x, y), Is.EqualTo(inside ? CoverLevel.Heavy : CoverLevel.None), $"({x}, {y})");
                    Assert.That(layers.BlockersAt(x, y),
                        Is.EqualTo(inside ? BlockerFlags.Vision | BlockerFlags.Movement : BlockerFlags.None), $"({x}, {y})");
                }
            }
        }

        [Test]
        public void Batiment_TourneDUnQuartDeTour_EmpriseTournee()
        {
            var buildings = new BuildingLayer(BuildingTypes, 2);
            buildings.Add(0, At(100, 100), Fix.HalfPi); // largeur vers le nord, profondeur vers l'ouest : x 94..99, y 100..107
            var layers = new DerivedLayers(new TacticalMap(512, 512), null, buildings);
            int blocked = 0;
            for (int y = 90; y <= 115; y++)
            {
                for (int x = 85; x <= 110; x++)
                {
                    bool inside = x >= 94 && x <= 99 && y >= 100 && y <= 107;
                    Assert.That(layers.CoverAt(x, y), Is.EqualTo(inside ? CoverLevel.Heavy : CoverLevel.None), $"({x}, {y})");
                    blocked += layers.BlockersAt(x, y) != BlockerFlags.None ? 1 : 0;
                }
            }
            Assert.That(blocked, Is.EqualTo(48));
        }

        [Test]
        public void Zones_Carte512_SeizeParSeize_CarteNonMultipleArrondieAuDessus()
        {
            var a = new DerivedLayers(new TacticalMap(512, 512), null, null);
            Assert.That((a.ZonesX, a.ZonesY, a.ZoneCount), Is.EqualTo((16, 16, 256)));
            Assert.That(DerivedLayers.ZoneSize, Is.EqualTo(32));
            var b = new DerivedLayers(new TacticalMap(1000, 520), null, null);
            Assert.That((b.ZonesX, b.ZonesY), Is.EqualTo((32, 17)));
            Assert.That(b.DirtyZoneCount, Is.Zero, "le constructeur calcule tout");
        }

        [Test]
        public void MarkCellDirty_CelluleInterieure_UneZone_CoinDeZone_QuatreZones()
        {
            var layers = new DerivedLayers(new TacticalMap(512, 512), null, null);
            layers.MarkCellDirty(48, 48);
            Assert.That(layers.DirtyZoneCount, Is.EqualTo(1));
            Assert.That(layers.IsZoneDirty(1, 1), Is.True);
            Assert.That(layers.RecomputeDirty(), Is.EqualTo(1));
            Assert.That(layers.DirtyZoneCount, Is.Zero);

            layers.MarkCellDirty(32, 63); // la pente des voisins (31, y) et (x, 64) change aussi
            Assert.That(layers.DirtyZoneCount, Is.EqualTo(4));
            Assert.That(layers.IsZoneDirty(0, 1) && layers.IsZoneDirty(1, 1) && layers.IsZoneDirty(0, 2) && layers.IsZoneDirty(1, 2));
            layers.MarkCellDirty(0, 0);
            layers.MarkCellDirty(511, 511);
            Assert.That(layers.DirtyZoneCount, Is.EqualTo(6));
            Assert.That(layers.RecomputeDirty(), Is.EqualTo(6));
        }

        [Test]
        public void RecomputeDirty_ZoneNonMarquee_PasRecalculee()
        {
            var map = new TacticalMap(512, 512);
            var layers = new DerivedLayers(map, null, null);
            map.SetHeight(100, 100, 500);
            map.SetHeight(200, 200, 500);
            layers.MarkCellDirty(100, 100);
            layers.RecomputeDirty();
            Assert.That(layers.SlopeAt(101, 100), Is.EqualTo(250));
            Assert.That(layers.SlopeAt(201, 200), Is.Zero, "zone propre : calque inchangé");
        }

        [Test]
        public void DecorDetruit_ZoneMarquee_CouvertureEtObstaclesRetires()
        {
            var map = new TacticalMap(512, 512);
            var props = new PropLayer(PropTypes, 4);
            int bush = props.Add(PropTypes.IndexOf("prop.bush"), CellCentre(40, 70), Fix.Zero);
            var layers = new DerivedLayers(map, props, null);
            props.ApplyDamage(bush, 1000);
            Assert.That(layers.CoverAt(40, 70), Is.EqualTo(CoverLevel.Light), "pas encore marqué");
            layers.MarkPropDirty(bush);
            Assert.That(layers.DirtyZoneCount, Is.EqualTo(1));
            layers.RecomputeDirty();
            Assert.That(layers.CoverAt(40, 70), Is.EqualTo(CoverLevel.None));
            Assert.That(layers.BlockersAt(40, 70), Is.EqualTo(BlockerFlags.None));
        }

        [Test]
        public void BatimentMurDuRezDetruit_EmpriseLiberee()
        {
            var buildings = new BuildingLayer(BuildingTypes, 2);
            int house = buildings.Add(0, At(34, 34), Fix.Zero); // x 34..41, y 34..39 : zone (1, 1) seulement
            var layers = new DerivedLayers(new TacticalMap(512, 512), null, buildings);
            buildings.ApplySegmentDamage(house, 3, 10_000); // toit : le mur du rez tient encore
            layers.MarkBuildingDirty(house);
            Assert.That(layers.DirtyZoneCount, Is.EqualTo(1), "emprise dans la seule zone (1, 1)");
            layers.RecomputeDirty();
            Assert.That(layers.CoverAt(37, 36), Is.EqualTo(CoverLevel.Heavy));
            buildings.ApplySegmentDamage(house, 0, 10_000); // mur du rez : celui de l'étage, encore debout, ne compte pas
            Assert.That(buildings.IsSegmentDestroyed(house, 1), Is.False);
            layers.MarkBuildingDirty(house);
            layers.RecomputeDirty();
            Assert.That(layers.CoverAt(37, 36), Is.EqualTo(CoverLevel.None));
            Assert.That(layers.BlockersAt(37, 36), Is.EqualTo(BlockerFlags.None));
        }

        [Test]
        public void RecalculIncremental_EditionsAleatoires_IdentiqueAuRecalculComplet()
        {
            var rng = new Pcg32(2026, 4);
            var map = new TacticalMap(544, 512);
            Fill(map, (x, y) => (x * 7 + y * 13) % 300);
            var props = new PropLayer(PropTypes, 400);
            for (int i = 0; i < 400; i++)
            {
                props.Add((int)rng.NextUInt(3), CellCentre((int)rng.NextUInt(544), (int)rng.NextUInt(512)), Fix.Zero);
            }
            var buildings = new BuildingLayer(BuildingTypes, 20);
            for (int i = 0; i < 20; i++)
            {
                Fix angle = Fix.FromRatio(rng.NextUInt(628), 100);
                buildings.Add(0, At(20 + (int)rng.NextUInt(500), 20 + (int)rng.NextUInt(470)), angle);
            }
            var incremental = new DerivedLayers(map, props, buildings);
            for (int step = 0; step < 300; step++)
            {
                switch (rng.NextUInt(4))
                {
                    case 0:
                        int x = (int)rng.NextUInt(544), y = (int)rng.NextUInt(512);
                        map.SetHeight(x, y, (int)rng.NextUInt(5000));
                        incremental.MarkCellDirty(x, y);
                        break;
                    case 1:
                        int p = (int)rng.NextUInt(400);
                        props.ApplyDamage(p, (int)rng.NextUInt(500));
                        incremental.MarkPropDirty(p);
                        break;
                    case 2:
                        int b = (int)rng.NextUInt(20);
                        buildings.ApplySegmentDamage(b, (int)rng.NextUInt(4), (int)rng.NextUInt(1000));
                        incremental.MarkBuildingDirty(b);
                        break;
                    default:
                        int bx = (int)rng.NextUInt(544), by = (int)rng.NextUInt(512);
                        map.SetBlockers(bx, by, (BlockerFlags)rng.NextUInt(4));
                        incremental.MarkCellDirty(bx, by);
                        break;
                }
                if (step % 37 == 0)
                {
                    incremental.RecomputeDirty();
                }
            }
            incremental.RecomputeDirty();
            var full = new DerivedLayers(map, props, buildings);
            Assert.That(Same(incremental.Slopes, full.Slopes), Is.True, "pente");
            Assert.That(Same(incremental.Cover, full.Cover), Is.True, "couverture");
            Assert.That(Same(incremental.Blockers, full.Blockers), Is.True, "obstacles");
            Assert.That(Hash(incremental), Is.EqualTo(Hash(full)));
        }

        [Test]
        public void Hash_MemesEntrees_MemeHash_CalqueDifferent_HashDifferent()
        {
            var map = new TacticalMap(512, 512);
            Fill(map, (x, y) => x * 3);
            ulong a = Hash(new DerivedLayers(map, null, null));
            ulong b = Hash(new DerivedLayers(map, null, null));
            map.SetBlockers(1, 1, BlockerFlags.Vision);
            ulong c = Hash(new DerivedLayers(map, null, null));
            Assert.That(a, Is.EqualTo(b));
            Assert.That(c, Is.Not.EqualTo(a));
        }

        [Test]
        public void RecomputeDirty_ApresChauffe_AucuneAllocation()
        {
            var map = new TacticalMap(512, 512);
            var props = new PropLayer(PropTypes, 100);
            for (int i = 0; i < 100; i++)
            {
                props.Add(i % 3, CellCentre(i * 5, i * 3), Fix.Zero);
            }
            var buildings = new BuildingLayer(BuildingTypes, 4);
            buildings.Add(0, At(200, 200), Fix.FromRatio(1, 3));
            var layers = new DerivedLayers(map, props, buildings);
            layers.MarkBuildingDirty(0);
            layers.RecomputeDirty();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                map.SetHeight(i * 9, i * 7, i);
                layers.MarkCellDirty(i * 9, i * 7);
                layers.MarkPropDirty(i);
                layers.MarkBuildingDirty(0);
                layers.RecomputeDirty();
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Marquage_HorsCarteOuIndiceInconnu_Refuse()
        {
            var layers = new DerivedLayers(new TacticalMap(512, 512), new PropLayer(PropTypes, 1), null);
            Assert.Throws<ArgumentOutOfRangeException>(() => layers.MarkCellDirty(512, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => layers.MarkPropDirty(0));
            Assert.Throws<InvalidOperationException>(() => layers.MarkBuildingDirty(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => layers.IsZoneDirty(16, 0));
        }

        private static bool Same<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(a[i], b[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static ulong Hash(DerivedLayers layers)
        {
            var h = new StateHasher();
            layers.WriteHash(h);
            return h.Digest();
        }
    }
}
