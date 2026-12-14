using System;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Lancer de rayon contre un véhicule (T-S5-02), sans allocation. Coque et tourelle sont des <see cref="OrientedBox"/> ;
    /// la face franchie donne la face de blindage (+X avant, -X arrière, ±Y flancs, +Z toit, -Z plancher) et la pente de la
    /// face (<see cref="ArmorFace.SlopeDeg"/>) incline la normale sans changer la boîte : avant, flancs et arrière penchés
    /// vers l'intérieur par le haut, toit et plancher relevés vers l'avant. Contre plusieurs véhicules, passer par
    /// <see cref="VehicleGrid"/> (présélection), jamais par une boucle sur tous.
    /// </summary>
    public static class VehicleHitTest
    {
        private static readonly Fix DegToRad = Fix.Pi / (Fix)180;

        /// <summary>Boîte de la coque : posée au sol sous <see cref="VehiclePose.Position"/>, cap de la coque.</summary>
        public static OrientedBox HullBox(VehicleGeometry geometry, in VehiclePose pose)
        {
            FVec3 half = geometry.HullSize / (Fix)2;
            return new OrientedBox(pose.Position + new FVec3(Fix.Zero, Fix.Zero, half.Z), half, pose.HullYaw);
        }

        /// <summary>Boîte de la tourelle : posée sur le toit de la coque, cap de la coque plus celui de la tourelle.</summary>
        public static OrientedBox TurretBox(VehicleGeometry geometry, in VehiclePose pose)
        {
            if (!geometry.HasTurret)
            {
                throw new InvalidOperationException(geometry.Id + " : pas de tourelle");
            }
            OrientedBox hull = HullBox(geometry, pose);
            FVec3 half = geometry.TurretSize / (Fix)2;
            FVec3 center = hull.ToWorld(new FVec3(geometry.TurretOffset.X, geometry.TurretOffset.Y, hull.HalfSize.Z + half.Z));
            return new OrientedBox(center, half, pose.HullYaw + pose.TurretYaw);
        }

        /// <summary>
        /// Première face de blindage (coque ou tourelle) franchie par le segment [from, to] ; faux si le segment manque le
        /// véhicule ou part de l'intérieur d'une boîte. Égalité exacte entre coque et tourelle : la coque.
        /// </summary>
        public static bool Raycast(VehicleDefinition definition, VehicleGeometry geometry, in VehiclePose pose, FVec3 from, FVec3 to, out ArmorHit hit)
        {
            hit = default;
            OrientedBox hull = HullBox(geometry, pose);
            bool found = hull.IntersectSegment(from, to, out Fix t, out _, out BoxFace face) && face != BoxFace.Inside;
            OrientedBox box = hull;
            VehiclePart part = VehiclePart.Hull;
            if (geometry.HasTurret)
            {
                OrientedBox turret = TurretBox(geometry, pose);
                if (turret.IntersectSegment(from, to, out Fix tt, out _, out BoxFace tf) && tf != BoxFace.Inside && (!found || tt < t))
                {
                    found = true;
                    t = tt;
                    face = tf;
                    box = turret;
                    part = VehiclePart.Turret;
                }
            }
            if (!found)
            {
                return false;
            }
            ArmorSide side = SideOf(face);
            ArmorFace armor = definition.Armor(part, side);
            FVec3 normal = box.ToWorldDirection(LocalNormal(face, armor.SlopeDeg));
            hit = new ArmorHit(t, from + ((to - from) * t), part, side, armor, normal);
            return true;
        }

        /// <summary>
        /// Boîtes internes (composants, puis postes) traversées par le segment [from, to], écrites dans
        /// <paramref name="output"/> par entrée croissante (égalité : composants d'abord, rang croissant) ; rend leur nombre.
        /// <paramref name="output"/> doit pouvoir les contenir toutes (composants + postes).
        /// </summary>
        public static int InternalHits(VehicleGeometry geometry, in VehiclePose pose, FVec3 from, FVec3 to, Span<InternalHit> output)
        {
            if (output.Length < geometry.Components.Count + geometry.Crew.Count)
            {
                throw new ArgumentException("InternalHits : tampon trop petit pour " + geometry.Id, nameof(output));
            }
            OrientedBox hull = HullBox(geometry, pose);
            OrientedBox turret = geometry.HasTurret ? TurretBox(geometry, pose) : hull;
            int count = 0;
            for (int i = 0; i < geometry.Components.Count; i++)
            {
                count = Test(geometry.Components[i], InternalKind.Component, i, hull, turret, from, to, output, count);
            }
            for (int i = 0; i < geometry.Crew.Count; i++)
            {
                count = Test(geometry.Crew[i], InternalKind.Crew, i, hull, turret, from, to, output, count);
            }
            return count;
        }

        /// <summary>Normale extérieure unitaire de la face <paramref name="face"/> en axes locaux, inclinée de <paramref name="slopeDeg"/>.</summary>
        public static FVec3 LocalNormal(BoxFace face, Fix slopeDeg)
        {
            Fix c = FixMath.Cos(slopeDeg * DegToRad), s = FixMath.Sin(slopeDeg * DegToRad);
            switch (face)
            {
                case BoxFace.PositiveX: return new FVec3(c, Fix.Zero, s);
                case BoxFace.NegativeX: return new FVec3(-c, Fix.Zero, s);
                case BoxFace.PositiveY: return new FVec3(Fix.Zero, c, s);
                case BoxFace.NegativeY: return new FVec3(Fix.Zero, -c, s);
                case BoxFace.PositiveZ: return new FVec3(s, Fix.Zero, c);
                case BoxFace.NegativeZ: return new FVec3(s, Fix.Zero, -c);
                default: throw new ArgumentOutOfRangeException(nameof(face), "aucune face franchie");
            }
        }

        /// <summary>Face de blindage d'une face de boîte (+X avant, -X arrière, ±Y flancs, +Z toit, -Z plancher).</summary>
        public static ArmorSide SideOf(BoxFace face)
        {
            switch (face)
            {
                case BoxFace.PositiveX: return ArmorSide.Front;
                case BoxFace.NegativeX: return ArmorSide.Rear;
                case BoxFace.PositiveY:
                case BoxFace.NegativeY: return ArmorSide.Side;
                case BoxFace.PositiveZ: return ArmorSide.Top;
                case BoxFace.NegativeZ: return ArmorSide.Bottom;
                default: throw new ArgumentOutOfRangeException(nameof(face), "aucune face franchie");
            }
        }

        // Insère la boîte si elle est traversée (tri par insertion, stable : rang d'appel croissant à entrée égale).
        private static int Test(InternalBox b, InternalKind kind, int index, in OrientedBox hull, in OrientedBox turret, FVec3 from, FVec3 to,
            Span<InternalHit> output, int count)
        {
            OrientedBox part = b.Part == VehiclePart.Hull ? hull : turret;
            var box = new OrientedBox(part.ToWorld(b.Center), b.Size / (Fix)2, part.Cos, part.Sin);
            if (!box.IntersectSegment(from, to, out Fix enter, out Fix exit, out _))
            {
                return count;
            }
            int k = count;
            while (k > 0 && output[k - 1].Enter > enter)
            {
                output[k] = output[k - 1];
                k--;
            }
            output[k] = new InternalHit(kind, index, enter, exit);
            return count + 1;
        }
    }
}
