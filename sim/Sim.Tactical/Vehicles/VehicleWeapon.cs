using Core.Data;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Arme de bord (T-S5-01), de deux sortes exclusives : arme d'infanterie montée (<see cref="WeaponId"/>, renvoi vers
    /// <c>data/base/weapons/weapons.json</c>, et <see cref="Rounds"/> cartouches) ou canon (<see cref="Designation"/> et
    /// dotation d'obus, renvois vers <c>data/base/weapons/shells.json</c>). Immuable.
    /// </summary>
    public sealed class VehicleWeapon
    {
        private static readonly string[] MountNames = { "turret", "coaxial", "hull", "pintle", "carriage" };
        private static readonly string[] MountedKeys = { "mount", "weapon", "rounds" };
        private static readonly string[] GunKeys = { "mount", "designation", "ammo" };

        private readonly string[] _shells;
        private readonly int[] _rounds;

        private VehicleWeapon(JsonValue node)
        {
            Mount = (WeaponMount)VehicleJson.Enum(node.Get("mount"), MountNames, "montage");
            IsGun = node.TryGet("ammo", out JsonValue ammo);
            bool mounted = node.TryGet("weapon", out _);
            if (IsGun == mounted)
            {
                throw node.Error("arme de bord : soit « weapon » et « rounds », soit « designation » et « ammo »");
            }
            VehicleJson.OnlyKeys(node, IsGun ? GunKeys : MountedKeys);
            if (!IsGun)
            {
                WeaponId = node.Get("weapon").AsString();
                Rounds = VehicleJson.Positive(node, "rounds");
                _shells = System.Array.Empty<string>();
                _rounds = System.Array.Empty<int>();
                return;
            }
            Designation = node.Get("designation").AsString();
            if (ammo.Count == 0)
            {
                throw ammo.Error("canon sans munitions");
            }
            _shells = new string[ammo.Count];
            _rounds = new int[ammo.Count];
            for (int i = 0; i < ammo.Count; i++)
            {
                _shells[i] = ammo[i].Get("shell").AsString();
                _rounds[i] = VehicleJson.Positive(ammo[i], "rounds");
                for (int k = 0; k < i; k++)
                {
                    if (_shells[k] == _shells[i])
                    {
                        throw ammo[i].Error($"obus « {_shells[i]} » en double dans la dotation");
                    }
                }
                Rounds += _rounds[i];
            }
        }

        public WeaponMount Mount { get; }

        /// <summary>Vrai pour un canon (dotation d'obus), faux pour une arme d'infanterie montée.</summary>
        public bool IsGun { get; }

        /// <summary>Arme d'infanterie montée : identifiant <c>weapon.*</c> ; <c>null</c> pour un canon.</summary>
        public string WeaponId { get; }

        /// <summary>Canon : désignation (texte, sans effet de jeu) ; <c>null</c> sinon.</summary>
        public string Designation { get; }

        /// <summary>Cartouches ou coups emportés (canon : somme de la dotation).</summary>
        public int Rounds { get; }

        /// <summary>Nombre de lignes de la dotation d'obus (0 pour une arme d'infanterie montée).</summary>
        public int AmmoCount => _shells.Length;

        /// <summary>Identifiant <c>shell.*</c> de la ligne <paramref name="index"/> de la dotation.</summary>
        public string AmmoShell(int index) => _shells[index];

        /// <summary>Coups emportés de la ligne <paramref name="index"/> de la dotation.</summary>
        public int AmmoRounds(int index) => _rounds[index];

        internal static VehicleWeapon Parse(JsonValue node) => new VehicleWeapon(node);
    }
}
