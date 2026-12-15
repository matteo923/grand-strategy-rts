using System;

namespace Core.Sim
{
    /// <summary>
    /// Vitesse de la bataille (T-S6-04) en pourcentage entier de la vitesse normale : 0 = pause, 100 = normale. Solo seulement :
    /// en multijoueur (lockstep), la vitesse reste normale et tout changement est refusé. La vitesse ne touche pas la simulation :
    /// elle dit seulement combien de temps réel la vue donne à la boucle à pas fixe. Une commande donnée en pause est horodatée sur
    /// <see cref="ISimulation.CurrentTick"/> (le prochain tick à jouer) et jouée au premier tick de la reprise.
    /// </summary>
    public sealed class SimSpeed
    {
        /// <summary>Vitesse normale : 100 % (unité de mesure, pas une valeur de jeu).</summary>
        public const int NormalPercent = 100;

        private readonly int[] _speeds;
        private int _index;
        private int _resumeIndex;

        /// <param name="speedsPercent">Vitesses permises, croissantes et distinctes, avec 0 et <see cref="NormalPercent"/>.</param>
        /// <param name="defaultPercent">Vitesse de départ en solo, permise et non nulle.</param>
        /// <param name="solo">Faux en multijoueur : vitesse normale, aucun changement accepté.</param>
        public SimSpeed(int[] speedsPercent, int defaultPercent, bool solo)
        {
            if (speedsPercent == null)
            {
                throw new ArgumentNullException(nameof(speedsPercent));
            }
            string problem = Check(speedsPercent, defaultPercent);
            if (problem != null)
            {
                throw new ArgumentException(problem, nameof(speedsPercent));
            }
            _speeds = (int[])speedsPercent.Clone();
            IsSolo = solo;
            _index = Array.IndexOf(_speeds, solo ? defaultPercent : NormalPercent);
            _resumeIndex = _index;
        }

        /// <summary>Vrai en partie solo : seules les parties solo changent de vitesse.</summary>
        public bool IsSolo { get; }

        /// <summary>Vitesse courante, en pourcentage de la normale.</summary>
        public int Percent => _speeds[_index];

        public bool IsPaused => _speeds[_index] == 0;

        /// <summary>
        /// Rend la raison du refus de la liste et de la vitesse de départ, ou <c>null</c> si elles conviennent (sert aussi aux
        /// chargeurs de données, pour signaler l'erreur à sa place dans le fichier).
        /// </summary>
        public static string Check(int[] speedsPercent, int defaultPercent)
        {
            for (int i = 1; i < speedsPercent.Length; i++)
            {
                if (speedsPercent[i] <= speedsPercent[i - 1])
                {
                    return "vitesses non croissantes ou en double";
                }
            }
            if (speedsPercent.Length == 0 || speedsPercent[0] != 0)
            {
                return "la pause (0) manque";
            }
            if (Array.IndexOf(speedsPercent, NormalPercent) < 0)
            {
                return $"la vitesse normale ({NormalPercent}) manque";
            }
            if (defaultPercent == 0 || Array.IndexOf(speedsPercent, defaultPercent) < 0)
            {
                return $"vitesse de départ {defaultPercent} absente de la liste ou nulle";
            }
            return null;
        }

        /// <summary>Passe à <paramref name="percent"/> ; faux (rien ne change) si la vitesse n'est pas permise ou hors solo.</summary>
        public bool TrySet(int percent)
        {
            int index = Array.IndexOf(_speeds, percent);
            if (index < 0 || (!IsSolo && percent != NormalPercent))
            {
                return false;
            }
            Select(index);
            return true;
        }

        /// <summary>Vitesse suivante ; depuis la pause, la plus lente. Faux à la plus rapide ou hors solo.</summary>
        public bool Faster()
        {
            if (!IsSolo || _index == _speeds.Length - 1)
            {
                return false;
            }
            Select(_index + 1);
            return true;
        }

        /// <summary>Vitesse précédente, sans descendre en pause (elle a sa commande). Faux à la plus lente ou hors solo.</summary>
        public bool Slower()
        {
            if (!IsSolo || _index <= 1)
            {
                return false;
            }
            Select(_index - 1);
            return true;
        }

        /// <summary>Met en pause, ou reprend à la vitesse d'avant la pause. Faux hors solo.</summary>
        public bool TogglePause()
        {
            if (!IsSolo)
            {
                return false;
            }
            Select(IsPaused ? _resumeIndex : 0);
            return true;
        }

        private void Select(int index)
        {
            _index = index;
            if (index > 0)
            {
                _resumeIndex = index;
            }
        }
    }
}
