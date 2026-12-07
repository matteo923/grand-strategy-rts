// T-S2-05 : tests d'acceptation du rendu de terrain, écrits depuis la spécification du ticket : maillage par blocs de
// 64×64 avec niveaux de détail, mélange par type de sol, décors instanciés sur GPU (lots), plan d'eau, style lu dans
// data/. Ils portent sur la partie sans Unity de Game.Presentation (unity/Assets/Game.Presentation/Terrain/Core),
// compilée ici ; l'affichage lui-même est prouvé par la capture du job CI unity.
using System;
using System.IO;
using System.Threading.Tasks;
using Core.Data;
using Game.Presentation.Terrain;
using NUnit.Framework;
using Sim.Tactical.Map;
using Sim.Tactical.MapGen;

namespace Tests.Unit
{
    [TestFixture]
    public class TerrainRenderTests
    {
        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
            {
                dir = dir.Parent;
            }
            Assert.That(dir, Is.Not.Null, "racine du dépôt introuvable");
            string[] all = new string[parts.Length + 1];
            all[0] = dir!.FullName;
            Array.Copy(parts, 0, all, 1, parts.Length);
            return File.ReadAllText(Path.Combine(all));
        }

        private static TerrainStyle Style(string? find = null, string? replace = null)
        {
            string text = RepoFile("data", "base", "render", "terrain_style.json");
            if (find != null)
            {
                Assert.That(text, Does.Contain(find));
                text = text.Replace(find, replace);
            }
            return TerrainStyle.Load(new StrictJsonReader(), text, "terrain_style.json");
        }

        private static TacticalMap Flat(int width, int heightCm, GroundType ground)
        {
            var map = new TacticalMap(width, width);
            map.Heights.Fill(heightCm);
            map.Grounds.Fill(ground);
            return map;
        }

        private static float Y(ChunkMesh m, int v) => m.Positions[v * 3 + 1];

        private static float Weight(ChunkMesh m, int v, GroundType g) => m.Weights[v * TerrainMesher.WeightStride + (int)g];

        // --- Style ----------------------------------------------------------------------------------------------

        [Test]
        public void Load_Depot_StyleComplet()
        {
            TerrainStyle style = Style();
            Assert.That(style.LodCount, Is.EqualTo(4));
            Assert.That(style.TreePropId, Is.EqualTo("prop.tree_deciduous"));
            Assert.That(style.GroundColor(GroundType.Grass), Is.Not.EqualTo(style.GroundColor(GroundType.Road)));
            Assert.That(style.SkirtM, Is.EqualTo(3f));
            float len = MathF.Sqrt(style.SunDirection[0] * style.SunDirection[0] + style.SunDirection[1] * style.SunDirection[1]
                + style.SunDirection[2] * style.SunDirection[2]);
            Assert.That(len, Is.EqualTo(1f).Within(1e-5f), "direction du soleil normalisée");
        }

        [Test]
        public void Load_SolManquant_ErreurAvecPosition()
        {
            var e = Assert.Throws<JsonDataException>(() =>
                Style(",\n    {\"ground\": \"cobblestone\", \"color\": [110, 110, 120]}", ""));
            Assert.That(e!.Detail, Does.Contain("cobblestone"));
        }

        [Test]
        public void Load_SolEnDouble_Erreur()
        {
            Assert.Throws<JsonDataException>(() => Style("\"ground\": \"road\"", "\"ground\": \"grass\""));
        }

        [Test]
        public void Load_TropDeNiveauxDeDetail_Erreur()
        {
            Assert.Throws<JsonDataException>(() => Style("[120, 240, 480]", "[120, 240, 480, 960]"));
            Assert.Throws<JsonDataException>(() => Style("[120, 240, 480]", "[240, 120]"));
        }

        // --- Blocs et niveaux de détail ----------------------------------------------------------------------------

