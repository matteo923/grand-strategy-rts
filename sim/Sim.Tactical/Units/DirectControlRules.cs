using System;
using Core.Data;
using Core.Math;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Règles du contrôle direct (T-S6-01), lues dans <c>data/base/units/direct_control.json</c> (schéma
    /// <c>data/schemas/direct_control.schema.json</c>) : demi-angle du cône de visée dans lequel le tir direct choisit sa cible.
    /// </summary>
    public sealed class DirectControlRules
    {
        private static readonly string[] Keys = { "aim_cone_deg", "certainty", "sources" };

        private DirectControlRules(JsonValue root)
        {
            for (int i = 0; i < root.Count; i++)
            {
                if (Array.IndexOf(Keys, root.NameAt(i)) < 0)
                {
                    throw root.ValueAt(i).Error($"clé « {root.NameAt(i)} » inconnue");
                }
            }
            JsonValue node = root.Get("aim_cone_deg");
            AimConeDegrees = node.AsFix();
            if (AimConeDegrees < Fix.FromRatio(1, 2) || AimConeDegrees > (Fix)45)
            {
                throw node.Error($"« aim_cone_deg » vaut {AimConeDegrees}, attendu entre 0,5 et 45");
            }
            AimConeCos = FixMath.Cos(AimConeDegrees * Fix.Pi / (Fix)180);
        }

        /// <summary>Demi-angle du cône de visée, en degrés.</summary>
        public Fix AimConeDegrees { get; }

        /// <summary>Cosinus du demi-angle : un ennemi est dans le cône si cos(écart à l'axe) ≥ cette valeur.</summary>
        public Fix AimConeCos { get; }

        public static DirectControlRules Load(IJsonReader reader, string text, string source)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            return new DirectControlRules(reader.Parse(text, source));
        }
    }
}
