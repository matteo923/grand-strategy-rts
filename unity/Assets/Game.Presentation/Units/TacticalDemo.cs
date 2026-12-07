// T-S3-07 : scène de démo du sprint S3. Sur l'objet de la carte (TerrainView + TerrainDemo) : génère la carte du profil et
// de la graine de data/base/render/soldier_view.json, y déploie 40 soldats en 4 escouades (DemoBattle), fait tourner la
// simulation à 20 Hz au rythme des images (SimRunner.Advance, temps de jeu en microsecondes entières), affiche les
// soldats à chaque image (SoldierView, interpolés) et branche la sélection (SelectionController) et la caméra RTS.
// Données lues dans data/ à côté du projet Unity : éditeur et capture seulement (comme TerrainDemo).
using System;
using System.IO;
using Core.Data;
using Game.Presentation.Cameras;
using Game.Presentation.Selection;
using Game.Presentation.Terrain;
using UnityEngine;

namespace Game.Presentation.Units
{
    [RequireComponent(typeof(TerrainDemo))]
    [DefaultExecutionOrder(-10)] // avant TerrainDemo.Start : la carte est configurée avant d'être générée
    public sealed class TacticalDemo : MonoBehaviour
    {
        private const double MicrosecondsPerSecond = 1_000_000.0;

        // Cadrage de la capture (m) : présentation, pas une valeur de jeu.
        private const float FrameHeight = 30f;
        private const float FrameBack = 40f;

        [Tooltip("Identifiant de la vue des soldats dans data/base/render/soldier_view.json.")]
        [SerializeField] private string _styleId = SoldierViewStyle.DefaultId;

        private DemoBattle _battle;

        /// <summary>Bataille en cours (après <see cref="Build"/>).</summary>
        public DemoBattle Battle => _battle;

        private void Start()
        {
            if (_battle == null)
            {
                Build(Camera.main, false);
            }
        }

        /// <summary>Génère la carte, déploie les soldats et branche vue, sélection et caméra ; <paramref name="wait"/> : terrain prêt au retour.</summary>
        /// <param name="camera">Caméra de jeu (non nulle).</param>
        public void Build(Camera camera, bool wait)
        {
            var reader = new StrictJsonReader();
            string stylePath = DataPath(SoldierViewStyle.DataPath);
            SoldierViewStyle style = SoldierViewStyle.Load(reader.Parse(File.ReadAllText(stylePath), stylePath), _styleId);

            TerrainDemo terrain = GetComponent<TerrainDemo>();
            terrain.Configure(style.DemoProfile, unchecked((long)style.DemoSeed));
            if (terrain.Map == null)
            {
                terrain.Build(camera, wait);
            }
            _battle = DemoBattle.Create(reader, relative => File.ReadAllText(DataPath(relative)), style, terrain.Map);

            SoldierView view = Get<SoldierView>(gameObject);
            view.Bind(_battle, style, camera);
            view.Refresh(0f);
            if (Application.isPlaying) // sélection et caméra RTS : en jeu seulement (rien ne tourne pendant une capture)
            {
                Get<SelectionController>(gameObject).Bind(_battle);
                Get<RtsCameraRig>(camera.gameObject).SetBounds(new RtsCameraBounds(0f, 0f, _battle.Map.Width, _battle.Map.Height));
            }
        }

        /// <summary>Cadre <paramref name="camera"/> sur le centre des soldats, de biais (capture de la démo).</summary>
        public void FrameSoldiers(Camera camera)
        {
            float sx = 0f, sy = 0f;
            int n = _battle.Frames.Count;
            for (int s = 0; s < n; s++)
            {
                _battle.Frames.Sample(s, 0f, out float x, out float y, out _);
                sx += x / n;
                sy += y / n;
            }
            float ground = _battle.Map.GetHeight((int)sx, (int)sy) / 100f;
            camera.transform.position = new Vector3(sx, ground + FrameHeight, sy - FrameBack);
            camera.transform.LookAt(new Vector3(sx, ground, sy));
        }

        private void Update()
        {
            if (_battle != null)
            {
                _battle.Advance((long)Math.Round(Time.deltaTime * MicrosecondsPerSecond));
            }
        }

        private static T Get<T>(GameObject owner)
            where T : Component
        {
            T component = owner.GetComponent<T>();
            return component != null ? component : owner.AddComponent<T>(); // comparaison Unity (objets détruits)
        }

        private static string DataPath(string relative) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", relative));
    }
}
