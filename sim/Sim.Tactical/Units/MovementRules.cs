using System;
using Core.Data;
using Core.Math;
using Sim.Tactical.Map;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Règles de mouvement des fantassins (T-S3-02), lues dans <c>data/base/units/movement.json</c> et
    /// <c>data/base/units/roles.json</c> (schémas <c>data/schemas/movement.schema.json</c>, <c>roles.schema.json</c>).
    /// Vitesse effective (m/s) = vitesse de base (posture, allure) × sol × bois dense × pente forte × rôle lourd ; un sol de
    /// multiplicateur nul est infranchissable à pied. Le rôle d'un soldat est le rang de son identifiant dans le registre
    /// des rôles (ordre ordinal). Immuable.
    /// </summary>
    public sealed class MovementRules
    {
        /// <summary>Noms des sols dans les données, rangés comme les valeurs de <see cref="GroundType"/>.</summary>
        private static readonly string[] GroundNames =
            { "grass", "road", "mud", "snow", "sand", "rock", "shallow_water", "deep_water", "cobblestone" };

        private readonly Fix[] _ground = new Fix[GroundNames.Length];
        private readonly Fix _walk;
        private readonly Fix _run;
        private readonly Fix _crouched;
        private readonly Fix _prone;
        private readonly DataRegistry<bool> _roles;

        private MovementRules(JsonValue root, DataRegistry<bool> roles)
        {
            _roles = roles;
            JsonValue speeds = root.Get("speeds_mps");
            Fix maxSpeed = (Fix)20;
            _walk = Number(speeds, "walk", Fix.Zero, maxSpeed);
            _run = Number(speeds, "run", Fix.Zero, maxSpeed);
            _crouched = Number(speeds, "crouched", Fix.Zero, maxSpeed);
            _prone = Number(speeds, "prone", Fix.Zero, maxSpeed);

            JsonValue grounds = root.Get("grounds");
            var seen = new bool[GroundNames.Length];
            for (int i = 0; i < grounds.Count; i++)
            {
                JsonValue node = grounds[i].Get("ground");
                int g = Array.IndexOf(GroundNames, node.AsString());
                if (g < 0 || seen[g])
                {
                    throw node.Error($"sol « {node.AsString()} » inconnu ou en double");
                }
                seen[g] = true;
                _ground[g] = Number(grounds[i], "multiplier", Fix.Zero, Fix.One);
            }
            int missing = Array.IndexOf(seen, false);
            if (missing >= 0)
            {
                throw grounds.Error($"multiplicateur du sol « {GroundNames[missing]} » absent");
            }
            DenseWoodMultiplier = Number(root, "dense_wood_multiplier", Fix.Zero, Fix.One);
            JsonValue slope = root.Get("steep_slope");
            JsonValue above = slope.Get("above_percent");
            SteepSlopeAbovePercent = above.AsInt();
            if (SteepSlopeAbovePercent < 0)
            {
                throw above.Error("seuil de pente négatif");
            }
            SteepSlopeMultiplier = Number(slope, "multiplier", Fix.Zero, Fix.One);
            HeavyRoleMultiplier = Number(root, "heavy_role_multiplier", Fix.Zero, Fix.One);
            JsonValue separation = root.Get("separation");
            SeparationRadius = Number(separation, "radius_m", Fix.FromRatio(1, 20), (Fix)2);
            SeparationPushFraction = Number(separation, "push_fraction", Fix.Zero, Fix.One);
            SeparationSidestepFraction = Number(separation, "sidestep_fraction", Fix.Zero, Fix.One);
        }

        public Fix DenseWoodMultiplier { get; }

        /// <summary>Pente (%) au-delà de laquelle, strictement, <see cref="SteepSlopeMultiplier"/> s'applique.</summary>
        public int SteepSlopeAbovePercent { get; }

        public Fix SteepSlopeMultiplier { get; }

        public Fix HeavyRoleMultiplier { get; }

        /// <summary>Rayon d'un soldat (m) : deux soldats à moins de deux rayons se chevauchent.</summary>
        public Fix SeparationRadius { get; }

        /// <summary>Part du chevauchement corrigée par tick (moitié pour chacun des deux soldats).</summary>
        public Fix SeparationPushFraction { get; }

        /// <summary>Pas de côté, en part du recul, quand l'un des deux soldats qui se chevauchent se déplace.</summary>
        public Fix SeparationSidestepFraction { get; }

        /// <summary>Nombre de rôles ; un rôle est un rang dans [0, <see cref="RoleCount"/>).</summary>
        public int RoleCount => _roles.Count;

        public static MovementRules Load(IJsonReader reader, string movementText, string movementSource, string rolesText,
            string rolesSource)
        {
            if (reader == null)
            {
                throw new ArgumentNullException(nameof(reader));
            }
            DataRegistry<bool> roles = DataRegistry<bool>.Load(reader, rolesText, rolesSource, e => e.Get("heavy").AsBool());
            return new MovementRules(reader.Parse(movementText, movementSource), roles);
        }

        /// <summary>Rang du rôle d'identifiant <paramref name="id"/> (<c>KeyNotFoundException</c> s'il est inconnu).</summary>
        public int RoleIndexOf(string id) => _roles.IndexOf(id);

        public bool IsHeavy(int role)
        {
            if ((uint)role >= (uint)_roles.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(role), role, $"rôle inconnu ({_roles.Count} rôles)");
            }
            return _roles[role];
        }

        /// <summary>Vitesse de base (m/s) : marche ou course debout, sinon celle de la posture, quelle que soit l'allure.</summary>
        public Fix BaseSpeed(Posture posture, Gait gait)
        {
            switch (posture)
            {
                case Posture.Standing:
                    return gait == Gait.Run ? _run : _walk;
                case Posture.Crouched:
                    return _crouched;
                case Posture.Prone:
                    return _prone;
                default:
                    throw new ArgumentOutOfRangeException(nameof(posture), posture, "posture inconnue");
            }
        }

        /// <summary>Multiplicateur du sol ; zéro : infranchissable à pied.</summary>
        public Fix GroundMultiplier(GroundType ground) => _ground[(int)ground];

        private static Fix Number(JsonValue parent, string key, Fix min, Fix max)
        {
            JsonValue node = parent.Get(key);
            Fix value = node.AsFix();
            if (value < min || value > max)
            {
                throw node.Error($"« {key} » vaut {value}, attendu entre {min} et {max}");
            }
            return value;
        }
    }
}
