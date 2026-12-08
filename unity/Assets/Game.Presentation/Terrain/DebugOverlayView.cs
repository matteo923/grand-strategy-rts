using System.IO;
using Core.Data;
using Sim.Tactical.Debug;
using Sim.Tactical.MapGen;
using Sim.Tactical.Props;
using UnityEngine;

namespace Game.Presentation.Terrain
{
    /// <summary>
    /// Calques de debug dans Unity (T-S2-07) : F1 grille, F2 hauteur, F3 pente, F4 coût de navigation, F5 couverture,
    /// F6 obstacles, F7 vue depuis le point visé par le centre de l'écran, F8 zones sales ; la touche du calque affiché
    /// l'éteint. Le rendu est celui de la ligne de commande (<see cref="OverlayRasterizer"/>, même image que
    /// <c>export-overlay</c>), posé sur le sol par le shader <c>GSR/Ground</c> (globaux <c>_GsrOverlay</c>,
    /// <c>_GsrOverlayOn</c>, <c>_GsrOverlaySize</c>). Lecture seule : rien ici ne modifie la simulation.
    /// </summary>
    public sealed class DebugOverlayView : MonoBehaviour
    {
        private static readonly KeyCode[] Keys =
            { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6, KeyCode.F7, KeyCode.F8 };

        private OverlayScene _scene;
        private DebugOverlayStyle _style;
        private Texture2D _texture;
        private byte[] _rgb;
        private int _active = -1;

        /// <summary>Carte, décors et calques dérivés des calques de debug (démo jouable : obstacles des soldats), ou <c>null</c>.</summary>
        public OverlayScene Scene => _scene;

        /// <summary>Calque affiché, ou <c>null</c>.</summary>
        public OverlayKind? Active => _active < 0 ? (OverlayKind?)null : (OverlayKind)_active;

        /// <summary>Prépare les calques de <paramref name="map"/> (réglages lus dans <c>data/base/render/</c>).</summary>
        public void Bind(GeneratedMap map, DataRegistry<PropDefinition> props, string dataRoot)
        {
            string path = Path.Combine(dataRoot, "base", "render", "debug_overlays.json");
            _style = DebugOverlayStyle.Load(new StrictJsonReader(), File.ReadAllText(path), path);
            _scene = new OverlayScene(map, props, _style);
            _rgb = new byte[3 * _scene.Map.CellCount];
            _texture = new Texture2D(_scene.Map.Width, _scene.Map.Height, TextureFormat.RGB24, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Calque de debug",
            };
            Shader.SetGlobalTexture("_GsrOverlay", _texture);
            Shader.SetGlobalVector("_GsrOverlaySize", new Vector4(_scene.Map.Width, _scene.Map.Height, 0f, 0f));
            Show(-1);
        }

        /// <summary>Affiche le calque <paramref name="kind"/> (<c>null</c> : aucun) ; F7 vise depuis la caméra principale.</summary>
        public void Show(OverlayKind? kind) => Show(kind.HasValue ? (int)kind.Value : -1);

        private void Update()
        {
            if (_scene == null)
            {
                return;
            }
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Input.GetKeyDown(Keys[i]))
                {
                    Show(i == _active ? -1 : i);
                }
            }
        }

        private void Show(int kind)
        {
            _active = kind;
            Shader.SetGlobalFloat("_GsrOverlayOn", kind < 0 ? 0f : 1f);
            if (kind < 0)
            {
                return;
            }
            Observer(out int ox, out int oy);
            OverlayRasterizer.Render((OverlayKind)kind, _scene.Map, _scene.Layers, _style, ox, oy, _rgb);
            _texture.LoadRawTextureData(_rgb); // rangée 0 de la texture = rangée y = 0 de la carte
            _texture.Apply(false);
        }

        /// <summary>Cellule visée par le centre de l'écran (plan à la hauteur du centre de la carte), bornée à la carte.</summary>
        private void Observer(out int x, out int y)
        {
            var map = _scene.Map;
            x = map.Width / 2;
            y = map.Height / 2;
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }
            var plane = new Plane(Vector3.up, new Vector3(0f, map.GetHeight(x, y) / 100f, 0f));
            Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 p = ray.GetPoint(distance);
                x = Mathf.Clamp(Mathf.FloorToInt(p.x), 0, map.Width - 1);
                y = Mathf.Clamp(Mathf.FloorToInt(p.z), 0, map.Height - 1);
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat("_GsrOverlayOn", 0f);
            if (_texture != null)
            {
                Destroy(_texture);
            }
        }
    }
}
