// Démo jouable dans l'éditeur : menu « GSR > Démo jouable (carte, soldats, caméra) ». Crée si absente la scène
// Assets/Scenes/Demo.unity (caméra principale avec RtsCameraRig, objet Carte avec TerrainView, TerrainDemo et
// SoldierDemoView : 40 soldats, sélection, clic droit), puis l'ouvre. Règle 10 de CLAUDE.md : chaque ticket l'enrichit.
// Au premier lancement de l'éditeur, elle s'ouvre seule si la scène active est sans titre : un projet cloné n'a aucune scène versionnée (Unity écrit le YAML de scène), et Play sur la scène vide ne montrait rien.
using System;
using System.IO;
using Game.Presentation.Cameras;
using Game.Presentation.Infantry;
using Game.Presentation.Terrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Presentation.EditorTools
{
    [InitializeOnLoad]
    public static class DemoScene
    {
        public const string ScenePath = "Assets/Scenes/Demo.unity";
        private const string OpenedKey = "GSR.Demo.OpenedThisSession";

        static DemoScene()
        {
            if (Application.isBatchMode)
            {
                return; // CI et captures : jamais d'ouverture automatique.
            }

            EditorApplication.delayCall += OpenOnFirstLaunch;
        }

        [MenuItem("GSR/Démo jouable (carte, soldats, caméra)")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!File.Exists(ScenePath))
            {
                Create();
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static void OpenOnFirstLaunch()
        {
            if (SessionState.GetBool(OpenedKey, false) || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SessionState.SetBool(OpenedKey, true);
            if (string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path))
            {
                Open();
            }
        }

        /// <summary>Crée la scène de démo si elle est absente (aussi utilisé par la capture en mode batch).</summary>
        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Create();
            }
        }

        private static void Create()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                throw new InvalidOperationException("Démo : la scène neuve n'a pas de caméra");
            }

            camera.gameObject.AddComponent<RtsCameraRig>();
            var map = new GameObject("Carte", typeof(TerrainView), typeof(TerrainDemo), typeof(SoldierDemoView));
            map.transform.position = Vector3.zero;
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Impossible d'écrire {ScenePath}");
            }
        }
    }
}
