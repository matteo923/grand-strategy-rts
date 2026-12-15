using System;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Entrée directe d'un joueur sur le soldat qu'il contrôle (T-S6-01), une par tick (20 Hz). Tout est entier : la caméra
    /// (en flottants) quantifie avant d'envoyer. Axes de déplacement dans le repère de la carte (X est, Y nord) en
    /// 1/<see cref="AxisScale"/> (−1 024 à 1 024 ; vecteur plus long que 1 ramené à 1). Lacet en 1/<see cref="AngleUnitsPerTurn"/>
    /// de tour depuis l'est, sens trigonométrique (0 à 65 535) ; site de −90° à +90° (−16 384 à 16 384), transporté pour la
    /// visée des véhicules (T-S6-03), pas encore lu par l'infanterie.
    /// Commande (<see cref="CommandType"/>) : A = uid (32 bits bas) | boutons &lt;&lt; 32 | posture &lt;&lt; 40 ; B = axe X (32 bits
    /// bas, signé) | axe Y &lt;&lt; 32 ; C = lacet ; D = site.
    /// </summary>
    public readonly struct DirectInput : IEquatable<DirectInput>
    {
        /// <summary>Type de la commande d'entrée directe (prendre : 9, relâcher : 10, voir <see cref="DirectControl"/>).</summary>
        public const int CommandType = 11;

        public const int AxisScale = 1024;

        public const int AngleUnitsPerTurn = 65536;

        private const int MaxPitch = AngleUnitsPerTurn / 4;

        public DirectInput(int soldierUid, int moveX, int moveY, int yaw, int pitch, DirectButtons buttons, Posture posture)
        {
            SoldierUid = soldierUid;
            MoveX = moveX;
            MoveY = moveY;
            Yaw = yaw;
            Pitch = pitch;
            Buttons = buttons;
            Posture = posture;
        }

        public int SoldierUid { get; }

        public int MoveX { get; }

        public int MoveY { get; }

        public int Yaw { get; }

        public int Pitch { get; }

        public DirectButtons Buttons { get; }

        /// <summary>Posture voulue : appliquée quand elle change d'une entrée à l'autre (un réflexe n'est pas annulé sans geste).</summary>
        public Posture Posture { get; }

        /// <summary>Angle quantifié en radians (point fixe).</summary>
        public static Fix AngleToRadians(int units) => Fix.TwoPi * (Fix)units / (Fix)AngleUnitsPerTurn;

        /// <summary>Lacet ramené dans [0, <see cref="AngleUnitsPerTurn"/>).</summary>
        public static int WrapYaw(int units) => units & (AngleUnitsPerTurn - 1);

        /// <summary>Site borné à ±90°.</summary>
        public static int ClampPitch(int units) => Math.Max(-MaxPitch, Math.Min(MaxPitch, units));

        public Command ToCommand(long tick, int player, int sequence) =>
            new Command(tick, player, sequence, CommandType,
                (uint)SoldierUid | ((long)Buttons << 32) | ((long)Posture << 40),
                (uint)MoveX | ((long)MoveY << 32), Yaw, Pitch);

        /// <summary>Lit une commande d'entrée directe ; faux pour un autre type ou une valeur hors bornes.</summary>
        public static bool TryParse(in Command command, out DirectInput input)
        {
            input = default;
            long a = command.A;
            int uid = unchecked((int)(a & 0xFFFFFFFFL));
            long buttons = (a >> 32) & 0xFF, posture = a >> 40;
            int x = unchecked((int)(command.B & 0xFFFFFFFFL)), y = (int)(command.B >> 32);
            if (command.Type != CommandType || uid <= 0 || buttons > 15 || posture < 0 || posture > (long)Posture.Prone
                || Math.Abs(x) > AxisScale || Math.Abs(y) > AxisScale || command.C < 0 || command.C >= AngleUnitsPerTurn
                || command.D < -MaxPitch || command.D > MaxPitch)
            {
                return false;
            }
            input = new DirectInput(uid, x, y, (int)command.C, (int)command.D, (DirectButtons)buttons, (Posture)posture);
            return true;
        }

        public bool Equals(DirectInput other) =>
            SoldierUid == other.SoldierUid && MoveX == other.MoveX && MoveY == other.MoveY && Yaw == other.Yaw && Pitch == other.Pitch
            && Buttons == other.Buttons && Posture == other.Posture;

        public override bool Equals(object obj) => obj is DirectInput other && Equals(other);

        public override int GetHashCode() => unchecked((((SoldierUid * 31) + MoveX) * 31 + MoveY) * 31 + Yaw);

        public override string ToString() =>
            $"DirectInput(uid={SoldierUid}, move=({MoveX}, {MoveY}), yaw={Yaw}, pitch={Pitch}, {Buttons}, {Posture})";
    }
}
