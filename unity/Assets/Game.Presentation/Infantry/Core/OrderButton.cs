using Sim.Tactical.Units;

namespace Game.Presentation.Infantry
{
    /// <summary>Bouton de la barre d'ordres (T-S6-05).</summary>
    public readonly struct OrderButton
    {
        public OrderButton(OrderGroup group, int row, OrderAction action, FormationShape formation, string labelKey, string hotkey,
            bool enabled, bool needsCursor)
        {
            Group = group;
            Row = row;
            Action = action;
            Formation = formation;
            LabelKey = labelKey;
            Hotkey = hotkey;
            Enabled = enabled;
            NeedsCursor = needsCursor;
        }

        public OrderGroup Group { get; }

        /// <summary>Rangée dans la barre (0 en haut).</summary>
        public int Row { get; }

        public OrderAction Action { get; }

        /// <summary>Forme demandée (action <see cref="OrderAction.Formation"/> seulement).</summary>
        public FormationShape Formation { get; }

        /// <summary>Clé de localisation du nom (<c>data/loc/*/hud.json</c>).</summary>
        public string LabelKey { get; }

        /// <summary>Raccourci clavier actuel (noms de touches, non traduits ; remappage en T-S6-08).</summary>
        public string Hotkey { get; }

        /// <summary>Faux : ordre pas encore livré (bouton grisé).</summary>
        public bool Enabled { get; }

        /// <summary>Vrai : l'ordre vise un point ou une unité sous le curseur ; il se donne au clavier, curseur sur la carte.</summary>
        public bool NeedsCursor { get; }
    }
}
