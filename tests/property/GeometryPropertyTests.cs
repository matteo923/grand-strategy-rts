// T-S1-02 : propriétés de la géométrie : symétrie segment-segment, parcours de grille contigu
// de la cellule de départ à celle d'arrivée, point dans un rectangle comme polygone.
using Core.Math;
using NUnit.Framework;

namespace Tests.Property
{
    [TestFixture]
    public class GeometryPropertyTests
    {
        // Coordonnée dans [-512, 512[ au 1/64 près : produits exacts en Q32.32.
        private static Fix C(short v) => Fix.FromRatio(v, 64);

        private static FVec2 P(short x, short y) => new FVec2(C(x), C(y));

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool SegmentSegment_Symetrique(short ax, short ay, short bx, short by, short cx, short cy, short dx, short dy)
        {
            FVec2 a = P(ax, ay), b = P(bx, by), c = P(cx, cy), d = P(dx, dy);
            return Geometry.SegmentSegment(a, b, c, d, out _) == Geometry.SegmentSegment(c, d, a, b, out _)
                && Geometry.SegmentSegment(a, b, c, d, out _) == Geometry.SegmentSegment(b, a, d, c, out _);
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool GridTraversal_CellulesContigues_DuDepartALArrivee(short ax, short ay, short bx, short by)
        {
            FVec2 a = P(ax, ay), b = P(bx, by);
            Fix size = Fix.FromRatio(3, 2);
            var walk = new GridTraversal(a, b, size);
            int count = 0, px = 0, py = 0;
            while (walk.MoveNext())
            {
                if (count == 0 ? (walk.X, walk.Y) != (Cell(a.X, size), Cell(a.Y, size))
                    : System.Math.Abs(walk.X - px) + System.Math.Abs(walk.Y - py) != 1)
                {
                    return false;
                }
                px = walk.X;
                py = walk.Y;
                count++;
            }
            int expected = 1 + System.Math.Abs(Cell(b.X, size) - Cell(a.X, size)) + System.Math.Abs(Cell(b.Y, size) - Cell(a.Y, size));
            return count == expected && (px, py) == (Cell(b.X, size), Cell(b.Y, size));
        }

        [FsCheck.NUnit.Property(MaxTest = 1000)]
        public bool PointInPolygon_Rectangle_CommeLaBoite(short ax, short ay, short bx, short by, short px, short py)
        {
            FBounds2 box = FBounds2.FromPoints(P(ax, ay), P(bx, by));
            FVec2[] polygon = { box.Min, new FVec2(box.Max.X, box.Min.Y), box.Max, new FVec2(box.Min.X, box.Max.Y) };
            FVec2 p = P(px, py);
            return Geometry.PointInPolygon(p, polygon) == box.Contains(p);
        }

        private static int Cell(Fix v, Fix size) => (int)System.Math.Floor(v.Raw / (double)size.Raw);
    }
}
