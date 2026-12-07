using System;
using System.IO;
using Core.Math;
using Core.Sim;

namespace Sim.Tactical.Units
{
    /// <summary>
    /// Soldats d'une bataille tactique (T-S3-01), en tableaux parallèles de capacité fixe, indexés par rang d'ajout :
    /// uid, uid de l'unité stratégique d'origine, position et vitesse (m et m/tick, repère de la carte), orientation
    /// (rad dans [0, 2π)), posture, état, escouade, rôle et points de vie.
    /// <para>
    /// Uid : attribué ici, de 1 en 1 à partir de 1, jamais réutilisé (sauvegardé avec le compteur). Un soldat n'est
    /// jamais retiré : mort, il reste à son indice (le pont compte les pertes par uid d'origine) ; l'indice est donc
    /// stable lui aussi et les uid sont croissants avec l'indice (<see cref="IndexOf"/> par dichotomie).
    /// </para>
    /// <para>
    /// Aucune valeur de jeu ici : points de vie initiaux et rôle (rang dans un registre de données, plus tard)
    /// sont fournis par l'appelant. Aucune allocation après la construction ; boucles chaudes par
    /// <see cref="Positions"/> et <see cref="Velocities"/>.
    /// </para>
    /// </summary>
    public sealed class Soldiers
    {
        /// <summary>Taille minimale d'un soldat dans un snapshot, en octets (borne de <see cref="SnapshotReader.ReadCount"/>).</summary>
        private const int RecordSize = 4 + 8 + 16 + 16 + 8 + 1 + 1 + 4 + 4 + 4;

        private readonly int[] _uid;
        private readonly long[] _originUnitUid;
        private readonly FVec2[] _position;
        private readonly FVec2[] _velocity;
        private readonly Fix[] _facing;
        private readonly Posture[] _posture;
        private readonly SoldierState[] _state;
        private readonly int[] _squad;
        private readonly int[] _role;
        private readonly int[] _hitPoints;
        private int _nextUid = 1;

        public Soldiers(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _uid = new int[capacity];
            _originUnitUid = new long[capacity];
            _position = new FVec2[capacity];
            _velocity = new FVec2[capacity];
            _facing = new Fix[capacity];
            _posture = new Posture[capacity];
            _state = new SoldierState[capacity];
            _squad = new int[capacity];
            _role = new int[capacity];
            _hitPoints = new int[capacity];
        }

        public int Count { get; private set; }

        public int Capacity => _uid.Length;

        /// <summary>Positions des <see cref="Count"/> soldats, en lecture et écriture (boucles chaudes).</summary>
        public Span<FVec2> Positions => _position.AsSpan(0, Count);

        /// <summary>Vitesses des <see cref="Count"/> soldats, en lecture et écriture (boucles chaudes).</summary>
        public Span<FVec2> Velocities => _velocity.AsSpan(0, Count);

