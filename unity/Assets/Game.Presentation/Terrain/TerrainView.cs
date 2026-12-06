using System;
using System.Threading.Tasks;
using Sim.Tactical.MapGen;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Affichage d'une carte tactique (T-S2-05). Les maillages de tous les blocs et niveaux de détail sont calculés hors
    /// du thread principal (<see cref="Task.Run(Action)"/> puis <see cref="Parallel"/>, code pur de
    /// <see cref="TerrainMesher"/>), puis envoyés à Unity sur le thread principal. Chaque bloc prend le niveau de détail
    /// de sa distance à la caméra (<see cref="LodPolicy"/>) ; arbres et maisons sont dessinés par instanciation GPU
    /// (<c>CommandBuffer.DrawMeshInstanced</c>, lots de 1 023). Lecture seule : rien ici ne modifie la simulation.
    /// </summary>
    public sealed class TerrainView : MonoBehaviour
    {
        private const string GroundShader = "GSR/Ground";
        private const string FlatShader = "GSR/Flat";

        private TerrainStyle _style;
        private Camera _camera;
        private Task<Baked> _baking;
        private Chunk[] _chunks;
        private Material _ground;
        private Material _flat;
        private Texture2DArray _textures;
        private Mesh _cone;
        private Mesh _box;
        private CommandBuffer _scenery;
        private readonly InstanceSet _trees = new InstanceSet();
        private readonly InstanceSet _houses = new InstanceSet();

        /// <summary>Vrai quand les maillages sont dans Unity.</summary>
        public bool IsReady => _chunks != null;

        /// <summary>
        /// Lance le calcul des maillages de <paramref name="map"/> ; <paramref name="wait"/> : attend et affiche tout de
        /// suite (capture en mode batch, hors boucle de jeu), sinon l'envoi se fait dans un <c>Update</c> ultérieur.
        /// </summary>
        public void Show(GeneratedMap map, TerrainStyle style, int treeHeightCm, Camera camera, bool wait)
        {
            Release(true);
            _style = style;
            _camera = camera;
            Shader.SetGlobalVector("_GsrSunDir", new Vector4(style.SunDirection[0], style.SunDirection[1], style.SunDirection[2], 0f));
            Shader.SetGlobalFloat("_GsrAmbient", style.Ambient);
            SceneryInstances.Build(map, style, treeHeightCm, _trees, _houses);
            _baking = Task.Run(() => Bake(map, style));
            if (wait)
            {
                Upload(_baking.Result);
            }
        }

        private void Update()
        {
            if (_baking == null || !_baking.IsCompleted || IsReady)
            {
                return;
            }
            if (_baking.IsFaulted)
            {
                Debug.LogException(_baking.Exception);
                _baking = null;
                return;
            }
            Upload(_baking.Result);
        }

        private void LateUpdate() => SelectLods(_camera != null ? _camera : Camera.main);

        private void OnDestroy() => Release(false); // les enfants partent avec l'objet

        private static Baked Bake(GeneratedMap map, TerrainStyle style)
        {
            int nx = TerrainMesher.ChunksAlong(map.Map.Width), ny = TerrainMesher.ChunksAlong(map.Map.Height);
            var baked = new Baked { ChunksX = nx, Ground = new MeshArrays[nx * ny][], Water = new MeshArrays[nx * ny] };
            Parallel.For(0, nx * ny,
                () => (TerrainMesher.CreateGroundBuffer(), TerrainMesher.CreateWaterBuffer()),
                (c, _, buffers) =>
                {
                    var lods = new MeshArrays[style.LodCount];
                    for (int lod = 0; lod < lods.Length; lod++)
                    {
                        TerrainMesher.BuildGround(map.Map, style, c % nx, c / nx, lod, buffers.Item1);
                        lods[lod] = MeshArrays.From(buffers.Item1);
                    }
                    baked.Ground[c] = lods;
                    TerrainMesher.BuildWater(map.Map, style, c % nx, c / nx, buffers.Item2);
                    baked.Water[c] = buffers.Item2.VertexCount > 0 ? MeshArrays.From(buffers.Item2) : null;
                    return buffers;
                },
                _ => { });
            return baked;
        }

        private void Upload(Baked baked)
        {
            _ground = new Material(Find(GroundShader));
            _textures = GroundTextures.Create(_style);
            _ground.SetTexture("_Grounds", _textures);
            _ground.SetFloat("_TileM", _style.TextureTileM);
            _flat = new Material(Find(FlatShader)) { enableInstancing = true };
            _chunks = new Chunk[baked.Ground.Length];
            for (int c = 0; c < _chunks.Length; c++)
            {
                var chunk = new Chunk { Lods = new Mesh[baked.Ground[c].Length] };
                for (int lod = 0; lod < chunk.Lods.Length; lod++)
                {
                    chunk.Lods[lod] = baked.Ground[c][lod].ToMesh($"Bloc {c % baked.ChunksX},{c / baked.ChunksX} LOD{lod}");
                }
                chunk.Centre = chunk.Lods[0].bounds.center;
                chunk.Filter = Child($"Bloc {c % baked.ChunksX},{c / baked.ChunksX}", chunk.Lods[0], _ground);
                if (baked.Water[c] != null)
                {
                    chunk.Water = baked.Water[c].ToMesh($"Eau {c % baked.ChunksX},{c / baked.ChunksX}");
                    Child($"Eau {c % baked.ChunksX},{c / baked.ChunksX}", chunk.Water, _flat);
                }
                _chunks[c] = chunk;
            }
            BuildScenery();
            SelectLods(_camera != null ? _camera : Camera.main);
        }

        private void SelectLods(Camera camera)
        {
            if (!IsReady || camera == null)
            {
                return;
            }
            Vector3 eye = camera.transform.position;
            foreach (Chunk chunk in _chunks)
            {
                int lod = LodPolicy.Select(_style.LodDistancesM, Vector3.Distance(eye, chunk.Centre));
                if (lod != chunk.Lod)
                {
                    chunk.Lod = lod;
                    chunk.Filter.sharedMesh = chunk.Lods[lod];
                }
            }
        }

        private void BuildScenery()
        {
            _cone = SilhouetteMeshes.Cone();
            _box = SilhouetteMeshes.Box();
            _scenery = new CommandBuffer { name = "Décors instanciés" };
            Draw(_trees, _cone, _style.TreeColor);
            Draw(_houses, _box, _style.HouseColor);
            if (_camera != null)
            {
                _camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, _scenery);
            }
        }

        private void Draw(InstanceSet set, Mesh mesh, RgbColor color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", new Color32(color.R, color.G, color.B, 255));
            for (int b = 0; b < set.BatchCount; b++)
            {
                var matrices = new Matrix4x4[set.BatchLength(b)];
                for (int k = 0; k < matrices.Length; k++)
                {
                    int i = set.BatchStart(b) + k;
                    matrices[k] = Matrix4x4.TRS(
                        new Vector3(set.Get(i, InstanceSet.X), set.Get(i, InstanceSet.Y), set.Get(i, InstanceSet.Z)),
                        Quaternion.Euler(0f, set.Get(i, InstanceSet.YawDeg), 0f),
                        new Vector3(set.Get(i, InstanceSet.ScaleX), set.Get(i, InstanceSet.ScaleY), set.Get(i, InstanceSet.ScaleZ)));
                }
                _scenery.DrawMeshInstanced(mesh, 0, _flat, 0, matrices, matrices.Length, block);
            }
        }

        private MeshFilter Child(string name, Mesh mesh, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = material;
            return filter;
        }

        private static Shader Find(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null)
            {
                throw new InvalidOperationException($"shader {name} introuvable (Assets/Game.Presentation/Shaders)");
            }
            return shader;
        }

        private void Release(bool children)
        {
            if (_scenery != null && _camera != null)
            {
                _camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, _scenery);
            }
            _scenery?.Release();
            _scenery = null;
            for (int i = children ? transform.childCount - 1 : -1; i >= 0; i--)
            {
                DestroyImmediate(transform.GetChild(i).gameObject);
            }
            if (_chunks != null)
            {
                foreach (Chunk chunk in _chunks)
                {
                    foreach (Mesh m in chunk.Lods)
                    {
                        DestroyImmediate(m);
                    }
                    if (chunk.Water != null)
                    {
                        DestroyImmediate(chunk.Water);
                    }
                }
            }
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _ground, _flat, _textures, _cone, _box })
            {
                if (o != null)
                {
                    DestroyImmediate(o);
                }
            }
            _chunks = null;
            _baking = null;
        }

        private sealed class Baked
        {
            public int ChunksX;
            public MeshArrays[][] Ground;
            public MeshArrays[] Water;
        }

        private sealed class Chunk
        {
            public Mesh[] Lods;
            public Mesh Water;
            public MeshFilter Filter;
            public Vector3 Centre;
            public int Lod = -1;
        }

        /// <summary>Copie compacte d'un <see cref="ChunkMesh"/>, faite sur le fil de calcul, prête pour l'API <c>Mesh</c>.</summary>
        private sealed class MeshArrays
        {
            private Vector3[] _positions;
            private Vector3[] _normals;
            private Vector4[][] _weights;
            private Color[] _colors;
            private int[] _indices;

            public static MeshArrays From(ChunkMesh m)
            {
                int n = m.VertexCount;
                var a = new MeshArrays { _positions = new Vector3[n], _normals = new Vector3[n], _indices = new int[m.IndexCount] };
                for (int v = 0; v < n; v++)
                {
                    a._positions[v] = new Vector3(m.Positions[v * 3], m.Positions[v * 3 + 1], m.Positions[v * 3 + 2]);
                    a._normals[v] = new Vector3(m.Normals[v * 3], m.Normals[v * 3 + 1], m.Normals[v * 3 + 2]);
                }
                Array.Copy(m.Indices, a._indices, m.IndexCount);
                if (m.Weights.Length > 0)
                {
                    a._weights = new Vector4[3][];
                    for (int ch = 0; ch < 3; ch++)
                    {
                        a._weights[ch] = new Vector4[n];
                        for (int v = 0; v < n; v++)
                        {
                            int o = v * TerrainMesher.WeightStride + ch * 4;
                            a._weights[ch][v] = new Vector4(m.Weights[o], m.Weights[o + 1], m.Weights[o + 2], m.Weights[o + 3]);
                        }
                    }
                }
                if (m.Colors.Length > 0)
                {
                    a._colors = new Color[n];
                    for (int v = 0; v < n; v++)
                    {
                        a._colors[v] = new Color(m.Colors[v * 3], m.Colors[v * 3 + 1], m.Colors[v * 3 + 2], 1f);
                    }
                }
                return a;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                if (_weights != null)
                {
                    for (int ch = 0; ch < 3; ch++)
                    {
                        mesh.SetUVs(ch, _weights[ch]);
                    }
                }
                if (_colors != null)
                {
                    mesh.SetColors(_colors);
                }
                mesh.SetTriangles(_indices, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
