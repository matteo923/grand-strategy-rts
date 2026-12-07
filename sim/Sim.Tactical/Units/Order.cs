using System;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Ordre donné à un soldat (et, s'il est en formation, à toute son escouade), T-S3-05. Il voyage comme une
    /// <see cref="Command"/> de <c>Core.Sim</c> (taille fixe, sérialisée par les replays et le réseau), jouée au tick où elle
    /// est horodatée : l'interface l'horodate au prochain tick joué, l'ordre agit donc au tick suivant.
    /// <para>
    /// Disposition : <c>Type</c> = <see cref="CommandTypeBase"/> + <see cref="OrderKind"/> ; <c>A</c> = uid du soldat visé
    /// (32 bits bas) + bit 32 = Maj (mis en file) ; <c>B</c>, <c>C</c> = arguments ; <c>D</c> = 0. Arguments : point en
    /// <c>Fix.Raw</c> (B = x, C = y) pour <c>Move</c>, <c>MoveFast</c>, <c>Sneak</c>, <c>Retreat</c> ; angle en
    /// <c>Fix.Raw</c> dans [0, 2π) (B) pour <c>Face</c> ; indice du bâtiment (B) pour <c>Garrison</c> ; uid du soldat suivi
    /// (B) pour <c>Follow</c> ; argument inutilisé = 0. <c>Retreat</c> n'est jamais mis en file.
    /// </para>
    /// </summary>
    public readonly struct Order : IEquatable<Order>
    {
        /// <summary>Type de commande du premier verbe : les ordres occupent <c>CommandTypeBase + 1</c> à <c>+ 8</c>.</summary>
        public const int CommandTypeBase = 0x100;

        private const long QueuedFlag = 1L << 32;

        private Order(OrderKind kind, int soldierUid, bool queued, long b, long c)
        {
            Kind = kind;
            SoldierUid = soldierUid;
            Queued = queued;
            B = b;
            C = c;
        }

        public OrderKind Kind { get; }

        /// <summary>Uid stable du soldat visé (<see cref="Soldiers.UidOf"/>).</summary>
        public int SoldierUid { get; }

        /// <summary>Maj : ajouté à la file de l'unité au lieu de remplacer l'ordre en cours.</summary>
        public bool Queued { get; }

        public long B { get; }

        public long C { get; }

        /// <summary>Point visé (<c>Move</c>, <c>MoveFast</c>, <c>Sneak</c>, <c>Retreat</c>).</summary>
        public FVec2 Point => new FVec2(Fix.FromRaw(B), Fix.FromRaw(C));

        public static Order Move(int soldierUid, FVec2 goal, bool queued) => Make(OrderKind.Move, soldierUid, goal, queued);

        public static Order MoveFast(int soldierUid, FVec2 goal, bool queued) => Make(OrderKind.MoveFast, soldierUid, goal, queued);

        public static Order Sneak(int soldierUid, FVec2 goal, bool queued) => Make(OrderKind.Sneak, soldierUid, goal, queued);

        public static Order Hold(int soldierUid, bool queued) => new Order(OrderKind.Hold, soldierUid, queued, 0, 0);

        public static Order Face(int soldierUid, Fix angle, bool queued) =>
            new Order(OrderKind.Face, soldierUid, queued, angle.Raw, 0);

        public static Order Garrison(int soldierUid, int building, bool queued) =>
            new Order(OrderKind.Garrison, soldierUid, queued, building, 0);

        public static Order Retreat(int soldierUid, FVec2 rally) => Make(OrderKind.Retreat, soldierUid, rally, false);

        public static Order Follow(int soldierUid, int targetUid, bool queued) =>
            new Order(OrderKind.Follow, soldierUid, queued, targetUid, 0);

        /// <summary>Vrai si <paramref name="type"/> est le type d'un ordre (valide ou non).</summary>
        public static bool IsOrderType(int type) => type > CommandTypeBase && type <= CommandTypeBase + (int)OrderKind.Follow;

        /// <summary>Commande horodatée au tick <paramref name="tick"/> (clé : tick, joueur, séquence).</summary>
        public Command ToCommand(long tick, int player, int sequence) =>
            new Command(tick, player, sequence, CommandTypeBase + (int)Kind, (uint)SoldierUid | (Queued ? QueuedFlag : 0), B, C, 0);

        /// <summary>
        /// Décode une commande ; faux si ce n'est pas un ordre ou s'il est mal formé (drapeau inconnu, uid non positif,
        /// argument hors domaine, <c>D</c> non nul, <c>Retreat</c> mis en file). Les bornes de la carte, l'existence du soldat
        /// et du bâtiment sont vérifiées par <see cref="Orders.Apply"/>.
        /// </summary>
        public static bool TryFrom(in Command command, out Order order)
        {
            order = default;
            if (!IsOrderType(command.Type) || command.D != 0 || (command.A >> 33) != 0)
            {
                return false;
            }
            var kind = (OrderKind)(command.Type - CommandTypeBase);
            int uid = unchecked((int)(uint)command.A);
            bool queued = (command.A & QueuedFlag) != 0;
            long b = command.B, c = command.C;
            bool valid = uid > 0;
            switch (kind)
            {
                case OrderKind.Hold:
                    valid &= b == 0 && c == 0;
                    break;
                case OrderKind.Face:
                    valid &= b >= 0 && b < Fix.TwoPi.Raw && c == 0;
                    break;
                case OrderKind.Garrison:
                    valid &= b >= 0 && b <= int.MaxValue && c == 0;
                    break;
                case OrderKind.Follow:
                    valid &= b > 0 && b <= int.MaxValue && c == 0;
                    break;
                case OrderKind.Retreat:
                    valid &= !queued;
                    break;
            }
            if (!valid)
            {
                return false;
            }
            order = new Order(kind, uid, queued, b, c);
            return true;
        }

        public bool Equals(Order other) =>
            Kind == other.Kind && SoldierUid == other.SoldierUid && Queued == other.Queued && B == other.B && C == other.C;

        public override bool Equals(object obj) => obj is Order other && Equals(other);

        public override int GetHashCode() => unchecked(((int)Kind * 31 + SoldierUid) * 31 + (int)B);

        public override string ToString() => $"Order({Kind}, uid {SoldierUid}{(Queued ? ", Maj" : "")}, {B}, {C})";

        private static Order Make(OrderKind kind, int soldierUid, FVec2 point, bool queued) =>
            new Order(kind, soldierUid, queued, point.X.Raw, point.Y.Raw);
    }
}