        /// <summary>
        /// Ajoute un soldat debout, inactif, immobile, avec <paramref name="hitPoints"/> points de vie ; rend son indice.
        /// <paramref name="originUnitUid"/> : uid de l'unité stratégique d'origine (0 : aucune).
        /// </summary>
        public int Add(long originUnitUid, int squad, int role, FVec2 position, Fix facing, int hitPoints)
        {
            if (originUnitUid < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(originUnitUid), originUnitUid, "uid d'unité négatif");
            }
            if (squad < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(squad), squad, "escouade négative");
            }
            if (role < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(role), role, "rôle négatif");
            }
            if (hitPoints <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(hitPoints), hitPoints, "points de vie initiaux > 0 attendus");
            }
            CheckFacing(facing);
            if (Count == Capacity)
            {
                throw new InvalidOperationException($"capacité de {Capacity} soldats atteinte");
            }
            if (_nextUid == int.MaxValue)
            {
                throw new InvalidOperationException("uid épuisés");
            }
            int i = Count++;
            _uid[i] = _nextUid++;
            _originUnitUid[i] = originUnitUid;
            _position[i] = position;
            _velocity[i] = FVec2.Zero;
            _facing[i] = facing;
            _posture[i] = Posture.Standing;
            _state[i] = SoldierState.Idle;
            _squad[i] = squad;
            _role[i] = role;
            _hitPoints[i] = hitPoints;
            return i;
        }

        /// <summary>Indice du soldat d'uid <paramref name="uid"/>, ou -1 (dichotomie : uid croissants avec l'indice).</summary>
        public int IndexOf(int uid)
        {
            int lo = 0;
            int hi = Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int u = _uid[mid];
                if (u == uid)
                {
                    return mid;
                }
                if (u < uid)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            return -1;
        }

        public int UidOf(int soldier) => _uid[Check(soldier)];

        public long OriginUnitUidOf(int soldier) => _originUnitUid[Check(soldier)];

        public FVec2 PositionOf(int soldier) => _position[Check(soldier)];

        public FVec2 VelocityOf(int soldier) => _velocity[Check(soldier)];

        public Fix FacingOf(int soldier) => _facing[Check(soldier)];

        public Posture PostureOf(int soldier) => _posture[Check(soldier)];

        public SoldierState StateOf(int soldier) => _state[Check(soldier)];

        public int SquadOf(int soldier) => _squad[Check(soldier)];

        public int RoleOf(int soldier) => _role[Check(soldier)];

        public int HitPointsOf(int soldier) => _hitPoints[Check(soldier)];

        public bool IsDead(int soldier) => _state[Check(soldier)] == SoldierState.Dead;

        public void SetPosition(int soldier, FVec2 position) => _position[Check(soldier)] = position;

        public void SetVelocity(int soldier, FVec2 velocity) => _velocity[Check(soldier)] = velocity;

        public void SetFacing(int soldier, Fix facing)
        {
            CheckFacing(facing);
            _facing[Check(soldier)] = facing;
        }

        public void SetPosture(int soldier, Posture posture)
        {
            if ((byte)posture > (byte)Posture.Prone)
            {
                throw new ArgumentOutOfRangeException(nameof(posture), posture, "posture inconnue");
            }
            _posture[Check(soldier)] = posture;
        }

        /// <summary>Change l'état ; un soldat mort le reste (<see cref="InvalidOperationException"/>).</summary>
        public void SetState(int soldier, SoldierState state)
        {
            if ((byte)state > (byte)SoldierState.Dead)
            {
                throw new ArgumentOutOfRangeException(nameof(state), state, "état inconnu");
            }
            if (_state[Check(soldier)] == SoldierState.Dead && state != SoldierState.Dead)
            {
                throw new InvalidOperationException($"soldat {_uid[soldier]} mort : état définitif");
            }
            _state[soldier] = state;
        }

        /// <summary>Retire <paramref name="amount"/> points de vie (borné à 0) ; vrai si ce coup tue le soldat (état mort).</summary>
        public bool ApplyDamage(int soldier, int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "dégâts négatifs");
            }
            int before = _hitPoints[Check(soldier)];
            int after = amount >= before ? 0 : before - amount;
            _hitPoints[soldier] = after;
            if (after == 0)
            {
                bool killed = _state[soldier] != SoldierState.Dead;
                _state[soldier] = SoldierState.Dead;
                return killed;
            }
            return false;
        }

        /// <summary>Écrit l'état (compteur d'uid, nombre, puis tous les champs de chaque soldat) dans le hash.</summary>
        public void WriteHash(StateHasher hasher)
        {
            hasher.Write(_nextUid);
            hasher.Write(Count);
            for (int i = 0; i < Count; i++)
            {
                hasher.Write(_uid[i]);
                hasher.Write(_originUnitUid[i]);
                hasher.Write(_position[i].X);
                hasher.Write(_position[i].Y);
                hasher.Write(_velocity[i].X);
                hasher.Write(_velocity[i].Y);
                hasher.Write(_facing[i]);
                hasher.Write((byte)_posture[i]);
                hasher.Write((byte)_state[i]);
                hasher.Write(_squad[i]);
                hasher.Write(_role[i]);
                hasher.Write(_hitPoints[i]);
            }
        }

        /// <summary>Écrit capacité, compteur d'uid et soldats, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            writer.WriteInt32(Capacity);
            writer.WriteInt32(_nextUid);
            writer.WriteCount(Count);
            for (int i = 0; i < Count; i++)
            {
                writer.WriteInt32(_uid[i]);
                writer.WriteInt64(_originUnitUid[i]);
                writer.WriteFix(_position[i].X);
                writer.WriteFix(_position[i].Y);
                writer.WriteFix(_velocity[i].X);
                writer.WriteFix(_velocity[i].Y);
                writer.WriteFix(_facing[i]);
                writer.WriteByte((byte)_posture[i]);
                writer.WriteByte((byte)_state[i]);
                writer.WriteInt32(_squad[i]);
                writer.WriteInt32(_role[i]);
                writer.WriteInt32(_hitPoints[i]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/> ; tout invariant violé : <see cref="InvalidDataException"/>.</summary>
        public static Soldiers Load(SnapshotReader reader)
        {
            int capacity = reader.ReadInt32();
            int nextUid = reader.ReadInt32();
            if (capacity < 0 || nextUid < 1)
            {
                throw new InvalidDataException($"soldats : capacité {capacity} ou compteur d'uid {nextUid} invalide");
            }
            int count = reader.ReadCount(RecordSize);
            if (count > capacity)
            {
                throw new InvalidDataException($"soldats : {count} pour une capacité de {capacity}");
            }
            var s = new Soldiers(capacity) { _nextUid = nextUid, Count = count };
            for (int i = 0; i < count; i++)
            {
                s._uid[i] = reader.ReadInt32();
                s._originUnitUid[i] = reader.ReadInt64();
                s._position[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                s._velocity[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                s._facing[i] = reader.ReadFix();
                s._posture[i] = (Posture)reader.ReadByte();
                s._state[i] = (SoldierState)reader.ReadByte();
                s._squad[i] = reader.ReadInt32();
                s._role[i] = reader.ReadInt32();
                s._hitPoints[i] = reader.ReadInt32();
                if (s._uid[i] < 1 || s._uid[i] >= nextUid || (i > 0 && s._uid[i] <= s._uid[i - 1])
                    || s._originUnitUid[i] < 0 || s._facing[i] < Fix.Zero || s._facing[i] >= Fix.TwoPi
                    || (byte)s._posture[i] > (byte)Posture.Prone || (byte)s._state[i] > (byte)SoldierState.Dead
                    || s._squad[i] < 0 || s._role[i] < 0 || s._hitPoints[i] < 0
                    || (s._hitPoints[i] == 0 && s._state[i] != SoldierState.Dead))
                {
                    throw new InvalidDataException($"soldats : enregistrement {i} invalide");
                }
            }
            return s;
        }

        private static void CheckFacing(Fix facing)
        {
            if (facing < Fix.Zero || facing >= Fix.TwoPi)
            {
                throw new ArgumentOutOfRangeException(nameof(facing), facing.Raw, "orientation attendue dans [0, 2π) radians");
            }
        }

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat inconnu ({Count} présents)");
            }
            return soldier;
        }
    }
}
