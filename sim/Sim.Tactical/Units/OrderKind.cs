namespace Sim.Tactical.Units
{
    /// <summary>
    /// Verbe d'un ordre donné à un soldat ou à son escouade (T-S3-05). Valeurs stables : elles entrent dans le type des
    /// commandes (<see cref="Order.CommandTypeBase"/>), donc dans les replays, le hash et les snapshots ; ajouter à la fin.
    /// </summary>
    public enum OrderKind : byte
    {
        /// <summary>Aucun ordre en cours.</summary>
        None = 0,

        /// <summary>Aller au point, debout, au pas.</summary>
        Move = 1,

        /// <summary>Aller au point, debout, en courant.</summary>
        MoveFast = 2,

        /// <summary>Aller au point, accroupi.</summary>
        Sneak = 3,

        /// <summary>S'arrêter sur place (instantané).</summary>
        Hold = 4,

        /// <summary>S'arrêter et se tourner vers un angle (instantané).</summary>
        Face = 5,

        /// <summary>Gagner l'entrée d'un bâtiment et se poster à ses fenêtres.</summary>
        Garrison = 6,

        /// <summary>Repli en courant vers un point : vide la file, jamais mis en file.</summary>
        Retreat = 7,

        /// <summary>Suivre un autre soldat, jusqu'à nouvel ordre.</summary>
        Follow = 8,
    }
}
