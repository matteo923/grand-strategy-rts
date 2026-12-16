using System;
using System.IO;
using Core.Data;

namespace Game.Presentation.Controls
{
    /// <summary>
    /// Profils de raccourcis sauvegardés (T-S6-08) : un fichier <c>&lt;nom&gt;.json</c> par profil dans un dossier (dans le jeu,
    /// <c>Application.persistentDataPath/controls</c>), le nom du profil actif dans <c>active.txt</c>. Noms : a-z, 0-9, _ et -,
    /// 32 caractères au plus (jamais de chemin). Sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>.
    /// </summary>
    public sealed class InputProfileStore
    {
        public const string DefaultName = "default";
        private const string ActiveFile = "active.txt";
        private const string Extension = ".json";
        private const int MaxNameLength = 32;

        private readonly string _directory;

        public InputProfileStore(string directory)
        {
            _directory = directory;
        }

        /// <summary>Profil actif retenu entre deux sessions ; <see cref="DefaultName"/> si aucun ou illisible.</summary>
        public string ActiveName
        {
            get
            {
                string path = Path.Combine(_directory, ActiveFile);
                string name = File.Exists(path) ? File.ReadAllText(path).Trim() : DefaultName;
                return IsValidName(name) ? name : DefaultName;
            }
            set
            {
                if (!IsValidName(value))
                {
                    throw new ArgumentException("nom de profil invalide : " + value, nameof(value));
                }
                Directory.CreateDirectory(_directory);
                File.WriteAllText(Path.Combine(_directory, ActiveFile), value + "\n");
            }
        }

        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
            {
                return false;
            }
            foreach (char c in name)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-'))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Noms des profils sauvegardés, en ordre ordinal.</summary>
        public string[] Names()
        {
            if (!Directory.Exists(_directory))
            {
                return Array.Empty<string>();
            }
            string[] files = Directory.GetFiles(_directory, "*" + Extension);
            int n = 0;
            var names = new string[files.Length];
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (IsValidName(name))
                {
                    names[n++] = name;
                }
            }
            Array.Resize(ref names, n);
            Array.Sort(names, StringComparer.Ordinal);
            return names;
        }

        public void Save(InputProfile profile)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, profile.Name + Extension), profile.ToJson());
        }

        /// <summary>Profil sauvegardé sous ce nom, sinon les défauts des données sous ce nom.</summary>
        public InputProfile Load(InputActionSet set, IJsonReader reader, string name)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException("nom de profil invalide : " + name, nameof(name));
            }
            string path = Path.Combine(_directory, name + Extension);
            return File.Exists(path) ? InputProfile.Load(set, reader, File.ReadAllText(path), path) : InputProfile.CreateDefault(set, name);
        }
    }
}
