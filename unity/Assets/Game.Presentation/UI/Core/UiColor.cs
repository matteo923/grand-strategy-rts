#nullable enable
using System;

namespace Game.Presentation.UI
{
    /// <summary>Couleur d'un jeton de thème (T-S6-09) : rouge, vert, bleu, opacité de 0 à 255. Sans <c>UnityEngine</c>.</summary>
    public readonly struct UiColor : IEquatable<UiColor>
    {
        public UiColor(byte r, byte g, byte b, byte a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public byte R { get; }

        public byte G { get; }

        public byte B { get; }

        public byte A { get; }

        public bool Equals(UiColor other) => R == other.R && G == other.G && B == other.B && A == other.A;

        public override bool Equals(object? obj) => obj is UiColor other && Equals(other);

        public override int GetHashCode() => (R << 24) | (G << 16) | (B << 8) | A;

        public override string ToString() => $"rgba({R}, {G}, {B}, {A})";
    }
}
