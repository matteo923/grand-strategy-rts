// Démo jouable du sprint S2 dans l'éditeur : menu « GSR > Démo S2 (carte, caméra, F1 à F8) ». Crée si absente la scène
// Assets/Scenes/DemoS2.unity (caméra principale avec RtsCameraRig, objet Carte avec TerrainView et TerrainDemo), puis
// l'ouvre. Au premier lancement de l'éditeur, elle s'ouvre seule si la scène active est une scène sans titre : un projet
// cloné n'a aucune scène versionnée (Unity écrit le YAML de scène), et Play sur la scène vide ne montrait rien.
using System;
using System.IO;
using Game.Presentation.Cameras;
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
        public const string ScenePath = "Assets/Scenes/DemoS2.unity";
        private const string OpenedKey = "GSR.DemoS2.OpenedThisSession";

        static DemoScene()
        {
            if (Application.isBatchMode)
            {
                return; // CI et captures : jamais d'ouverture automatique.
            }

            EditorApplication.delayCall += OpenOnFirstLaunch;
        }

        [MenuItem("GSR/Démo S2 (carte, caméra, F1 à F8)")]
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

        private static void Create()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                throw new InvalidOperationException("Démo S2 : la scène neuve n'a pas de caméra");
            }

            camera.gameObject.AddComponent<RtsCameraRig>();
            var map = new GameObject("Carte", typeof(TerrainView), typeof(TerrainDemo));
            map.transform.position = Vector3.zero;
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Impossible d'écrire {ScenePath}");
            }
        }
    }
}
