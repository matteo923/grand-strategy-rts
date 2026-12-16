using System;
using System.IO;
using Core.Data;
using UnityEngine;

namespace Game.Presentation.Controls
{
    /// <summary>
    /// Lecture des actions d'entrée (T-S6-08) par le gestionnaire historique <c>UnityEngine.Input</c> : chaque touche du profil
    /// actif est convertie une fois en <c>KeyCode</c> (nom inconnu : ignoré, avec un avertissement). Une touche déclenche son
    /// action si ses modifications sont enfoncées et qu'aucune action en conflit ne la porte avec davantage de modifications
    /// (<see cref="InputProfile.Shadowed"/>). <see cref="Suspended"/> coupe tout pendant l'écran de remappage. Sans allocation
    /// par image ; profils dans <c>Application.persistentDataPath/controls</c>.
    /// </summary>
    public sealed class KeyboardActions
    {
        private readonly KeyCode[] _codes;

        public KeyboardActions(InputActionSet set, InputProfileStore store, InputProfile profile)
        {
            Set = set;
            Store = store;
            _codes = new KeyCode[set.Count * set.Slots];
            Use(profile);
        }

        public InputActionSet Set { get; }

        public InputProfileStore Store { get; }

        public InputProfile Profile { get; private set; }

        /// <summary>Vrai pendant l'écran de remappage : aucune action n'est lue.</summary>
        public bool Suspended { get; set; }

        /// <summary>Actions de <c>data/base/input/input_actions.json</c>, profil actif sauvegardé (sinon défauts).</summary>
        public static KeyboardActions Load(IJsonReader reader, string data)
        {
            string path = Path.Combine(data, "base", "input", "input_actions.json");
            InputActionSet set = InputActionSet.Load(reader, File.ReadAllText(path), path);
            var store = new InputProfileStore(Path.Combine(Application.persistentDataPath, "controls"));
            InputProfile profile;
            try
            {
                profile = store.Load(set, reader, store.ActiveName);
            }
            catch (JsonDataException e)
            {
                Debug.LogWarning("Profil de raccourcis illisible, défauts : " + e.Message);
                profile = InputProfile.CreateDefault(set, store.ActiveName);
            }
            return new KeyboardActions(set, store, profile);
        }

        /// <summary>Indice d'une action des données ; erreur si l'identifiant n'existe pas (faute de frappe dans le code).</summary>
        public int Action(string id)
        {
            int a = Set.IndexOf(id);
            if (a < 0)
            {
                throw new ArgumentException("action d'entrée inconnue : " + id, nameof(id));
            }
            return a;
        }

        /// <summary>Change de profil (ou relit celui-ci après un remappage).</summary>
        public void Use(InputProfile profile)
        {
            Profile = profile;
            for (int k = 0; k < _codes.Length; k++)
            {
                KeyBinding b = profile.Get(k / Set.Slots, k % Set.Slots);
                _codes[k] = KeyCode.None;
                if (!b.IsEmpty && !Enum.TryParse(b.Key, false, out _codes[k]))
                {
                    Debug.LogWarning("Touche inconnue d'Unity, ignorée : " + b);
                    _codes[k] = KeyCode.None;
                }
            }
        }

        /// <summary>Vrai à l'image où une touche de l'action est enfoncée.</summary>
        public bool Pressed(int action) => !Suspended && Read(action, down: true);

        /// <summary>Vrai tant qu'une touche de l'action est maintenue.</summary>
        public bool Held(int action) => !Suspended && Read(action, down: false);

        /// <summary>Appui lu même pendant l'écran de remappage (ouvrir et fermer l'écran).</summary>
        public bool PressedAlways(int action) => Read(action, down: true);

        /// <summary>Touche principale affichée (sinon la secondaire), chaîne vide si aucune.</summary>
        public string Label(int action)
        {
            for (int s = 0; s < Set.Slots; s++)
            {
                KeyBinding b = Profile.Get(action, s);
                if (!b.IsEmpty)
                {
                    return b.ToString();
                }
            }
            return string.Empty;
        }

        public static KeyModifiers HeldModifiers() =>
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ? KeyModifiers.Ctrl : KeyModifiers.None)
            | (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ? KeyModifiers.Alt : KeyModifiers.None)
            | (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? KeyModifiers.Shift : KeyModifiers.None);

        private bool Read(int action, bool down)
        {
            for (int s = 0; s < Set.Slots; s++)
            {
                KeyCode code = _codes[(action * Set.Slots) + s];
                if (code == KeyCode.None || !(down ? Input.GetKeyDown(code) : Input.GetKey(code)))
                {
                    continue;
                }
                KeyModifiers held = HeldModifiers();
                if (Profile.Get(action, s).Accepts(held, exact: false) && !Profile.Shadowed(action, s, held))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
