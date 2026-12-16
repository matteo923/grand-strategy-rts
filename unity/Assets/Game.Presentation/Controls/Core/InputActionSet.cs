using System;
using Core.Data;

namespace Game.Presentation.Controls
{
    /// <summary>
    /// Actions d'entrée de <c>data/base/input/input_actions.json</c> (T-S6-08), triées par identifiant (ordre ordinal) : nom
    /// affiché, contexte, touches par défaut ; touches réservées de l'écran de remappage. Deux actions sont en conflit si elles
    /// ont le même contexte ou si l'une est globale ; les touches par défaut ne doivent pas l'être. Sans <c>UnityEngine</c>.
    /// </summary>
    public sealed class InputActionSet
    {
        /// <summary>Contexte lu partout : en conflit avec tous les autres.</summary>
        public const string GlobalContext = "global";

        private readonly string[] _ids;
        private readonly string[] _names;
        private readonly string[] _contexts;
        private readonly KeyBinding[] _defaults; // action * Slots + emplacement

        private InputActionSet(JsonValue root)
        {
            Slots = root.Get("slots").AsInt();
            CancelKey = Parse(root.Get("cancel_key"));
            ClearKey = Parse(root.Get("clear_key"));
            if (Slots < 1 || CancelKey.IsEmpty || ClearKey.IsEmpty || CancelKey == ClearKey)
            {
                throw root.Error("emplacements positifs, touches d'annulation et d'effacement distinctes attendus");
            }
            JsonValue contexts = root.Get("contexts");
            var known = new string[contexts.Count];
            for (int i = 0; i < known.Length; i++)
            {
                known[i] = contexts[i].AsString();
            }
            JsonValue entries = root.Get("entries");
            int n = entries.Count;
            _ids = new string[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                _ids[i] = entries[i].Get("id").AsString();
                order[i] = i;
            }
            Array.Sort((string[])_ids.Clone(), order, StringComparer.Ordinal);
            Array.Sort(_ids, StringComparer.Ordinal);
            _names = new string[n];
            _contexts = new string[n];
            _defaults = new KeyBinding[n * Slots];
            for (int i = 0; i < n; i++)
            {
                JsonValue e = entries[order[i]];
                if (i > 0 && _ids[i] == _ids[i - 1])
                {
                    throw e.Error("action en double : " + _ids[i]);
                }
                _names[i] = e.Get("name").AsString();
                _contexts[i] = e.Get("context").AsString();
                if (Array.IndexOf(known, _contexts[i]) < 0)
                {
                    throw e.Error("contexte inconnu : " + _contexts[i]);
                }
                JsonValue keys = e.Get("keys");
                if (keys.Count > Slots)
                {
                    throw keys.Error($"au plus {Slots} touches par action");
                }
                for (int s = 0; s < keys.Count; s++)
                {
                    KeyBinding b = Parse(keys[s]);
                    if (IsReserved(b))
                    {
                        throw keys[s].Error("touche réservée à l'écran de remappage : " + b);
                    }
                    _defaults[(i * Slots) + s] = b;
                }
            }
            for (int a = 0; a < _defaults.Length; a++)
            {
                for (int b = a + 1; b < _defaults.Length; b++)
                {
                    if (!_defaults[a].IsEmpty && _defaults[a] == _defaults[b] && Conflict(a / Slots, b / Slots))
                    {
                        throw root.Error($"touche par défaut {_defaults[a]} partagée par {_ids[a / Slots]} et {_ids[b / Slots]}");
                    }
                }
            }
        }

        /// <summary>Touches par action.</summary>
        public int Slots { get; }

        public int Count => _ids.Length;

        /// <summary>Annule la capture d'une touche dans l'écran de remappage ; jamais assignable (seule, sans modification).</summary>
        public KeyBinding CancelKey { get; }

        /// <summary>Efface l'emplacement en cours de capture ; jamais assignable (seule, sans modification).</summary>
        public KeyBinding ClearKey { get; }

        public static InputActionSet Load(IJsonReader reader, string text, string source) => new InputActionSet(reader.Parse(text, source));

        public string IdAt(int action) => _ids[action];

        /// <summary>Clé de localisation du nom affiché.</summary>
        public string NameAt(int action) => _names[action];

        public string ContextAt(int action) => _contexts[action];

        public KeyBinding DefaultAt(int action, int slot) => _defaults[(action * Slots) + slot];

        /// <summary>Indice d'une action (dichotomie ordinale), -1 si inconnue.</summary>
        public int IndexOf(string id)
        {
            int i = Array.BinarySearch(_ids, id, StringComparer.Ordinal);
            return i < 0 ? -1 : i;
        }

        /// <summary>Vrai si les deux actions ne peuvent partager une touche (même contexte, ou l'une globale).</summary>
        public bool Conflict(int a, int b) =>
            _contexts[a] == _contexts[b] || _contexts[a] == GlobalContext || _contexts[b] == GlobalContext;

        public bool IsReserved(KeyBinding binding) => binding == CancelKey || binding == ClearKey;

        private static KeyBinding Parse(JsonValue v)
        {
            if (!KeyBinding.TryParse(v.AsString(), out KeyBinding b))
            {
                throw v.Error("touche mal écrite : « " + v.AsString() + " » ([Ctrl+][Alt+][Shift+]<nom KeyCode>)");
            }
            return b;
        }
    }
}
