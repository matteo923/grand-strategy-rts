using System;

namespace Core.Math
{
    /// <summary>
    /// Vecteur 2D en <see cref="Fix"/>. Les produits arrondissent comme <see cref="Fix"/> ; les longueurs
    /// passent par <see cref="FixMath.Sqrt"/>. Domaine conseillé : composantes et différences sous 2^15,
    /// pour que produits scalaires et carrés de longueurs restent sous 2^31 (dépassement de <see cref="Fix"/>).
    /// </summary>
    public readonly struct FVec2 : IEquatable<FVec2>
    {
        public readonly Fix X;
        public readonly Fix Y;

        public FVec2(Fix x, Fix y)
        {
            X = x;
            Y = y;
        }

        public static readonly FVec2 Zero = new FVec2(Fix.Zero, Fix.Zero);

        public static FVec2 operator +(FVec2 a, FVec2 b) => new FVec2(a.X + b.X, a.Y + b.Y);
        public static FVec2 operator -(FVec2 a, FVec2 b) => new FVec2(a.X - b.X, a.Y - b.Y);
        public static FVec2 operator -(FVec2 a) => new FVec2(-a.X, -a.Y);
        public static FVec2 operator *(FVec2 a, Fix k) => new FVec2(a.X * k, a.Y * k);
        public static FVec2 operator *(Fix k, FVec2 a) => new FVec2(a.X * k, a.Y * k);
        public static FVec2 operator /(FVec2 a, Fix k) => new FVec2(a.X / k, a.Y / k);
        public static bool operator ==(FVec2 a, FVec2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(FVec2 a, FVec2 b) => !(a == b);

        public static Fix Dot(FVec2 a, FVec2 b) => (a.X * b.X) + (a.Y * b.Y);

        /// <summary>Produit vectoriel 2D (composante z) : positif si <paramref name="b"/> est à gauche de <paramref name="a"/>.</summary>
        public static Fix Cross(FVec2 a, FVec2 b) => (a.X * b.Y) - (a.Y * b.X);

        public static Fix DistanceSquared(FVec2 a, FVec2 b) => (a - b).LengthSquared;

        public Fix LengthSquared => Dot(this, this);

        public Fix Length => FixMath.Sqrt(LengthSquared);

        /// <summary>Vecteur de même direction et de longueur 1 ; le vecteur nul reste nul.</summary>
        public FVec2 Normalized()
        {
            Fix length = Length;
            return length == Fix.Zero ? Zero : this / length;
        }

        public bool Equals(FVec2 other) => this == other;
        public override bool Equals(object obj) => obj is FVec2 other && this == other;
        public override int GetHashCode() => unchecked((X.GetHashCode() * 397) ^ Y.GetHashCode());
        public override string ToString() => "(" + X.ToString() + ", " + Y.ToString() + ")";
    }
}
