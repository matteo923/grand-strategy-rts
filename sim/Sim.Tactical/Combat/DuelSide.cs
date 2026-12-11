using System;
using System.Collections.Generic;
using Core.Data;
using Sim.Tactical.Props;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Un camp d'un scénario de duel (T-S4-09) : armes des soldats dans l'ordre de la ligne, couverture devant chacun et mode
    /// de tir de l'escouade. Immuable.
    /// </summary>
    public sealed class DuelSide
    {
        private static readonly string[] Keys = { "soldiers", "cover", "fire_mode" };
        private static readonly string[] CoverNames = { "none", "light", "heavy" };
        private static readonly string[] ModeNames = { "fire_at_will", "return_fire", "hold_fire" };
        private static readonly FireMode[] Modes = { FireMode.FireAtWill, FireMode.ReturnFire, FireMode.HoldFire };

        private readonly string[] _weapons;

        internal DuelSide(JsonValue node, int maxSoldiers)
        {
            for (int i = 0; i < node.Count; i++)
            {
                if (Array.IndexOf(Keys, node.NameAt(i)) < 0)
                {
                    throw node.ValueAt(i).Error($"clé « {node.NameAt(i)} » inconnue");
                }
            }
            JsonValue soldiers = node.Get("soldiers");
            var weapons = new List<string>();
            for (int g = 0; g < soldiers.Count; g++)
            {
                JsonValue group = soldiers[g];
                JsonValue count = group.Get("count");
                int n = count.AsInt();
                if (n < 1 || weapons.Count + n > maxSoldiers)
                {
                    throw count.Error($"« count » vaut {n}, attendu au moins 1 et au plus {maxSoldiers} soldats par camp");
                }
                string weapon = group.Get("weapon").AsString();
                for (int k = 0; k < n; k++)
                {
                    weapons.Add(weapon);
                }
            }
            if (weapons.Count == 0)
            {
                throw soldiers.Error("au moins un soldat par camp");
            }
            _weapons = weapons.ToArray();
            Cover = (CoverLevel)Choice(node.Get("cover"), CoverNames);
            Mode = Modes[Choice(node.Get("fire_mode"), ModeNames)];
        }

        /// <summary>Nombre de soldats du camp.</summary>
        public int Count => _weapons.Length;

        /// <summary>Couverture posée devant chaque soldat, face à l'ennemi.</summary>
        public CoverLevel Cover { get; }

        /// <summary>Mode de tir de chaque soldat.</summary>
        public FireMode Mode { get; }

        /// <summary>Identifiant de l'arme du soldat <paramref name="index"/> de la ligne.</summary>
        public string WeaponAt(int index) => _weapons[index];

        private static int Choice(JsonValue node, string[] names)
        {
            int i = Array.IndexOf(names, node.AsString());
            return i >= 0 ? i : throw node.Error($"« {node.AsString()} » inconnu, attendu : {string.Join(", ", names)}");
        }
    }
}
