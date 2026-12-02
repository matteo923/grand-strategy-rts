using System;

namespace Core.Math
{
    /// <summary>
    /// Tests géométriques 2D en <see cref="Fix"/>, sans allocation ni division dans les décisions quand c'est
    /// possible (comparaisons de produits vectoriels). Même domaine conseillé que <see cref="FVec2"/>.
    /// </summary>
    public static class Geometry
    {
        /// <summary>
        /// Intersection des segments fermés [a, b] et [c, d]. <paramref name="t"/> : paramètre sur [a, b] du premier
        /// point commun (point = a + (b - a) t, t dans [0, 1]). Segments colinéaires qui se recouvrent : début du
        /// recouvrement côté a. Segment réduit à un point : test d'appartenance.
        /// </summary>
        public static bool SegmentSegment(FVec2 a, FVec2 b, FVec2 c, FVec2 d, out Fix t)
        {
            t = Fix.Zero;
            FVec2 r = b - a, s = d - c, qp = c - a;
            Fix denom = FVec2.Cross(r, s), tn = FVec2.Cross(qp, s), un = FVec2.Cross(qp, r);
            if (denom != Fix.Zero)
            {
                if (denom < Fix.Zero)
                {
                    denom = -denom;
                    tn = -tn;
                    un = -un;
                }
                if (tn < Fix.Zero || tn > denom || un < Fix.Zero || un > denom)
                {
                    return false;
                }
                t = tn / denom;
                return true;
            }
            if (tn != Fix.Zero || un != Fix.Zero)
            {
                return false; // parallèles et distincts
            }
            Fix rr = FVec2.Dot(r, r), ss = FVec2.Dot(s, s);
            if (rr == Fix.Zero)
            {
                Fix along = FVec2.Dot(-qp, s); // a projeté sur [c, d], en unités de |s|^2
                return ss == Fix.Zero ? a == c : along >= Fix.Zero && along <= ss;
            }
            Fix t0 = FVec2.Dot(qp, r), t1 = t0 + FVec2.Dot(s, r); // c et d projetés sur [a, b], en unités de |r|^2
            Fix lo = Fix.Min(t0, t1), hi = Fix.Max(t0, t1);
            if (hi < Fix.Zero || lo > rr)
            {
                return false;
            }
            t = Fix.Max(lo, Fix.Zero) / rr;
            return true;
        }

        /// <summary>
        /// Intersection du segment [a, b] et du disque fermé (centre, rayon). <paramref name="t"/> : paramètre
        /// d'entrée dans le disque (0 si a est dedans). Calcul par projection sur la droite, sans le discriminant
        /// b^2 - 4ac de la forme quadratique, qui dépasserait la plage de <see cref="Fix"/> sur une grande carte.
        /// </summary>
        public static bool SegmentCircle(FVec2 a, FVec2 b, FVec2 center, Fix radius, out Fix t)
        {
            t = Fix.Zero;
            FVec2 d = b - a, f = a - center;
            Fix rr = radius * radius, dd = FVec2.Dot(d, d);
            if (dd == Fix.Zero)
            {
                return f.LengthSquared <= rr;
            }
            Fix closest = -FVec2.Dot(f, d) / dd; // paramètre du point de la droite le plus proche du centre
            Fix h2 = (f + (d * closest)).LengthSquared;
            if (h2 > rr)
            {
                return false;
            }
            Fix half = FixMath.Sqrt(rr - h2) / FixMath.Sqrt(dd); // demi-corde, en paramètre
            Fix enter = closest - half;
            if (enter > Fix.One || closest + half < Fix.Zero)
            {
                return false;
            }
            t = Fix.Max(enter, Fix.Zero);
            return true;
        }

        /// <summary>
        /// Point dans un polygone simple (convexe ou non, sommets dans un sens quelconque), règle pair-impair ;
        /// un point sur le bord est dedans. Polygone vide : faux.
        /// </summary>
        public static bool PointInPolygon(FVec2 p, ReadOnlySpan<FVec2> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                FVec2 vi = polygon[i], vj = polygon[j];
                Fix side = FVec2.Cross(vj - vi, p - vi);
                if (side == Fix.Zero && FBounds2.FromPoints(vi, vj).Contains(p))
                {
                    return true;
                }
                // Arête qui franchit l'horizontale du point (demi-ouverte : un sommet n'est compté qu'une fois),
                // à droite du point si celui-ci est à gauche de l'arête orientée vers le haut.
                bool upward = vj.Y > vi.Y;
                if ((vi.Y > p.Y) != (vj.Y > p.Y) && (upward ? side > Fix.Zero : side < Fix.Zero))
                {
                    inside = !inside;
                }
            }
            return inside;
        }
    }
}
