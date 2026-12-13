namespace Core.Math
{
    /// <summary>
    /// Boîte orientée 3D (T-S5-02) : centre, demi-dimensions sur les axes locaux et cap (rotation autour de z, la verticale).
    /// Axes locaux : X = (cos, sin, 0) devant, Y = (-sin, cos, 0) à gauche, Z vertical ; bords inclus. Coque et tourelle
    /// d'un véhicule, boîtes internes de composants. Sans allocation ; même domaine conseillé que <see cref="FVec3"/>.
    /// </summary>
    public readonly struct OrientedBox
    {
        public readonly FVec3 Center;
        public readonly FVec3 HalfSize;

        /// <summary>Cosinus et sinus du cap (repère local → monde).</summary>
        public readonly Fix Cos;
        public readonly Fix Sin;

        public OrientedBox(FVec3 center, FVec3 halfSize, Fix yaw)
            : this(center, halfSize, FixMath.Cos(yaw), FixMath.Sin(yaw))
        {
        }

        public OrientedBox(FVec3 center, FVec3 halfSize, Fix cos, Fix sin)
        {
            Center = center;
            HalfSize = halfSize;
            Cos = cos;
            Sin = sin;
        }

        public FVec3 ToLocalDirection(FVec3 w) => new FVec3((Cos * w.X) + (Sin * w.Y), (Cos * w.Y) - (Sin * w.X), w.Z);

        public FVec3 ToWorldDirection(FVec3 l) => new FVec3((Cos * l.X) - (Sin * l.Y), (Sin * l.X) + (Cos * l.Y), l.Z);

        public FVec3 ToLocal(FVec3 world) => ToLocalDirection(world - Center);

        public FVec3 ToWorld(FVec3 local) => Center + ToWorldDirection(local);

        public bool Contains(FVec3 world)
        {
            FVec3 l = ToLocal(world);
            return Fix.Abs(l.X) <= HalfSize.X && Fix.Abs(l.Y) <= HalfSize.Y && Fix.Abs(l.Z) <= HalfSize.Z;
        }

        /// <summary>
        /// Intersection du segment [from, to] et de la boîte (méthode des plaques). <paramref name="enter"/> et
        /// <paramref name="exit"/> : paramètres dans [0, 1] (point = from + (to - from) t). <paramref name="face"/> : face
        /// locale franchie à l'entrée, <see cref="BoxFace.Inside"/> si <paramref name="from"/> est dans la boîte (un point
        /// posé sur une face y entre par cette face) ; coin exact : le premier axe (x, puis y, puis z). Les bornes restent
        /// des fractions comparées par produits croisés jusqu'à la fin : aucune division par une composante presque nulle.
        /// </summary>
        public bool IntersectSegment(FVec3 from, FVec3 to, out Fix enter, out Fix exit, out BoxFace face)
        {
            FVec3 o = ToLocal(from), d = ToLocalDirection(to - from);
            Fix enNum = Fix.Zero, enDen = Fix.One, exNum = Fix.One, exDen = Fix.One;
            face = BoxFace.Inside;
            enter = Fix.Zero;
            exit = Fix.Zero;
            if (!Slab(o.X, d.X, HalfSize.X, BoxFace.PositiveX, ref enNum, ref enDen, ref exNum, ref exDen, ref face)
                || !Slab(o.Y, d.Y, HalfSize.Y, BoxFace.PositiveY, ref enNum, ref enDen, ref exNum, ref exDen, ref face)
                || !Slab(o.Z, d.Z, HalfSize.Z, BoxFace.PositiveZ, ref enNum, ref enDen, ref exNum, ref exDen, ref face))
            {
                face = BoxFace.Inside;
                return false;
            }
            enter = enNum / enDen;
            exit = exNum / exDen;
            return true;
        }

        // Une plaque |o + d t| <= h : resserre [entrée, sortie] (fractions à dénominateur positif) ; faux si vide.
        private static bool Slab(Fix o, Fix d, Fix h, BoxFace positive, ref Fix enNum, ref Fix enDen, ref Fix exNum, ref Fix exDen, ref BoxFace face)
        {
            if (d == Fix.Zero)
            {
                return o >= -h && o <= h;
            }
            Fix den, num0, num1;
            BoxFace entry;
            if (d > Fix.Zero)
            {
                den = d;
                num0 = -h - o;
                num1 = h - o;
                entry = positive + 1; // face négative de l'axe
            }
            else
            {
                den = -d;
                num0 = o - h;
                num1 = o + h;
                entry = positive;
            }
            Fix later = (num0 * enDen) - (enNum * den);
            if (later > Fix.Zero || (later == Fix.Zero && face == BoxFace.Inside && num0 >= Fix.Zero))
            {
                enNum = num0;
                enDen = den;
                face = entry;
            }
            if ((num1 * exDen) < (exNum * den))
            {
                exNum = num1;
                exDen = den;
            }
            return (enNum * exDen) <= (exNum * enDen);
        }
    }
}
