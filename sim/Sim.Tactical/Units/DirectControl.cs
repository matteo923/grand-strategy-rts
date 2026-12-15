using System;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Contrôle direct des soldats par les joueurs (T-S6-01). Par soldat : joueur qui le tient (−1 : personne) et dernière entrée
    /// (<see cref="DirectInput"/>, collante jusqu'à la suivante : une entrée manquée au tick suivant garde la précédente).
    /// Commandes : <see cref="TakeType"/> (A = uid), <see cref="ReleaseType"/> (rien), <see cref="DirectInput.CommandType"/>.
    /// Un joueur tient au plus un soldat : en prendre un autre relâche le premier ; un soldat tenu par un autre joueur, absent ou
    /// mort est refusé ; une entrée pour un soldat que le joueur ne tient pas est ignorée. Un soldat mort est relâché au début du
    /// tick suivant (<see cref="ReleaseDead"/>) : la vue revient sur son escouade.
    /// <para>
    /// Retrait de l'IA (appliqué par <see cref="InfantrySimulation"/>) : déplacement direct (<see cref="SoldierMovement.SetDirect"/>),
    /// ordres gelés puis repris au relâchement, cible choisie dans le cône de visée et tir seulement gâchette tenue
    /// (<see cref="Combat.FireControl"/>), réflexe « se coucher sous le feu » seulement hors visée (<see cref="IsAiming"/>).
    /// Hash et snapshot : soldats tenus seulement, par indice croissant (rien de tenu : hash inchangé). Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class DirectControl
    {
        public const int TakeType = 9;

        public const int ReleaseType = 10;

        private const int RecordSize = 4 + 4 + 4 + 4 + 4 + 4 + 1 + 1;

        private readonly Soldiers _soldiers;
        private readonly int[] _controller;
        private readonly int[] _moveX;
        private readonly int[] _moveY;
        private readonly int[] _yaw;
        private readonly int[] _pitch;
        private readonly DirectButtons[] _buttons;
        private readonly Posture[] _posture;

        public DirectControl(Soldiers soldiers, DirectControlRules rules)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            int capacity = soldiers.Capacity;
            _controller = new int[capacity];
            _controller.AsSpan().Fill(-1);
            _moveX = new int[capacity];
            _moveY = new int[capacity];
            _yaw = new int[capacity];
            _pitch = new int[capacity];
            _buttons = new DirectButtons[capacity];
            _posture = new Posture[capacity];
        }

        public DirectControlRules Rules { get; }

        public static Command Take(long tick, int player, int sequence, int soldierUid) =>
            new Command(tick, player, sequence, TakeType, soldierUid, 0, 0, 0);

        public static Command Release(long tick, int player, int sequence) =>
            new Command(tick, player, sequence, ReleaseType, 0, 0, 0, 0);

        /// <summary>Soldat tenu par <paramref name="player"/>, ou −1.</summary>
        public int ControlledBy(int player)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_controller[i] == player)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Joueur qui tient le soldat, ou −1.</summary>
        public int ControllerOf(int soldier) => _controller[Check(soldier)];

        public bool IsControlled(int soldier) => _controller[Check(soldier)] >= 0;

        /// <summary>Tenu et en train de viser (bouton <see cref="DirectButtons.Aim"/>).</summary>
        public bool IsAiming(int soldier) => IsControlled(soldier) && (_buttons[soldier] & DirectButtons.Aim) != 0;

        public DirectButtons ButtonsOf(int soldier) => _buttons[Check(soldier)];

        /// <summary>Lacet de visée en radians, dans [0, 2π).</summary>
        public Fix YawOf(int soldier) => DirectInput.AngleToRadians(_yaw[Check(soldier)]);

        /// <summary>Site de visée en radians (±π/2).</summary>
        public Fix PitchOf(int soldier) => DirectInput.AngleToRadians(_pitch[Check(soldier)]);

        /// <summary>Vecteur de déplacement demandé (repère de la carte), de longueur au plus 1.</summary>
        public FVec2 MoveOf(int soldier)
        {
            var v = new FVec2((Fix)_moveX[Check(soldier)] / (Fix)DirectInput.AxisScale, (Fix)_moveY[soldier] / (Fix)DirectInput.AxisScale);
            return v.LengthSquared > Fix.One ? v / v.Length : v;
        }

        /// <summary>
        /// Applique une commande du tick ; une commande d'un autre type ou invalide est ignorée. Rend l'indice du soldat que la
        /// commande vient de relâcher (pour reprendre ses ordres), ou −1.
        /// </summary>
        public int Apply(in Command command)
        {
            int player = command.Player;
            switch (command.Type)
            {
                case TakeType:
                    int soldier = command.A > 0 && command.A <= int.MaxValue ? _soldiers.IndexOf((int)command.A) : -1;
                    if (soldier < 0 || _soldiers.IsDead(soldier) || player < 0 || (_controller[soldier] >= 0 && _controller[soldier] != player))
                    {
                        return -1;
                    }
                    int previous = ControlledBy(player);
                    if (previous == soldier)
                    {
                        return -1;
                    }
                    if (previous >= 0)
                    {
                        Clear(previous);
                    }
                    _controller[soldier] = player;
                    _posture[soldier] = _soldiers.PostureOf(soldier);
                    _yaw[soldier] = DirectInput.WrapYaw((int)(_soldiers.FacingOf(soldier) * (Fix)DirectInput.AngleUnitsPerTurn / Fix.TwoPi));
                    return previous;
                case ReleaseType:
                    int held = ControlledBy(player);
                    if (held >= 0)
                    {
                        Clear(held);
                    }
                    return held;
                case DirectInput.CommandType:
                    if (DirectInput.TryParse(command, out DirectInput input))
                    {
                        Accept(input, player);
                    }
                    return -1;
                default:
                    return -1;
            }
        }

        /// <summary>Relâche les soldats tenus morts (début du tick).</summary>
        public void ReleaseDead()
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_controller[i] >= 0 && _soldiers.IsDead(i))
                {
                    Clear(i);
                }
            }
        }

        /// <summary>
        /// Pose l'état dérivé du tick : déplacement direct (ou son retrait) dans <paramref name="movement"/> et orientation selon le
        /// lacet, par indice croissant.
        /// </summary>
        public void Push(SoldierMovement movement)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_controller[i] >= 0)
                {
                    movement.SetDirect(i, MoveOf(i), (_buttons[i] & DirectButtons.Run) != 0 ? Gait.Run : Gait.Walk);
                    _soldiers.SetFacing(i, YawOf(i));
                }
                else if (movement.IsDirect(i))
                {
                    movement.ClearDirect(i);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_controller[i] < 0)
                {
                    continue;
                }
                hasher.Write(i);
                hasher.Write(_controller[i]);
                hasher.Write(_moveX[i]);
                hasher.Write(_moveY[i]);
                hasher.Write(_yaw[i]);
                hasher.Write(_pitch[i]);
                hasher.Write((byte)_buttons[i]);
                hasher.Write((byte)_posture[i]);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int count = 0;
            for (int i = 0; i < _soldiers.Count; i++)
            {
                count += _controller[i] >= 0 ? 1 : 0;
            }
            writer.WriteCount(count);
            for (int i = 0; i < _soldiers.Count; i++)
            {
                if (_controller[i] >= 0)
                {
                    writer.WriteInt32(i);
                    writer.WriteInt32(_controller[i]);
                    writer.WriteInt32(_moveX[i]);
                    writer.WriteInt32(_moveY[i]);
                    writer.WriteInt32(_yaw[i]);
                    writer.WriteInt32(_pitch[i]);
                    writer.WriteByte((byte)_buttons[i]);
                    writer.WriteByte((byte)_posture[i]);
                }
            }
        }

        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            int last = -1;
            for (int k = 0; k < count; k++)
            {
                int i = reader.ReadInt32();
                int player = reader.ReadInt32();
                if (i <= last || i >= _soldiers.Count || player < 0 || ControlledBy(player) >= 0)
                {
                    throw new InvalidDataException($"contrôle direct : soldat {i} ou joueur {player} invalide");
                }
                last = i;
                _controller[i] = player;
                var input = new DirectInput(_soldiers.UidOf(i), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(),
                    reader.ReadInt32(), (DirectButtons)reader.ReadByte(), (Posture)reader.ReadByte());
                if (!DirectInput.TryParse(input.ToCommand(0, player, 0), out _))
                {
                    throw new InvalidDataException($"contrôle direct : entrée du soldat {i} hors bornes");
                }
                Store(i, input);
                _posture[i] = input.Posture;
            }
        }

        private void Accept(in DirectInput input, int player)
        {
            int soldier = _soldiers.IndexOf(input.SoldierUid);
            if (soldier < 0 || _controller[soldier] != player || _soldiers.IsDead(soldier))
            {
                return;
            }
            Store(soldier, input);
            if (input.Posture != _posture[soldier])
            {
                _posture[soldier] = input.Posture;
                _soldiers.SetPosture(soldier, input.Posture);
            }
        }

        private void Store(int soldier, in DirectInput input)
        {
            _moveX[soldier] = input.MoveX;
            _moveY[soldier] = input.MoveY;
            _yaw[soldier] = input.Yaw;
            _pitch[soldier] = input.Pitch;
            _buttons[soldier] = input.Buttons;
        }

        private void Clear(int soldier)
        {
            _controller[soldier] = -1;
            _moveX[soldier] = _moveY[soldier] = _yaw[soldier] = _pitch[soldier] = 0;
            _buttons[soldier] = DirectButtons.None;
            _posture[soldier] = Posture.Standing;
        }

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)_soldiers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({_soldiers.Count} présents)");
            }
            return soldier;
        }
    }
}
