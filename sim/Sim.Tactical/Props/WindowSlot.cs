using System;

namespace Sim.Tactical.Props
{
    /// <summary>
    /// Emplacement de fenêtre pour la garnison (T-S2-02) : position dans le repère local du bâtiment, en centimètres,
    /// origine au coin de l'emprise, x le long de la largeur, y le long de la profondeur.
    /// </summary>
    public readonly struct WindowSlot : IEquatable<WindowSlot>
    {
        public readonly int XCm;
        public readonly int YCm;

        public WindowSlot(int xCm, int yCm)
        {
            XCm = xCm;
            YCm = yCm;
        }

        public bool Equals(WindowSlot other) => XCm == other.XCm && YCm == other.YCm;

        public override bool Equals(object obj) => obj is WindowSlot other && Equals(other);

        public override int GetHashCode() => unchecked((XCm * 397) ^ YCm);

        public override string ToString() => $"({XCm} cm, {YCm} cm)";
    }
}
