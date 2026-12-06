using System;

namespace Sim.Tactical.Map
{
    /// <summary>
    /// Masque d'obstacles d'une cellule de <see cref="TacticalMap"/>, sur un octet (T-S2-01). Les deux bits
    /// reprennent les drapeaux des décors (T-S2-02) : bloque le passage, bloque la vue. Bits libres : 2 à 7.
    /// </summary>
    [Flags]
    public enum BlockerFlags : byte
    {
        None = 0,
        Movement = 1 << 0,
        Vision = 1 << 1,
    }
}
