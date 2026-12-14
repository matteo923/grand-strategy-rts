using System;
using Core.Math;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Balistique et pénétration (T-S5-03), fonctions pures sans allocation (règles : <see cref="BallisticsRules"/>).
    /// <para>Formules (roadmap S5) : T_eff = t / cos θ avec cos θ = -d·n ; m = P(d) × U / (T_eff × K_mat), calculée comme
    /// P(d) × U × cos θ / (t × K_mat) ; percée si m ≥ 1. P(d) : table de l'obus interpolée linéairement, bornée au premier et
    /// au dernier point (charge creuse : table constante) ; explosif : calibre × <see cref="BallisticsRules.HighExplosiveMmPerCaliberMm"/>.
    /// Ricochet si θ dépasse le seuil du type d'obus (cos θ &lt; cos seuil ; seuil de 90° : jamais), sauf surcalibre
    /// (calibre ≥ <see cref="BallisticsRules.OvermatchRatio"/> × t). Face ouverte (t = 0) : toujours percée, m infini.</para>
    /// <para>Cas de référence : <c>tests/golden/penetration_cases.json</c> (perforant, charge creuse, explosif ; distance
    /// dans et hors table ; 0°, 60°, 69° à 73° ; surcalibre ; trois aciers ; tirages bas et haut ; face ouverte).</para>
    /// </summary>
    public static class Ballistics
    {
        private static readonly Fix DegToRad = Fix.Pi / (Fix)180;
        private static readonly Fix RightAngle = (Fix)90;

        // En dessous, T_eff = t / cos θ déborderait : épaisseur effective infinie.
        private static readonly Fix MinCos = Fix.FromRatio(1, 65536);

        // Au-delà, ResolveShot refuse le véhicule (tampon de pile) : bien plus que tout véhicule de l'époque.
        private const int MaxInternalBoxes = 64;

        /// <summary>cos d'un angle en degrés, calculé comme <see cref="VehicleHitTest.LocalNormal"/> (mêmes arrondis).</summary>
        public static Fix CosOfDegrees(Fix degrees) => FixMath.Cos(degrees * DegToRad);

        /// <summary>P(d) : pénétration à 0° de <paramref name="shell"/> à <paramref name="rangeM"/> m, en mm.</summary>
        public static Fix PenetrationAt(ShellDefinition shell, Fix rangeM, BallisticsRules rules)
        {
            if (shell.Kind == ShellKind.HighExplosive)
            {
                return shell.CaliberMm * rules.HighExplosiveMmPerCaliberMm;
            }
            int n = shell.PenetrationPointCount;
            if (rangeM <= shell.PenetrationRange(0))
            {
                return shell.PenetrationMm(0);
            }
            for (int i = 1; i < n; i++)
            {
                Fix r1 = shell.PenetrationRange(i);
                if (rangeM <= r1)
                {
                    Fix r0 = shell.PenetrationRange(i - 1), p0 = shell.PenetrationMm(i - 1), p1 = shell.PenetrationMm(i);
                    return p0 + ((p1 - p0) * (rangeM - r0) / (r1 - r0));
                }
            }
            return shell.PenetrationMm(n - 1);
        }

        /// <summary>
        /// Résolution contre une face, tirage <paramref name="roll"/> (U) donné : ricochet, arrêt ou pénétration, sans
        /// dégât interne (<see cref="ShotResult.ComponentHits"/> et <see cref="ShotResult.CrewHits"/> nuls).
        /// </summary>
        public static ShotResult Penetrate(ShellDefinition shell, Fix rangeM, Fix cosAngle, ArmorFace face, BallisticsRules rules, Fix roll)
        {
            Fix p = PenetrationAt(shell, rangeM, rules);
            Fix t = face.ThicknessMm;
            if (t == Fix.Zero)
            {
                return new ShotResult(ShotOutcome.Penetrated, rangeM, cosAngle, p, roll, Fix.Zero, Fix.MaxValue, 0, 0);
            }
            Fix cos = Fix.Max(cosAngle, Fix.Zero);
            Fix effective = cos < MinCos ? Fix.MaxValue : t / cos;
            Fix margin = Margin(p, roll, cos, t, rules.MaterialFactor(face.Material));
            bool ricochet = Ricochets(shell, cosAngle, t, rules);
            ShotOutcome outcome = ricochet ? ShotOutcome.Ricochet : margin >= Fix.One ? ShotOutcome.Penetrated : ShotOutcome.Stopped;
            return new ShotResult(outcome, rangeM, cosAngle, p, roll, effective, margin, 0, 0);
        }

        /// <summary>
        /// Chance de percer (T-S5-09), pure et sans tirage, pour la jauge au survol : probabilité que <see cref="Penetrate"/>
        /// donne <see cref="ShotOutcome.Penetrated"/>, U étant uniforme sur [<see cref="BallisticsRules.RollMin"/>,
        /// <see cref="BallisticsRules.RollMax"/>]. Face ouverte : 1 ; ricochet ou cos θ ≤ 0 : 0. Sinon la face est percée dès
        /// que U ≥ U* = T_eff × K_mat / P(d) : chance = (U_max − U*) / (U_max − U_min), bornée à [0, 1] ; exactement 1 si le
        /// tirage le plus bas perce et 0 si le plus haut ne perce pas (mêmes arrondis que <see cref="Penetrate"/>).
        /// </summary>
        public static Fix EstimatePenetrationChance(ShellDefinition shell, Fix rangeM, Fix cosAngle, ArmorFace face, BallisticsRules rules)
        {
            Fix t = face.ThicknessMm;
            if (t == Fix.Zero)
            {
                return Fix.One;
            }
            if (cosAngle <= Fix.Zero || Ricochets(shell, cosAngle, t, rules))
            {
                return Fix.Zero;
            }
            Fix p = PenetrationAt(shell, rangeM, rules);
            Fix k = rules.MaterialFactor(face.Material);
            if (Margin(p, rules.RollMin, cosAngle, t, k) >= Fix.One)
            {
                return Fix.One;
            }
            if (Margin(p, rules.RollMax, cosAngle, t, k) < Fix.One)
            {
                return Fix.Zero;
            }
            // Ici P(d) × U_max × cos θ ≥ t × K_mat > 0 : U* est dans ]U_min, U_max], sans débordement.
            Fix needed = t * k / (p * cosAngle);
            Fix chance = (rules.RollMax - needed) / (rules.RollMax - rules.RollMin);
            return Fix.Min(Fix.One, Fix.Max(Fix.Zero, chance));
        }

        /// <summary>
        /// <see cref="EstimatePenetrationChance(ShellDefinition, Fix, Fix, ArmorFace, BallisticsRules)"/> pour le tir parti de
        /// <paramref name="shooter"/> vers <paramref name="hitPoint"/> : distance et cos θ = -d·n calculés comme
        /// <see cref="ResolveShot"/>.
        /// </summary>
        public static Fix EstimatePenetrationChance(ShellDefinition shell, FVec3 shooter, in ArmorHit hitPoint, BallisticsRules rules)
        {
            FVec3 delta = hitPoint.Point - shooter;
            Fix range = delta.Length;
            if (range == Fix.Zero)
            {
                throw new ArgumentException("EstimatePenetrationChance : tireur au point d'impact", nameof(shooter));
            }
            FVec3 d = delta / range;
            return EstimatePenetrationChance(shell, range, -FVec3.Dot(d, hitPoint.Normal), hitPoint.Face, rules);
        }

        // m = P(d) × U × cos θ / (t × K_mat) : un seul calcul pour Penetrate et EstimatePenetrationChance (mêmes arrondis).
        private static Fix Margin(Fix p, Fix roll, Fix cos, Fix t, Fix k) => p * roll * cos / (t * k);

        // Ricochet : angle au-delà du seuil du type d'obus (90° : jamais), sauf surcalibre.
        private static bool Ricochets(ShellDefinition shell, Fix cosAngle, Fix t, BallisticsRules rules) =>
            rules.RicochetDeg(shell.Kind) < RightAngle && cosAngle < rules.RicochetCos(shell.Kind) && shell.CaliberMm < rules.OvermatchRatio * t;

        /// <summary>Équipiers touchés par les éclats pour la marge <paramref name="margin"/> : plancher(m × par marge), entre 1 et le maximum.</summary>
        public static int CrewHitCount(Fix margin, BallisticsRules rules)
        {
            if (margin >= (Fix)rules.MaxCrewHits / rules.CrewHitsPerMargin)
            {
                return rules.MaxCrewHits;
            }
            return System.Math.Max(1, (int)(margin * rules.CrewHitsPerMargin));
        }

        /// <summary>
        /// Résout le tir de <paramref name="shell"/>, parti de <paramref name="shooter"/> (bouche du canon, m), contre la face
        /// <paramref name="hitPoint"/> du véhicule <paramref name="target"/> à la pose <paramref name="pose"/> (lancer de
        /// <see cref="VehicleHitTest.Raycast"/> ou <see cref="VehicleGrid.Raycast"/>). Tirages sur <paramref name="rng"/> (flux
        /// <c>tir</c>), dans cet ordre : U toujours ; puis, si la face est percée, le nombre de composants. Après pénétration :
        /// les premiers composants traversés par le prolongement du tir sont écrits dans <paramref name="components"/> (ordre de
        /// la trajectoire), et les postes de la partie percée les plus proches du point d'impact (égalité : rang croissant)
        /// dans <paramref name="crew"/>, au nombre de <see cref="CrewHitCount"/>. Tampons d'au moins
        /// <see cref="BallisticsRules.MaxComponentHits"/> et <see cref="BallisticsRules.MaxCrewHits"/> cases.
        /// </summary>
        public static ShotResult ResolveShot(ShellDefinition shell, FVec3 shooter, VehicleGeometry target, in VehiclePose pose, in ArmorHit hitPoint,
            BallisticsRules rules, Pcg32 rng, Span<int> components, Span<int> crew)
        {
            if (components.Length < rules.MaxComponentHits || crew.Length < rules.MaxCrewHits)
            {
                throw new ArgumentException("ResolveShot : tampons trop petits");
            }
            int boxes = target.Components.Count + target.Crew.Count;
            if (boxes > MaxInternalBoxes)
            {
                throw new ArgumentException(target.Id + " : trop de boîtes internes pour ResolveShot", nameof(target));
            }
            FVec3 delta = hitPoint.Point - shooter;
            Fix range = delta.Length;
            if (range == Fix.Zero)
            {
                throw new ArgumentException("ResolveShot : tireur au point d'impact", nameof(shooter));
            }
            FVec3 d = delta / range;
            Fix roll = rules.RollMin + ((rules.RollMax - rules.RollMin) * rng.NextFix());
            ShotResult r = Penetrate(shell, range, -FVec3.Dot(d, hitPoint.Normal), hitPoint.Face, rules, roll);
            if (r.Outcome != ShotOutcome.Penetrated)
            {
                return r;
            }

            int wanted = rng.NextInt(rules.MinComponentHits, rules.MaxComponentHits + 1);
            Span<InternalHit> path = stackalloc InternalHit[MaxInternalBoxes];
            int n = VehicleHitTest.InternalHits(target, pose, hitPoint.Point, hitPoint.Point + (d * (target.BoundingRadius * (Fix)2)), path);
            int componentHits = 0;
            for (int i = 0; i < n && componentHits < wanted; i++)
            {
                if (path[i].Kind == InternalKind.Component)
                {
                    components[componentHits++] = path[i].Index;
                }
            }

            int crewHits = NearestCrew(target, pose, hitPoint, CrewHitCount(r.Margin, rules), crew);
            return new ShotResult(r.Outcome, r.RangeM, r.CosAngle, r.PenetrationMm, r.Roll, r.EffectiveThicknessMm, r.Margin, componentHits, crewHits);
        }

        // Écrit dans output les postes de la partie percée les plus proches de l'impact (au plus wanted) ; rend leur nombre.
        private static int NearestCrew(VehicleGeometry target, in VehiclePose pose, in ArmorHit hit, int wanted, Span<int> output)
        {
            OrientedBox part = hit.Part == VehiclePart.Turret ? VehicleHitTest.TurretBox(target, pose) : VehicleHitTest.HullBox(target, pose);
            int count = 0;
            while (count < wanted)
            {
                int best = -1;
                Fix bestDistance = Fix.Zero;
                for (int i = 0; i < target.Crew.Count; i++)
                {
                    InternalBox box = target.Crew[i];
                    if (box.Part != hit.Part || output.Slice(0, count).IndexOf(i) >= 0)
                    {
                        continue;
                    }
                    Fix distance = FVec3.DistanceSquared(part.ToWorld(box.Center), hit.Point);
                    if (best < 0 || distance < bestDistance)
                    {
                        best = i;
                        bestDistance = distance;
                    }
                }
                if (best < 0)
                {
                    break;
                }
                output[count++] = best;
            }
            return count;
        }
    }
}
