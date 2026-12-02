using System;

namespace Core.Math
{
    /// <summary>
    /// Vecteur 3D en <see cref="Fix"/>, mêmes règles que <see cref="FVec2"/> (arrondi de <see cref="Fix"/>,
    /// composantes conseillées sous 2^15). Repère : z vers le haut, <c>Cross(x, y) = z</c>.
    /// </summary>
    public readonly struct FVec3 : IEquatable<FVec3>
    {
        public readonly Fix X;
        public readonly Fix Y;
        public readonly Fix Z;

        public FVec3(Fix x, Fix y, Fix z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly FVec3 Zero = new FVec3(Fix.Zero, Fix.Zero, Fix.Zero);

        public static FVec3 operator +(FVec3 a, FVec3 b) => new FVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static FVec3 operator -(FVec3 a, FVec3 b) => new FVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static FVec3 operator -(FVec3 a) => new FVec3(-a.X, -a.Y, -a.Z);
        public static FVec3 operator *(FVec3 a, Fix k) => new FVec3(a.X * k, a.Y * k, a.Z * k);
        public static FVec3 operator *(Fix k, FVec3 a) => new FVec3(a.X * k, a.Y * k, a.Z * k);
        public static FVec3 operator /(FVec3 a, Fix k) => new FVec3(a.X / k, a.Y / k, a.Z / k);
        public static bool operator ==(FVec3 a, FVec3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(FVec3 a, FVec3 b) => !(a == b);

        public static Fix Dot(FVec3 a, FVec3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

        public static FVec3 Cross(FVec3 a, FVec3 b) =>
            new FVec3((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

        public static Fix DistanceSquared(FVec3 a, FVec3 b) => (a - b).LengthSquared;

        public Fix LengthSquared => Dot(this, this);

        public Fix Length => FixMath.Sqrt(LengthSquared);

        /// <summary>Vecteur de même direction et de longueur 1 ; le vecteur nul reste nul.</summary>
        public FVec3 Normalized()
        {
            Fix length = Length;
            return length == Fix.Zero ? Zero : this / length;
        }

        public bool Equals(FVec3 other) => this == other;
        public override bool Equals(object obj) => obj is FVec3 other && this == other;
        public override int GetHashCode() => unchecked((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397) ^ Z.GetHashCode());
        public override string ToString() => "(" + X.ToString() + ", " + Y.ToString() + ", " + Z.ToString() + ")";
    }
}
