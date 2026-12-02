// T-S0-11 : capture automatique en mode batch. Charge une scène, rend sa caméra principale
// dans une texture et l'exporte en PNG, sans intervention humaine.
// Unity -batchmode -quit -projectPath unity -executeMethod Game.Presentation.EditorTools.Capture.Run
//       [-captureScene Assets/Scenes/Bootstrap.unity] [-captureOut Build/Captures/Bootstrap.png]
//       [-captureWidth 1280] [-captureHeight 720]
// Il faut un périphérique graphique : pas de -nographics (sous Linux sans écran : xvfb-run).
// Vérification du PNG produit : tools/check-png.py ; test d'acceptation : tools/test-capture.sh.
using System;
using System.IO;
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
        public const string Marker = "CAPTURE OK";

        // Résolution par défaut de l'outil (pas une valeur de jeu) : 720p, lisible en revue de PR.
        private const int DefaultWidth = 1280;
        private const int DefaultHeight = 720;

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

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Camera camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                throw new InvalidOperationException($"aucune caméra dans {scenePath}");
            }

            byte[] png = Render(camera, width, height);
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
