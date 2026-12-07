// T-S3-07 : composant Unity de la vue des soldats. Une capsule par soldat, dessinée par Graphics.DrawMeshInstanced (un
// lot par escouade, couleur de l'escouade ; morts en gris) dans un CommandBuffer de la caméra, refait à chaque image. Chaque image : animation avancée d'après l'état de simulation
// (SoldierAnimator), position et orientation interpolées entre les deux derniers ticks (TickFrames, alpha de la bataille),
// pose de la capsule (longueur, inclinaison autour des pieds, balancement), hauteur du sol interpolée entre les cellules.
// Lecture seule : rien ici n'écrit dans la simulation. Repère : x carte → x Unity, y carte → z Unity, hauteur en y.
using Sim.Tactical.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Units
{
    [DisallowMultipleComponent]
    public sealed class SoldierView : MonoBehaviour
    {
        private const float CmPerM = 100f;
        private const float RadToDeg = 57.29578f;
        private const int MaxBatch = 1023;
        private const float PrimitiveHeight = 2f; // capsule primitive d'Unity : 2 m de haut, 1 m de diamètre

        [SerializeField] private Color[] _squadColors =
        {
            new Color(0.25f, 0.45f, 0.9f), new Color(0.9f, 0.7f, 0.2f), new Color(0.3f, 0.75f, 0.35f), new Color(0.8f, 0.3f, 0.6f),
        };

        [SerializeField] private Color _deadColor = new Color(0.35f, 0.35f, 0.35f);

        private DemoBattle _battle;
        private SoldierViewStyle _style;
        private SoldierAnimator _animator;
        private Mesh _capsule;
        private Material _material;
        private MaterialPropertyBlock[] _blocks;
        private CommandBuffer _buffer;
        private Camera _camera;
        private Matrix4x4[][] _batches;
        private int[] _counts;

        /// <summary>Affiche les soldats de <paramref name="battle"/> dans <paramref name="camera"/> (appelé par la scène qui la fait tourner).</summary>
        public void Bind(DemoBattle battle, SoldierViewStyle style, Camera camera)
        {
            Detach();
            EnsureResources();
            _camera = camera;
            _buffer = new CommandBuffer { name = "Soldats" };
            _camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, _buffer);
            _battle = battle;
            _style = style;
            _animator = new SoldierAnimator(battle.Soldiers.Capacity, style);
            int groups = _squadColors.Length + 1; // escouades (couleur cyclique), puis les morts
            _batches = new Matrix4x4[groups][];
            for (int g = 0; g < groups; g++)
            {
                _batches[g] = new Matrix4x4[Mathf.Min(battle.Soldiers.Capacity, MaxBatch)];
            }
            _counts = new int[groups];
            _blocks = new MaterialPropertyBlock[groups];
            for (int g = 0; g < groups; g++)
            {
                _blocks[g] = new MaterialPropertyBlock();
                _blocks[g].SetColor("_Color", g == groups - 1 ? _deadColor : _squadColors[g]);
            }
        }

        // Maillage et matériau créés au premier Bind : Awake n'est pas appelé en mode édition (capture).
        private void EnsureResources()
        {
            if (_capsule != null)
            {
                return;
            }
            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _capsule = Instantiate(primitive.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(primitive);
            var white = new Color32[_capsule.vertexCount]; // GSR/Flat multiplie par la couleur de sommet
            for (int i = 0; i < white.Length; i++)
            {
                white[i] = new Color32(255, 255, 255, 255);
            }
            _capsule.colors32 = white;
            _material = new Material(Shader.Find("GSR/Flat")) { enableInstancing = true };
        }

        private void OnDestroy()
        {
            Detach();
            DestroyImmediate(_capsule);
            DestroyImmediate(_material);
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        /// <summary>Avance l'animation de <paramref name="dt"/> s et refait les lots de capsules (aussi appelé par la capture).</summary>
        public void Refresh(float dt)
        {
            if (_battle == null)
            {
                return;
            }
            var soldiers = _battle.Soldiers;
            _animator.StepAll(soldiers, _battle.Movement, dt);
            float alpha = _battle.Alpha;
            int dead = _counts.Length - 1;
            System.Array.Clear(_counts, 0, _counts.Length);
            for (int s = 0; s < _battle.Frames.Count; s++)
            {
                int group = soldiers.IsDead(s) ? dead : soldiers.SquadOf(s) % _squadColors.Length;
                if (_counts[group] == MaxBatch)
                {
                    continue;
                }
                _battle.Frames.Sample(s, alpha, out float x, out float y, out float facing);
                _batches[group][_counts[group]++] = Place(x, y, facing, _animator.PoseOf(s));
            }
            _buffer.Clear();
            for (int g = 0; g < _counts.Length; g++)
            {
                if (_counts[g] > 0)
                {
                    _buffer.DrawMeshInstanced(_capsule, 0, _material, 0, _batches[g], _counts[g], _blocks[g]);
                }
            }
        }

        private void Detach()
        {
            if (_buffer != null && _camera != null)
            {
                _camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, _buffer);
            }
            _buffer?.Release();
            _buffer = null;
        }

        // Capsule debout de la longueur de la pose, tournée vers l'orientation (0 rad = est = +x, sens trigonométrique vers
        // +y carte = +z), inclinée vers l'avant autour des pieds, soulevée d'un rayon quand elle est couchée.
        private Matrix4x4 Place(float x, float y, float facing, in SoldierPose pose)
        {
            Quaternion rotation = Quaternion.Euler(0f, 90f - (facing * RadToDeg), 0f) * Quaternion.Euler(pose.TiltRad * RadToDeg, 0f, 0f);
            float lift = _style.RadiusM * Mathf.Sin(pose.TiltRad);
            Vector3 feet = new Vector3(x, GroundAt(_battle.Map, x, y) + pose.BobM + lift, y);
            Vector3 centre = feet + (rotation * new Vector3(0f, pose.HeightM * 0.5f, 0f));
            float width = _style.RadiusM * 2f;
            return Matrix4x4.TRS(centre, rotation, new Vector3(width, pose.HeightM / PrimitiveHeight, width));
        }

        // Hauteur du sol (m) en (x, y) : interpolation bilinéaire des hauteurs des centres de cellules (cm).
        private static float GroundAt(TacticalMap map, float x, float y)
        {
            float fx = Mathf.Clamp(x - 0.5f, 0f, map.Width - 1), fy = Mathf.Clamp(y - 0.5f, 0f, map.Height - 1);
            int x0 = (int)fx, y0 = (int)fy;
            int x1 = Mathf.Min(x0 + 1, map.Width - 1), y1 = Mathf.Min(y0 + 1, map.Height - 1);
            float tx = fx - x0, ty = fy - y0;
            float south = Mathf.Lerp(map.GetHeight(x0, y0), map.GetHeight(x1, y0), tx);
            float north = Mathf.Lerp(map.GetHeight(x0, y1), map.GetHeight(x1, y1), tx);
            return Mathf.Lerp(south, north, ty) / CmPerM;
        }
    }
}
