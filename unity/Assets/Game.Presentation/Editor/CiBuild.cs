// T-S0-04 : build du joueur en mode batch (GameCI ou machine locale).
// Unity -batchmode -quit -projectPath unity -executeMethod Game.Presentation.EditorTools.CiBuild.BuildLinux
//       [-customBuildPath <chemin du binaire>]
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace Game.Presentation.EditorTools
{
    public static class CiBuild
    {
        public const string EmptyScenePath = "Assets/Scenes/Empty.unity";
        private const string DefaultOutput = "Build/StandaloneLinux64/Game";

        public static void BuildLinux()
        {
            Build(BuildTarget.StandaloneLinux64, Argument("-customBuildPath") ?? DefaultOutput);
        }

        private static void Build(BuildTarget target, string output)
        {
            EnsureEmptyScene();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { EmptyScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.StrictMode,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Console.WriteLine($"CiBuild : {report.summary.result} -> {output} ({report.summary.totalSize} octets)");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        // Scène vide du sprint S0 : créée si absente (Unity écrit lui-même le YAML de scène).
        private static void EnsureEmptyScene()
        {
            if (File.Exists(EmptyScenePath))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(EmptyScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, EmptyScenePath))
            {
                throw new InvalidOperationException($"Impossible d'écrire {EmptyScenePath}");
            }
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
