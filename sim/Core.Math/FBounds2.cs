using System;

namespace Core.Math
{
    /// <summary>Boîte englobante 2D alignée sur les axes, bords inclus (<c>Min &lt;= Max</c> sur chaque axe).</summary>
    public readonly struct FBounds2 : IEquatable<FBounds2>
    {
        public readonly FVec2 Min;
        public readonly FVec2 Max;

        public FBounds2(FVec2 min, FVec2 max)
        {
            if (min.X > max.X || min.Y > max.Y)
            {
                throw new ArgumentException("FBounds2 : Min doit être inférieur ou égal à Max sur chaque axe");
            }
            Min = min;
            Max = max;
        }

        /// <summary>Plus petite boîte contenant les deux points, dans n'importe quel ordre.</summary>
        public static FBounds2 FromPoints(FVec2 a, FVec2 b) =>
            new FBounds2(new FVec2(Fix.Min(a.X, b.X), Fix.Min(a.Y, b.Y)), new FVec2(Fix.Max(a.X, b.X), Fix.Max(a.Y, b.Y)));

        public static FBounds2 Union(FBounds2 a, FBounds2 b) =>
            new FBounds2(new FVec2(Fix.Min(a.Min.X, b.Min.X), Fix.Min(a.Min.Y, b.Min.Y)),
                new FVec2(Fix.Max(a.Max.X, b.Max.X), Fix.Max(a.Max.Y, b.Max.Y)));

        public FVec2 Size => Max - Min;

        public bool Contains(FVec2 p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;

        /// <summary>Vrai si les boîtes ont au moins un point commun (un bord partagé suffit).</summary>
        public bool Intersects(FBounds2 other) =>
            Min.X <= other.Max.X && other.Min.X <= Max.X && Min.Y <= other.Max.Y && other.Min.Y <= Max.Y;

        /// <summary>Plus petite boîte contenant celle-ci et le point.</summary>
        public FBounds2 Encapsulate(FVec2 p) => Union(this, new FBounds2(p, p));

        public static bool operator ==(FBounds2 a, FBounds2 b) => a.Min == b.Min && a.Max == b.Max;
        public static bool operator !=(FBounds2 a, FBounds2 b) => !(a == b);
        public bool Equals(FBounds2 other) => this == other;
        public override bool Equals(object obj) => obj is FBounds2 other && this == other;
        public override int GetHashCode() => unchecked((Min.GetHashCode() * 397) ^ Max.GetHashCode());
        public override string ToString() => "[" + Min.ToString() + " ; " + Max.ToString() + "]";
    }
}
