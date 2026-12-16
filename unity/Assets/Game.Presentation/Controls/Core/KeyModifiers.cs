using System;

namespace Game.Presentation.Controls
{
    /// <summary>Touches de modification d'un raccourci (T-S6-08) ; ordre d'écriture canonique : Ctrl, Alt, Shift.</summary>
    [Flags]
    public enum KeyModifiers
    {
        None = 0,
        Ctrl = 1,
        Alt = 2,
        Shift = 4,
    }
}
