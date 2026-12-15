// T-S2-06 : composant Unity de la caméra RTS. Lit clavier et souris, appelle RtsCameraController et n'écrit que son
// propre Transform : aucune commande, aucune lecture ni écriture de l'état de simulation (la caméra n'influence jamais
// la simulation). Temps réel non mis à l'échelle : la caméra reste mobile en pause ou en accéléré.
// Touches : axes Horizontal/Vertical du gestionnaire d'entrées (WASD et flèches), Q/E rotation, molette zoom,
// bouton du milieu glissé rotation. Gestionnaire d'entrées historique (UnityEngine.Input) : voir unity/CLAUDE.md.
using System.IO;
using Core.Data;
using UnityEngine;

namespace Game.Presentation.Cameras
{
    [DisallowMultipleComponent]
    public sealed class RtsCameraRig : MonoBehaviour
    {
        [Tooltip("Identifiant des réglages dans data/base/camera/rts_camera.json.")]
        [SerializeField] private string _settingsId = RtsCameraSettings.DefaultId;

        [Tooltip("Option du joueur : défilement au bord de l'écran.")]
        [SerializeField] private bool _edgeScroll = true;

        private RtsCameraSettings _settings;
        private RtsCameraBounds _bounds;
        private RtsCameraState _state;
        private bool _hasFocus = true;
        private float _lastMouseX;

        public RtsCameraState State => _state;

        /// <summary>Pose que la caméra prend quand elle a la main (T-S6-02 : cible du fondu de retour depuis la caméra épaule).</summary>
        public RtsCameraPose CurrentPose => RtsCameraController.Pose(_state, _settings);

        /// <summary>Recentre le point visé (T-S6-02 : escouade du soldat contrôlé mort), zoom et cap gardés, dans les limites.</summary>
        public void FocusOn(float x, float z)
        {
            _state = RtsCameraController.Step(new RtsCameraState(x, z, _state.Distance, _state.Yaw), default, _settings, _bounds, 0f);
            if (enabled)
            {
                Apply();
            }
        }

        /// <summary>Limites imposées par la carte affichée (rendu de carte) ; recentre la caméra dans ces limites.</summary>
        public void SetBounds(RtsCameraBounds bounds)
        {
            _bounds = bounds;
            if (_settings != null)
            {
                _state = RtsCameraController.Step(_state, default, _settings, _bounds, 0f);
                Apply();
            }
        }

        private void Awake()
        {
            string root = DataRoot();
            string path = Path.Combine(root, RtsCameraSettings.DataPath);
            JsonValue document = new StrictJsonReader().Parse(File.ReadAllText(path), path);
            _settings = RtsCameraSettings.Load(document, _settingsId);
            _bounds = RtsCameraBounds.Square(_settings.MapExtent);
            _state = RtsCameraController.Initial(_settings, _bounds);
            Apply();
        }

        private void OnApplicationFocus(bool hasFocus) => _hasFocus = hasFocus;

        private void LateUpdate()
        {
            Vector3 mouse = Input.mousePosition;
            var input = new RtsCameraInput
            {
                MoveX = Input.GetAxisRaw("Horizontal"),
                MoveZ = Input.GetAxisRaw("Vertical"),
                Zoom = Input.mouseScrollDelta.y,
                Rotate = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f),
                RotateDragPixels = Input.GetMouseButton(2) && !Input.GetMouseButtonDown(2) ? mouse.x - _lastMouseX : 0f,
                MouseX = mouse.x,
                MouseY = mouse.y,
                ScreenWidth = Screen.width,
                ScreenHeight = Screen.height,
                MouseInWindow = _hasFocus && mouse.x >= 0f && mouse.y >= 0f && mouse.x <= Screen.width && mouse.y <= Screen.height,
                EdgeScroll = _edgeScroll,
            };
            _lastMouseX = mouse.x;
            _state = RtsCameraController.Step(_state, input, _settings, _bounds, Time.unscaledDeltaTime);
            Apply();
        }

        private void Apply()
        {
            RtsCameraPose pose = RtsCameraController.Pose(_state, _settings);
            transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(pose.Pitch, pose.Yaw, 0f));
        }

        // Éditeur : dossier data/ du dépôt (à côté de unity/) ; joueur : StreamingAssets/data (copie au build, à venir).
        private static string DataRoot()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            return Directory.Exists(repo) ? repo : Path.Combine(Application.streamingAssetsPath, "data");
        }
    }
}
