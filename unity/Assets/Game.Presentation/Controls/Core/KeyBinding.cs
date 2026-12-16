#nullable enable
using System;
using System.Text;

namespace Game.Presentation.Controls
{
    /// <summary>
    /// Raccourci (T-S6-08) : une touche, nommée comme dans l'énumération <c>KeyCode</c> d'Unity (W, F11, Space, Mouse0…), et ses
    /// touches de modification. Texte : <c>[Ctrl+][Alt+][Shift+]&lt;touche&gt;</c>, modifications dans n'importe quel ordre à la
    /// lecture, canonique à l'écriture ; chaîne vide = aucune touche. Sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>.
    /// </summary>
    public readonly struct KeyBinding : IEquatable<KeyBinding>
    {
        private const int MaxKeyLength = 32;

        public KeyBinding(string key, KeyModifiers modifiers)
        {
            if (!IsKeyName(key))
            {
                throw new ArgumentException("nom de touche invalide : " + key, nameof(key));
            }
            Key = key;
            Modifiers = modifiers;
        }

        /// <summary>Aucune touche.</summary>
        public static KeyBinding None => default;

        /// <summary>Nom de la touche (énumération <c>KeyCode</c>) ; null si aucune.</summary>
        public string? Key { get; }

        public KeyModifiers Modifiers { get; }

        public bool IsEmpty => Key == null;

        /// <summary>
        /// Vrai si la touche, pressée avec les modifications <paramref name="held"/>, déclenche ce raccourci : exactement elles
        /// pour un appui (<c>V</c> n'est pas <c>Ctrl+V</c>), au moins elles pour une touche maintenue (avancer en courant).
        /// </summary>
        public bool Accepts(KeyModifiers held, bool exact) =>
            !IsEmpty && (exact ? held == Modifiers : (held & Modifiers) == Modifiers);

        public static bool TryParse(string? text, out KeyBinding binding)
        {
            binding = None;
            if (text == null)
            {
                return false;
            }
            if (text.Length == 0)
            {
                return true;
            }
            string[] parts = text.Split('+');
            KeyModifiers mods = KeyModifiers.None;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                KeyModifiers m = parts[i] == "Ctrl" ? KeyModifiers.Ctrl : parts[i] == "Alt" ? KeyModifiers.Alt
                    : parts[i] == "Shift" ? KeyModifiers.Shift : KeyModifiers.None;
                if (m == KeyModifiers.None || (mods & m) != 0)
                {
                    return false;
                }
                mods |= m;
            }
            string key = parts[parts.Length - 1];
            if (!IsKeyName(key) || key == "Ctrl" || key == "Alt" || key == "Shift")
            {
                return false;
            }
            binding = new KeyBinding(key, mods);
            return true;
        }

        public override string ToString()
        {
            if (IsEmpty)
            {
                return "";
            }
            var sb = new StringBuilder();
            if ((Modifiers & KeyModifiers.Ctrl) != 0)
            {
                sb.Append("Ctrl+");
            }
            if ((Modifiers & KeyModifiers.Alt) != 0)
            {
                sb.Append("Alt+");
            }
            if ((Modifiers & KeyModifiers.Shift) != 0)
            {
                sb.Append("Shift+");
            }
            return sb.Append(Key).ToString();
        }

        public bool Equals(KeyBinding other) => string.Equals(Key, other.Key, StringComparison.Ordinal) && Modifiers == other.Modifiers;

        public override bool Equals(object? obj) => obj is KeyBinding other && Equals(other);

        public override int GetHashCode() => ((Key?.Length ?? 0) * 8) + (int)Modifiers; // jamais string.GetHashCode

        public static bool operator ==(KeyBinding a, KeyBinding b) => a.Equals(b);

        public static bool operator !=(KeyBinding a, KeyBinding b) => !a.Equals(b);

        // Lettres ASCII et chiffres, commençant par une lettre (noms de KeyCode).
        private static bool IsKeyName(string? key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength || !IsLetter(key[0]))
            {
                return false;
            }
            for (int i = 1; i < key.Length; i++)
            {
                if (!IsLetter(key[i]) && (key[i] < '0' || key[i] > '9'))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsLetter(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
    }
}