        [Test]
        public void Chunks_Carte512_HuitBlocsDe64ParCote_Carte520_Neuf()
        {
            Assert.That(TerrainMesher.ChunkSize, Is.EqualTo(64));
            Assert.That(TerrainMesher.ChunksAlong(512), Is.EqualTo(8));
            Assert.That(TerrainMesher.ChunksAlong(520), Is.EqualTo(9));
        }

        [TestCase(0, 65)]
        [TestCase(1, 33)]
        [TestCase(2, 17)]
        [TestCase(3, 9)]
        public void BuildGround_ChaqueNiveau_PasDouble(int lod, int side)
        {
            TacticalMap map = Flat(512, 1000, GroundType.Grass);
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 1, 2, lod, mesh);
            int skirt = 4 * side;
            Assert.That(mesh.VertexCount, Is.EqualTo(side * side + skirt));
            Assert.That(mesh.IndexCount, Is.EqualTo((side - 1) * (side - 1) * 6 + 4 * (side - 1) * 6));
        }

        [Test]
        public void BuildGround_BlocPartiel_BordDeCarteAtteint()
        {
            TacticalMap map = Flat(520, 0, GroundType.Grass);
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 8, 8, 3, mesh); // 8 m de large, pas de 8 m
            float maxX = 0;
            for (int v = 0; v < mesh.VertexCount; v++)
            {
                maxX = MathF.Max(maxX, mesh.Positions[v * 3]);
            }
            Assert.That(maxX, Is.EqualTo(520f));
            Assert.That(mesh.VertexCount, Is.EqualTo(2 * 2 + 4 * 2));
        }

        [Test]
        public void BuildGround_HauteurEnMetres_RepereXzDeLaCarte()
        {
            TacticalMap map = Flat(512, 250, GroundType.Grass);
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 2, 3, 0, mesh);
            Assert.That(mesh.Positions[0], Is.EqualTo(128f));
            Assert.That(mesh.Positions[2], Is.EqualTo(192f));
            Assert.That(Y(mesh, 0), Is.EqualTo(2.5f));
            Assert.That(Y(mesh, 65 * 65), Is.EqualTo(2.5f - 3f), "jupe abaissée de skirt_cm");
            Assert.That(mesh.Normals[1], Is.EqualTo(1f).Within(1e-6f), "normale verticale sur terrain plat");
        }

        [Test]
        public void BuildGround_BordCommun_MemesHauteursDansLesDeuxBlocs()
        {
            var map = new TacticalMap(512, 512);
            for (int i = 0; i < map.CellCount; i++)
            {
                map.Heights[i] = (i * 7919) % 3000;
            }
            TerrainStyle style = Style();
            ChunkMesh left = TerrainMesher.CreateGroundBuffer(), right = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, style, 0, 0, 1, left);
            TerrainMesher.BuildGround(map, style, 1, 0, 1, right);
            for (int j = 0; j < 33; j++)
            {
                Assert.That(left.Positions[(j * 33 + 32) * 3], Is.EqualTo(64f));
                Assert.That(right.Positions[(j * 33) * 3], Is.EqualTo(64f));
                Assert.That(Y(left, j * 33 + 32), Is.EqualTo(Y(right, j * 33)), $"rangée {j}");
            }
        }

        [Test]
        public void BuildGround_Triangles_DansLesBornesEtFaceAuCiel()
        {
            TacticalMap map = Flat(512, 0, GroundType.Grass);
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 0, 0, 0, mesh);
            for (int k = 0; k < mesh.IndexCount; k++)
            {
                Assert.That(mesh.Indices[k], Is.InRange(0, mesh.VertexCount - 1));
            }
            // Premier triangle de la surface : sens horaire vu du dessus (convention d'Unity, y vers le haut).
            int a = mesh.Indices[0], b = mesh.Indices[1], c = mesh.Indices[2];
            float abx = mesh.Positions[b * 3] - mesh.Positions[a * 3], abz = mesh.Positions[b * 3 + 2] - mesh.Positions[a * 3 + 2];
            float acx = mesh.Positions[c * 3] - mesh.Positions[a * 3], acz = mesh.Positions[c * 3 + 2] - mesh.Positions[a * 3 + 2];
            float crossY = abz * acx - abx * acz; // composante y de ab × ac
            Assert.That(crossY, Is.GreaterThan(0f));
        }

        // --- Mélange des sols ------------------------------------------------------------------------------------

        [Test]
        public void BuildGround_SolUniforme_PoidsUnSurCeSol()
        {
            TacticalMap map = Flat(512, 0, GroundType.Road);
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 0, 0, 0, mesh);
            for (int v = 0; v < mesh.VertexCount; v++)
            {
                Assert.That(Weight(mesh, v, GroundType.Road), Is.EqualTo(1f));
            }
        }

        [Test]
        public void BuildGround_LimiteEntreDeuxSols_MoitieMoitie_SommeUn()
        {
            TacticalMap map = Flat(512, 0, GroundType.Grass);
            for (int y = 0; y < 512; y++)
            {
                for (int x = 10; x < 512; x++)
                {
                    map.SetGround(x, y, GroundType.Mud);
                }
            }
            ChunkMesh mesh = TerrainMesher.CreateGroundBuffer();
            TerrainMesher.BuildGround(map, Style(), 0, 0, 0, mesh);
            int corner = 5 * 65 + 10; // sommet (10, 5), entre les cellules x = 9 (herbe) et x = 10 (boue)
            Assert.That(Weight(mesh, corner, GroundType.Grass), Is.EqualTo(0.5f));
            Assert.That(Weight(mesh, corner, GroundType.Mud), Is.EqualTo(0.5f));
            for (int v = 0; v < mesh.VertexCount; v++)
            {
                float sum = 0;
                for (int g = 0; g < TerrainMesher.WeightStride; g++)
                {
                    sum += mesh.Weights[v * TerrainMesher.WeightStride + g];
                }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-6f));
            }
        }

        // --- Hors du thread principal : déterministe, sans allocation ---------------------------------------------

        [Test]
        public void BuildGround_EnParallele_MemesSommetsQuEnSerie_SansAllocation()
        {
            DataRegistry<RegionProfile> profiles = RegionProfile.Load(new StrictJsonReader(),
                RepoFile("data", "base", "map", "region_profiles.json"), "region_profiles.json");
            TacticalMap map = MapGenerator.Generate(profiles[profiles.IndexOf("region_profile.hilly")], 1933).Map;
            TerrainStyle style = Style();
            int n = TerrainMesher.ChunksAlong(map.Width);
            var serial = new ChunkMesh[n * n];
            var parallel = new ChunkMesh[n * n];
            for (int c = 0; c < serial.Length; c++)
            {
                serial[c] = TerrainMesher.CreateGroundBuffer();
                parallel[c] = TerrainMesher.CreateGroundBuffer();
                TerrainMesher.BuildGround(map, style, c % n, c / n, 0, serial[c]);
            }
            Parallel.For(0, parallel.Length, c => TerrainMesher.BuildGround(map, style, c % n, c / n, 0, parallel[c]));
            for (int c = 0; c < serial.Length; c++)
            {
                Assert.That(parallel[c].Positions, Is.EqualTo(serial[c].Positions));
                Assert.That(parallel[c].Weights, Is.EqualTo(serial[c].Weights));
            }
            ChunkMesh water = TerrainMesher.CreateWaterBuffer();
            long before = GC.GetAllocatedBytesForCurrentThread();
            TerrainMesher.BuildGround(map, style, 3, 3, 2, serial[0]);
            TerrainMesher.BuildWater(map, style, 3, 3, water);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThanOrEqualTo(0));
        }

        // --- Plan d'eau -----------------------------------------------------------------------------------------

        [Test]
        public void BuildWater_SansEau_Vide_UneCellule_UnQuadAuDessusDuSol()
        {
            TacticalMap map = Flat(512, 500, GroundType.Grass);
            ChunkMesh water = TerrainMesher.CreateWaterBuffer();
            TerrainStyle style = Style();
            TerrainMesher.BuildWater(map, style, 0, 0, water);
            Assert.That(water.VertexCount, Is.Zero);
            map.SetGround(3, 4, GroundType.DeepWater);
            map.SetGround(5, 4, GroundType.ShallowWater);
            TerrainMesher.BuildWater(map, style, 0, 0, water);
            Assert.That(water.VertexCount, Is.EqualTo(8));
            Assert.That(water.IndexCount, Is.EqualTo(12));
            Assert.That(Y(water, 0), Is.EqualTo(5.2f).Within(1e-5f));
            Assert.That(water.Positions[0], Is.EqualTo(3f));
            Assert.That(water.Positions[2], Is.EqualTo(4f));
            Assert.That(water.Colors[0], Is.EqualTo(style.DeepWater.R / 255f));
            Assert.That(water.Colors[4 * 3], Is.EqualTo(style.ShallowWater.R / 255f));
            TerrainMesher.BuildWater(map, style, 1, 0, water);
            Assert.That(water.VertexCount, Is.Zero, "l'eau d'un bloc ne déborde pas sur le voisin");
        }

        // --- Niveaux de détail selon la distance ------------------------------------------------------------------

        [TestCase(0f, 0)]
        [TestCase(119.9f, 0)]
        [TestCase(120f, 1)]
        [TestCase(300f, 2)]
        [TestCase(5000f, 3)]
        public void Select_DistanceCroissante_NiveauCroissant(float distance, int expected)
        {
            Assert.That(LodPolicy.Select(Style().LodDistancesM, distance), Is.EqualTo(expected));
        }

        // --- Décors instanciés sur GPU ------------------------------------------------------------------------------

        [Test]
        public void SceneryInstances_ArbresEtMaisonsDuGenerateur_LotsDe1023AuPlus()
        {
            DataRegistry<RegionProfile> profiles = RegionProfile.Load(new StrictJsonReader(),
                RepoFile("data", "base", "map", "region_profiles.json"), "region_profiles.json");
            GeneratedMap gm = MapGenerator.Generate(profiles[profiles.IndexOf("region_profile.hilly")], 7);
            TerrainStyle style = Style();
            var trees = new InstanceSet();
            var houses = new InstanceSet();
            SceneryInstances.Build(gm, style, 1500, trees, houses);
            Assert.That(trees.Count, Is.EqualTo(gm.Trees.Length));
            Assert.That(houses.Count, Is.EqualTo(gm.Houses.Length / 4));
            Assert.That(trees.Count, Is.GreaterThan(InstanceSet.MaxBatch), "assez d'arbres pour plusieurs lots");
            int total = 0;
            for (int b = 0; b < trees.BatchCount; b++)
            {
                Assert.That(trees.BatchLength(b), Is.InRange(1, InstanceSet.MaxBatch));
                Assert.That(trees.BatchStart(b), Is.EqualTo(total));
                total += trees.BatchLength(b);
            }
            Assert.That(total, Is.EqualTo(trees.Count));
            int cell = gm.Trees[0];
            int x = cell % gm.Map.Width, y = cell / gm.Map.Width;
            Assert.That(trees.Get(0, InstanceSet.X), Is.EqualTo(x + 0.5f));
            Assert.That(trees.Get(0, InstanceSet.Z), Is.EqualTo(y + 0.5f));
            Assert.That(trees.Get(0, InstanceSet.Y), Is.EqualTo(gm.Map.Heights[cell] / 100f));
            Assert.That(trees.Get(0, InstanceSet.ScaleY), Is.EqualTo(15f));
            Assert.That(trees.Get(0, InstanceSet.ScaleX), Is.EqualTo(5f));
            Assert.That(houses.Get(0, InstanceSet.ScaleX), Is.EqualTo(gm.Houses[2]));
            Assert.That(houses.Get(0, InstanceSet.ScaleY), Is.EqualTo(6f));
        }
    }
}
