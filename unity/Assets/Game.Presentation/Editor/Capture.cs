// T-S0-11 : capture automatique en mode batch. Charge une scène, rend sa caméra principale
// dans une texture et l'exporte en PNG, sans intervention humaine.
// Unity -batchmode -quit -projectPath unity -executeMethod Game.Presentation.EditorTools.Capture.Run
//       [-captureScene Assets/Scenes/Bootstrap.unity] [-captureOut Build/Captures/Bootstrap.png]
//       [-captureWidth 1280] [-captureHeight 720]
// Il faut un périphérique graphique : pas de -nographics (sous Linux sans écran : xvfb-run).
// Vérification du PNG produit : tools/check-png.py ; test d'acceptation : tools/test-capture.sh.
// T-S2-05 : [-captureTerrainOut Build/Captures/Terrain.png] capture en plus la scène Terrain (carte générée et rendue).
// S3 : [-captureDemoOut Build/Captures/Demo.png] capture la démo jouable (soldats) et écrit une miniature CAPTURE-B64.
using System;
using System.IO;
using Game.Presentation.Infantry;
using Game.Presentation.Terrain;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Presentation.EditorTools
{
    public static class Capture
    {
        public const string BootstrapScenePath = "Assets/Scenes/Bootstrap.unity";
        public const string TerrainScenePath = "Assets/Scenes/Terrain.unity";
        public const string Marker = "CAPTURE OK";

        // Résolution par défaut de l'outil (pas une valeur de jeu) : 720p, lisible en revue de PR.
        private const int DefaultWidth = 1280;
        private const int DefaultHeight = 720;

        // Capture de la démo jouable : 2 s de marche à 20 ticks/s ; miniature du journal CI.
        private const int DemoCaptureTicks = 40;
        private const int ThumbWidth = 480;
        private const int ThumbHeight = 270;

        // Point d'entrée batch : capture puis quitte (0 si le PNG est écrit, 1 sinon).
        public static void Run()
        {
            EditorApplication.Exit(CaptureFromArguments() ? 0 : 1);
        }

        // Point d'entrée de la CI : capture puis build Linux dans le même lancement d'éditeur
        // (une seule activation de licence). Une capture ratée fait échouer le job sans build.
        public static void CaptureThenBuildLinux()
        {
            if (!CaptureFromArguments())
            {
                EditorApplication.Exit(1);
                return;
            }

            CiBuild.BuildLinux();
        }

        public static void CaptureScene(string scenePath, string outputPath, int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                throw new InvalidOperationException(
                    "aucun périphérique graphique (-nographics ?) : lancer sans -nographics, sous xvfb-run sous Linux");
            }

            if (scenePath == BootstrapScenePath)
            {
                EnsureBootstrapScene();
            }
            else if (scenePath == TerrainScenePath)
            {
                EnsureTerrainScene();
            }
            else if (scenePath == DemoScene.ScenePath)
            {
                DemoScene.EnsureScene();
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Camera camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                throw new InvalidOperationException($"aucune caméra dans {scenePath}");
            }

            // T-S2-05 : rien ne tourne en mode édition ; la carte est générée et ses maillages envoyés avant le rendu.
            foreach (TerrainDemo demo in Object.FindObjectsByType<TerrainDemo>(FindObjectsSortMode.None))
            {
                demo.Build(camera, true);
            }

            // Démo jouable (S3) : infanterie posée, escouade 0 en marche, caméra rapprochée sur les soldats.
            foreach (SoldierDemoView soldiers in Object.FindObjectsByType<SoldierDemoView>(FindObjectsSortMode.None))
            {
                if (!soldiers.PrepareCapture(camera, DemoCaptureTicks))
                {
                    throw new InvalidOperationException("démo jouable : carte non prête pour les soldats");
                }
            }

            byte[] png = Render(camera, width, height);
            if (scenePath == DemoScene.ScenePath)
            {
                // Les artefacts CI ne sont pas lisibles depuis le conteneur cloud (proxy) : miniature en base64 dans le journal.
                Console.WriteLine("CAPTURE-B64 " + Convert.ToBase64String(Render(camera, ThumbWidth, ThumbHeight)));
            }
            string directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(outputPath, png);
            Console.WriteLine($"{Marker} : {scenePath} -> {outputPath} ({width}x{height}, {png.Length} octets)");
        }

        private static byte[] Render(Camera camera, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                return image.EncodeToPNG();
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }

        // Scène Bootstrap du sprint S0 : caméra et lumière par défaut, un cube repère pour qu'une
        // capture réussie ne soit jamais uniforme. Créée si absente (Unity écrit le YAML de scène).
        private static void EnsureBootstrapScene()
        {
            if (File.Exists(BootstrapScenePath))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Repere";
            marker.transform.position = new Vector3(0, 1, -5);
            marker.transform.rotation = Quaternion.Euler(30, 45, 0);
            if (!EditorSceneManager.SaveScene(scene, BootstrapScenePath))
            {
                throw new InvalidOperationException($"Impossible d'écrire {BootstrapScenePath}");
            }
        }

        // Scène Terrain du sprint S2 : caméra par défaut et un objet Carte (TerrainView + TerrainDemo). Créée si absente.
        private static void EnsureTerrainScene()
        {
            if (File.Exists(TerrainScenePath))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(TerrainScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var map = new GameObject("Carte", typeof(TerrainView), typeof(TerrainDemo));
            map.transform.position = Vector3.zero;
            if (!EditorSceneManager.SaveScene(scene, TerrainScenePath))
            {
                throw new InvalidOperationException($"Impossible d'écrire {TerrainScenePath}");
            }
        }

        private static bool CaptureFromArguments()
        {
            try
            {
                string scene = Argument("-captureScene") ?? BootstrapScenePath;
                string output = Argument("-captureOut")
                    ?? Path.Combine("Build", "Captures", Path.GetFileNameWithoutExtension(scene) + ".png");
                int width = IntArgument("-captureWidth", DefaultWidth);
                int height = IntArgument("-captureHeight", DefaultHeight);
                CaptureScene(scene, output, width, height);
                string terrain = Argument("-captureTerrainOut");
                if (terrain != null)
                {
                    CaptureScene(TerrainScenePath, terrain, width, height);
                }
                string demo = Argument("-captureDemoOut");
                if (demo != null)
                {
                    CaptureScene(DemoScene.ScenePath, demo, width, height);
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Capture : ÉCHEC : {e.Message}");
                return false;
            }
        }

        private static int IntArgument(string name, int fallback)
        {
            string value = Argument(name);
            if (value == null)
            {
                return fallback;
            }

            if (!int.TryParse(value, out int result) || result <= 0)
            {
                throw new ArgumentException($"{name} attend un entier positif (reçu « {value} »)");
            }

            return result;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
