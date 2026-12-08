using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Ordres de l'infanterie sous forme de <see cref="Command"/> sérialisables (T-S3-05), appliqués par
    /// <see cref="InfantrySimulation"/> au tick où ils sont horodatés : l'interface les horodate au tick suivant.
    /// A = uid du soldat. <c>Move</c> : B et C = destination (<see cref="Fix.Raw"/> en m), D = allure (0 marche = Move,
    /// 1 course = MoveFast, 2 = Sneak, accroupi). <c>Face</c> et <c>Retreat</c> : B et C = point. <c>Garrison</c> : B = rang
    /// de la maison. <c>Follow</c> : B = uid du soldat suivi. <c>Hold</c> : rien. <see cref="QueuedFlag"/> dans le type
    /// (Maj) : l'ordre attend la fin des précédents au lieu de les remplacer. Le type 2 est la formation (T-S3-04).
    /// </summary>
    public static class InfantryCommands
    {
        /// <summary>Type « aller à » : <c>Move</c>, <c>MoveFast</c> et <c>Sneak</c> selon D.</summary>
        public const int MoveType = 1;

        public const int HoldType = 3;

        public const int FaceType = 4;

        public const int GarrisonType = 5;

        public const int RetreatType = 6;

        public const int FollowType = 7;

        /// <summary>Drapeau « mis en file » (Maj), ajouté au type.</summary>
        public const int QueuedFlag = 1 << 16;

        /// <summary>Valeur de D d'un <c>Move</c> pour <c>Sneak</c> (après les valeurs de <see cref="Gait"/>).</summary>
        public const long SneakPace = 2;

        /// <summary>Commande « aller à » du soldat <paramref name="soldierUid"/>, pour le tick <paramref name="tick"/>.</summary>
        public static Command Move(long tick, int player, int sequence, int soldierUid, FVec2 destination, Gait gait) =>
            new Command(tick, player, sequence, MoveType, soldierUid, destination.X.Raw, destination.Y.Raw, (long)gait);

        public static Command MoveFast(long tick, int player, int sequence, int soldierUid, FVec2 destination) =>
            Move(tick, player, sequence, soldierUid, destination, Gait.Run);

        public static Command Sneak(long tick, int player, int sequence, int soldierUid, FVec2 destination) =>
            new Command(tick, player, sequence, MoveType, soldierUid, destination.X.Raw, destination.Y.Raw, SneakPace);

        public static Command Hold(long tick, int player, int sequence, int soldierUid) =>
            new Command(tick, player, sequence, HoldType, soldierUid, 0, 0, 0);

        public static Command Face(long tick, int player, int sequence, int soldierUid, FVec2 point) =>
            new Command(tick, player, sequence, FaceType, soldierUid, point.X.Raw, point.Y.Raw, 0);

        public static Command Garrison(long tick, int player, int sequence, int soldierUid, int house) =>
            new Command(tick, player, sequence, GarrisonType, soldierUid, house, 0, 0);

        public static Command Retreat(long tick, int player, int sequence, int soldierUid, FVec2 point) =>
            new Command(tick, player, sequence, RetreatType, soldierUid, point.X.Raw, point.Y.Raw, 0);

        public static Command Follow(long tick, int player, int sequence, int soldierUid, int targetUid) =>
            new Command(tick, player, sequence, FollowType, soldierUid, targetUid, 0, 0);

        /// <summary>Même ordre, mis en file (Maj).</summary>
        public static Command Queued(in Command c) =>
            new Command(c.Tick, c.Player, c.Sequence, c.Type | QueuedFlag, c.A, c.B, c.C, c.D);

        public static bool IsQueued(in Command c) => (c.Type & QueuedFlag) != 0;

        /// <summary>Genre de l'ordre, ou <see cref="OrderKind.None"/> si la commande n'est pas un ordre connu.</summary>
        public static OrderKind KindOf(in Command c)
        {
            switch (c.Type & ~QueuedFlag)
            {
                case MoveType:
                    return c.D == (long)Gait.Walk ? OrderKind.Move
                        : c.D == (long)Gait.Run ? OrderKind.MoveFast
                        : c.D == SneakPace ? OrderKind.Sneak : OrderKind.None;
                case HoldType:
                    return OrderKind.Hold;
                case FaceType:
                    return OrderKind.Face;
                case GarrisonType:
                    return OrderKind.Garrison;
                case RetreatType:
                    return OrderKind.Retreat;
                case FollowType:
                    return OrderKind.Follow;
                default:
                    return OrderKind.None;
            }
        }
    }
}
