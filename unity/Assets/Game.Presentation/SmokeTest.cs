// T-S0-04 : test de fumée du build. Lancé avec `-ci-smoke`, le joueur écrit une ligne témoin
// après le chargement de la première scène puis quitte avec le code 0. Sans l'argument : rien.
using System;
using UnityEngine;

namespace Game.Presentation
{
    public static class SmokeTest
    {
        public const string Argument = "-ci-smoke";
        public const string Marker = "CI-SMOKE OK";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void QuitIfSmokeRun()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0)
            {
                return;
            }

            Debug.Log($"{Marker} : scène « {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} » chargée");
            Application.Quit(0);
        }
    }
}
