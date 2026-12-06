using System.Collections.Generic;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Segment d'un type de bâtiment (T-S2-02) : mur, toit ou étage, à un niveau (0 = rez-de-chaussée), avec ses points
    /// de vie et, pour un mur, ses emplacements de fenêtres pour la garnison. Immuable.
    /// </summary>
    public sealed class BuildingSegment
    {
        private readonly WindowSlot[] _windows;

        internal BuildingSegment(SegmentKind kind, int level, int hitPoints, WindowSlot[] windows)
        {
            Kind = kind;
            Level = level;
            HitPoints = hitPoints;
            _windows = windows;
        }

        public SegmentKind Kind { get; }

        public int Level { get; }

        /// <summary>Points de vie d'un segment neuf (au moins 1).</summary>
        public int HitPoints { get; }

        /// <summary>Fenêtres de garnison, dans l'ordre du fichier ; vide sauf pour un mur.</summary>
        public IReadOnlyList<WindowSlot> Windows => _windows;
    }
}
