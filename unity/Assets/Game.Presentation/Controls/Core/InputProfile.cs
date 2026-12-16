using System;
using System.Text;
using Core.Data;

namespace Game.Presentation.Controls
{
    /// <summary>
    /// Profil de raccourcis (T-S6-08) : les touches de chaque action d'un <see cref="InputActionSet"/>, par emplacement. Un
    /// remappage retire la touche à l'action en conflit (même contexte ou globale, ou autre emplacement de la même action) : un
    /// profil n'a jamais deux actions en conflit sur la même touche. Sauvegarde en JSON déterministe (actions triées, toutes
    /// présentes) ; à la lecture, une action inconnue des données est ignorée et une action absente du fichier garde son défaut.
    /// Sans <c>UnityEngine</c>, compilé aussi par <c>tests/unit</c>.
    /// </summary>
    public sealed class InputProfile
    {
        /// <summary>Version du format de fichier.</summary>
        public const int Version = 1;

        private readonly KeyBinding[] _bindings; // action * Slots + emplacement

        private InputProfile(InputActionSet set, string name)
        {
            if (!InputProfileStore.IsValidName(name))
            {
                throw new ArgumentException("nom de profil invalide : " + name, nameof(name));
            }
            Set = set;
            Name = name;
            _bindings = new KeyBinding[set.Count * set.Slots];
            ResetAll();
        }

        public InputActionSet Set { get; }

        public string Name { get; }

        public static InputProfile CreateDefault(InputActionSet set, string name) => new InputProfile(set, name);

        public static InputProfile Load(InputActionSet set, IJsonReader reader, string text, string source)
        {
            JsonValue root = reader.Parse(text, source);
            if (root.Get("version").AsInt() != Version)
            {
                throw root.Get("version").Error($"version de profil {Version} attendue");
            }
            JsonValue name = root.Get("name");
            if (!InputProfileStore.IsValidName(name.AsString()))
            {
                throw name.Error("nom de profil invalide (a-z, 0-9, _ et -, 32 caractères au plus)");
            }
            var profile = new InputProfile(set, name.AsString());
            JsonValue bindings = root.Get("bindings");
            for (int i = 0; i < bindings.Count; i++)
            {
                int action = set.IndexOf(bindings.NameAt(i));
                JsonValue keys = bindings.ValueAt(i);
                if (keys.Count > set.Slots)
                {
                    throw keys.Error($"au plus {set.Slots} touches par action");
                }
                var parsed = new KeyBinding[set.Slots];
                for (int s = 0; s < keys.Count; s++)
                {
                    if (!KeyBinding.TryParse(keys[s].AsString(), out parsed[s]))
                    {
                        throw keys[s].Error("touche mal écrite : « " + keys[s].AsString() + " »");
                    }
                }
                if (action < 0)
                {
                    continue; // action retirée des données : ignorée
                }
                for (int s = 0; s < set.Slots; s++)
                {
                    profile.Rebind(action, s, parsed[s]); // touche réservée : refusée, l'emplacement garde son défaut
                }
            }
            return profile;
        }

        public KeyBinding Get(int action, int slot) => _bindings[Index(action, slot)];

        /// <summary>
        /// Pose <paramref name="binding"/> (vide = efface) sur l'emplacement ; refusé pour une touche réservée. La touche est
        /// retirée de l'emplacement qui la portait déjà dans une action en conflit (au plus un, le profil restant sans conflit).
        /// </summary>
        public RebindResult Rebind(int action, int slot, KeyBinding binding)
        {
            int at = Index(action, slot);
            if (Set.IsReserved(binding))
            {
                return RebindResult.Refused;
            }
            int displaced = -1, displacedSlot = -1;
            if (!binding.IsEmpty)
            {
                for (int k = 0; k < _bindings.Length; k++)
                {
                    int other = k / Set.Slots;
                    if (k != at && _bindings[k] == binding && (other == action || Set.Conflict(action, other)))
                    {
                        _bindings[k] = KeyBinding.None;
                        if (displaced < 0)
                        {
                            displaced = other;
                            displacedSlot = k % Set.Slots;
                        }
                    }
                }
            }
            _bindings[at] = binding;
            return new RebindResult(true, displaced, displacedSlot);
        }

        /// <summary>
        /// Vrai si l'emplacement est masqué pour les modifications <paramref name="held"/> : une action en conflit porte la même
        /// touche avec davantage de modifications, toutes enfoncées (Ctrl+V masque V ; Maj+H laisse passer H, mis en file).
        /// </summary>
        public bool Shadowed(int action, int slot, KeyModifiers held)
        {
            KeyBinding b = _bindings[Index(action, slot)];
            for (int k = 0; k < _bindings.Length && !b.IsEmpty; k++)
            {
                KeyBinding o = _bindings[k];
                int other = k / Set.Slots;
                if (o.Key == b.Key && o.Modifiers != b.Modifiers && (o.Modifiers & b.Modifiers) == b.Modifiers && o.Accepts(held, exact: false)
                    && (other == action || Set.Conflict(action, other)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Rétablit toutes les touches par défaut des données.</summary>
        public void ResetAll()
        {
            for (int a = 0; a < Set.Count; a++)
            {
                for (int s = 0; s < Set.Slots; s++)
                {
                    _bindings[(a * Set.Slots) + s] = Set.DefaultAt(a, s);
                }
            }
        }

        /// <summary>Paires d'emplacements en conflit sur la même touche (0 pour tout profil construit par cette classe).</summary>
        public int ConflictCount()
        {
            int count = 0;
            for (int a = 0; a < _bindings.Length; a++)
            {
                for (int b = a + 1; b < _bindings.Length; b++)
                {
                    int x = a / Set.Slots, y = b / Set.Slots;
                    if (!_bindings[a].IsEmpty && _bindings[a] == _bindings[b] && (x == y || Set.Conflict(x, y)))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>JSON du profil : version, nom, toutes les actions triées avec toutes leurs touches (chaîne vide = aucune).</summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"version\": ").Append(Version).Append(",\n  \"name\": \"").Append(Name).Append("\",\n  \"bindings\": {");
            for (int a = 0; a < Set.Count; a++)
            {
                sb.Append(a == 0 ? "\n" : ",\n").Append("    \"").Append(Set.IdAt(a)).Append("\": [");
                for (int s = 0; s < Set.Slots; s++)
                {
                    sb.Append(s == 0 ? "\"" : ", \"").Append(Get(a, s).ToString()).Append('"');
                }
                sb.Append(']');
            }
            return sb.Append("\n  }\n}\n").ToString();
        }

        private int Index(int action, int slot)
        {
            if (action < 0 || action >= Set.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(action));
            }
            if (slot < 0 || slot >= Set.Slots)
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }
            return (action * Set.Slots) + slot;
        }
    }
}
