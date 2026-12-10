using System;
using System.IO;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Blessures et soins (T-S4-06), règles <see cref="WoundRules"/>. Par soldat : blessure (<see cref="WoundStatus"/>), ticks de
    /// saignement, et pour un médecin son blessé et l'avancée du soin ; par camp : point d'évacuation (facultatif).
    /// <para>
    /// Blessure légère : le soldat combat, précision × <see cref="WoundRules.LightHitFactor"/>. Blessure grave : état
    /// <see cref="SoldierState.Wounded"/> (au sol, immobile, ni tireur ni cible), couché, points de vie ramenés à
    /// <see cref="WoundRules.SevereHitPoints"/> au plus, puis <see cref="WoundRules.BleedHitPointsPerSecond"/> perdus toutes les
    /// 20 ticks : mort en <see cref="WoundRules.BleedOutSeconds"/> s sans soin (mort signalée au moral avant d'être appliquée).
    /// Médecin = soldat du rôle <see cref="WoundRules.MedicRole"/>, vivant et sans blessure grave : il soigne le blessé grave de son
    /// camp le plus proche à moins de <see cref="WoundRules.MedicRange"/> (il garde le sien tant qu'il est à portée) et ne tire
    /// pas pendant ce temps ; un soin interrompu recommence. Après <see cref="WoundRules.TreatTicks"/> ticks : stabilisé, le
    /// saignement s'arrête, le soldat redevient mobile (couché : il rampe), reste hors de combat (ni tireur ni cible).
    /// Un blessé (léger, grave ou stabilisé) à moins de <see cref="WoundRules.EvacuationRadius"/> du point d'évacuation de son camp
    /// est évacué : état <see cref="SoldierState.Wounded"/>, arrêté, hors de la bataille, récupérable.
    /// </para>
    /// <para>
    /// Un tick (<see cref="Step"/>, au début du tir) : soins des médecins par indice croissant, puis saignement, puis évacuation.
    /// Aucune allocation, aucun tirage.
    /// </para>
    /// </summary>
    public sealed class Casualties
    {
        private readonly Soldiers _soldiers;
        private readonly SoldierMovement _movement;
        private readonly Visibility _visibility;
        private readonly Morale _morale;
        private readonly WoundStatus[] _wound;
        private readonly int[] _bleed;
        private readonly int[] _patient;
        private readonly int[] _treatment;
        private readonly bool[] _hasEvacuation;
        private readonly FVec2[] _evacuation;

        /// <param name="morale">Moral à prévenir des morts par saignement ; null : aucun.</param>
        public Casualties(Soldiers soldiers, SoldierMovement movement, Visibility visibility, WoundRules rules, Morale morale = null)
        {
            _soldiers = soldiers ?? throw new ArgumentNullException(nameof(soldiers));
            _movement = movement ?? throw new ArgumentNullException(nameof(movement));
            _visibility = visibility ?? throw new ArgumentNullException(nameof(visibility));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _morale = morale;
            int capacity = soldiers.Capacity;
            _wound = new WoundStatus[capacity];
            _bleed = new int[capacity];
            _patient = new int[capacity];
            _treatment = new int[capacity];
            _patient.AsSpan().Fill(-1);
            _hasEvacuation = new bool[visibility.SideCount];
            _evacuation = new FVec2[visibility.SideCount];
        }

        public WoundRules Rules { get; }

        public WoundStatus WoundOf(int soldier) => _wound[Check(soldier)];

        public bool IsMedic(int soldier) => _soldiers.RoleOf(Check(soldier)) == Rules.MedicRole;

        /// <summary>Blessé que soigne le médecin, ou −1.</summary>
        public int PatientOf(int soldier) => _patient[Check(soldier)];

        /// <summary>Ticks de soin déjà passés sur le blessé actuel.</summary>
        public int TreatmentTicksOf(int soldier) => _treatment[Check(soldier)];

        /// <summary>Faux pour un blessé grave, stabilisé ou évacué, et pour un médecin en plein soin.</summary>
        public bool CanFire(int soldier) => _wound[Check(soldier)] <= WoundStatus.Light && _patient[soldier] < 0;

        /// <summary>Blessé grave, stabilisé ou évacué : ni tireur ni cible.</summary>
        public bool IsOutOfCombat(int soldier) => _wound[Check(soldier)] >= WoundStatus.Severe;

        /// <summary>Multiplicateur de la précision du soldat (blessure légère).</summary>
        public Fix AccuracyFactor(int soldier) => _wound[Check(soldier)] == WoundStatus.Light ? Rules.LightHitFactor : Fix.One;

        /// <summary>Évacué vers l'arrière : récupérable (clé du rapport de bataille, S15).</summary>
        public bool IsRecoverable(int soldier) => _wound[Check(soldier)] == WoundStatus.Evacuated && !_soldiers.IsDead(soldier);

        /// <summary>Soldats récupérables du camp <paramref name="side"/>.</summary>
        public int RecoverableCount(int side)
        {
            CheckSide(side);
            int count = 0;
            for (int i = 0; i < _soldiers.Count; i++)
            {
                count += _visibility.SideOf(i) == side && IsRecoverable(i) ? 1 : 0;
            }
            return count;
        }

        public bool HasEvacuationPoint(int side) => _hasEvacuation[CheckSide(side)];

        public FVec2 EvacuationPointOf(int side) => _evacuation[CheckSide(side)];

        /// <summary>Point d'évacuation (arrière) du camp <paramref name="side"/>.</summary>
        public void SetEvacuationPoint(int side, FVec2 point)
        {
            _hasEvacuation[CheckSide(side)] = true;
            _evacuation[side] = point;
        }

        /// <summary>
        /// Blessure légère ou grave d'un soldat vivant ; jamais d'aggravation à rebours (une blessure légère ne change pas un blessé
        /// grave, stabilisé ou évacué ; une blessure grave ne change pas un évacué).
        /// </summary>
        public void Inflict(int soldier, WoundStatus wound)
        {
            if (wound != WoundStatus.Light && wound != WoundStatus.Severe)
            {
                throw new ArgumentOutOfRangeException(nameof(wound), wound, "blessure légère ou grave attendue");
            }
            WoundStatus current = _wound[Check(soldier)];
            if (_soldiers.IsDead(soldier) || current == WoundStatus.Evacuated || (wound == WoundStatus.Light && current != WoundStatus.None))
            {
                return;
            }
            _wound[soldier] = wound;
            if (wound == WoundStatus.Severe)
            {
                int excess = _soldiers.HitPointsOf(soldier) - Rules.SevereHitPoints;
                if (excess > 0)
                {
                    _soldiers.ApplyDamage(soldier, excess);
                }
                _bleed[soldier] = 0;
                _patient[soldier] = -1;
                _treatment[soldier] = 0;
                _soldiers.SetState(soldier, SoldierState.Wounded);
                _soldiers.SetPosture(soldier, Posture.Prone);
                _movement.Stop(soldier);
            }
        }

        /// <summary>Un tick : soins, saignement, évacuation (ordre documenté sur la classe).</summary>
        public void Step(long tick)
        {
            int n = _soldiers.Count;
            for (int i = 0; i < n; i++)
            {
                Treat(i);
            }
            for (int i = 0; i < n; i++)
            {
                if (_wound[i] != WoundStatus.Severe || _soldiers.IsDead(i) || ++_bleed[i] % SoldierMovement.TicksPerSecond != 0)
                {
                    continue;
                }
                if (Rules.BleedHitPointsPerSecond >= _soldiers.HitPointsOf(i))
                {
                    _morale?.OnKilled(i, tick);
                }
                _soldiers.ApplyDamage(i, Rules.BleedHitPointsPerSecond);
            }
            for (int i = 0; i < n; i++)
            {
                WoundStatus wound = _wound[i];
                if (wound == WoundStatus.Stabilized && !_soldiers.IsDead(i))
                {
                    _soldiers.SetPosture(i, Posture.Prone);
                }
                int side = _visibility.SideOf(i);
                if (wound == WoundStatus.None || wound == WoundStatus.Evacuated || _soldiers.IsDead(i) || !_hasEvacuation[side]
                    || FVec2.DistanceSquared(_soldiers.PositionOf(i), _evacuation[side]) > Rules.EvacuationRadius * Rules.EvacuationRadius)
                {
                    continue;
                }
                _wound[i] = WoundStatus.Evacuated;
                _patient[i] = -1;
                _treatment[i] = 0;
                _soldiers.SetState(i, SoldierState.Wounded);
                _movement.Stop(i);
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            int n = _soldiers.Count;
            hasher.Write(n);
            for (int i = 0; i < n; i++)
            {
                hasher.Write((byte)_wound[i]);
                hasher.Write(_bleed[i]);
                hasher.Write(_patient[i]);
                hasher.Write(_treatment[i]);
            }
            for (int s = 0; s < _evacuation.Length; s++)
            {
                hasher.Write(_hasEvacuation[s] ? (byte)1 : (byte)0);
                hasher.Write(_evacuation[s].X);
                hasher.Write(_evacuation[s].Y);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int n = _soldiers.Count;
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteByte((byte)_wound[i]);
                writer.WriteInt32(_bleed[i]);
                writer.WriteInt32(_patient[i]);
                writer.WriteInt32(_treatment[i]);
            }
            writer.WriteCount(_evacuation.Length);
            for (int s = 0; s < _evacuation.Length; s++)
            {
                writer.WriteBool(_hasEvacuation[s]);
                writer.WriteFix(_evacuation[s].X);
                writer.WriteFix(_evacuation[s].Y);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int n = reader.ReadCount(13);
            if (n != _soldiers.Count)
            {
                throw new InvalidDataException($"blessures : {n} soldats, {_soldiers.Count} attendus");
            }
            for (int i = 0; i < n; i++)
            {
                _wound[i] = (WoundStatus)reader.ReadByte();
                _bleed[i] = reader.ReadInt32();
                _patient[i] = reader.ReadInt32();
                _treatment[i] = reader.ReadInt32();
                if ((byte)_wound[i] > (byte)WoundStatus.Evacuated || _bleed[i] < 0 || _patient[i] < -1 || _patient[i] >= n
                    || _treatment[i] < 0 || _treatment[i] >= Rules.TreatTicks)
                {
                    throw new InvalidDataException($"blessures : enregistrement {i} invalide");
                }
            }
            if (reader.ReadCount(17) != _evacuation.Length)
            {
                throw new InvalidDataException($"blessures : {_evacuation.Length} camps attendus");
            }
            for (int s = 0; s < _evacuation.Length; s++)
            {
                _hasEvacuation[s] = reader.ReadBool();
                _evacuation[s] = new FVec2(reader.ReadFix(), reader.ReadFix());
            }
        }

        /// <summary>Soin du médecin <paramref name="i"/> : garde son blessé s'il est encore à portée, sinon prend le plus proche.</summary>
        private void Treat(int i)
        {
            int patient = _patient[i];
            if (_soldiers.RoleOf(i) != Rules.MedicRole || _soldiers.IsDead(i) || _wound[i] >= WoundStatus.Severe)
            {
                _patient[i] = -1;
                _treatment[i] = 0;
                return;
            }
            if (patient < 0 || !Treatable(i, patient, out _))
            {
                patient = -1;
                Fix best = Fix.Zero;
                for (int j = 0; j < _soldiers.Count; j++)
                {
                    if (Treatable(i, j, out Fix d2) && (patient < 0 || d2 < best))
                    {
                        patient = j;
                        best = d2;
                    }
                }
                _treatment[i] = 0;
            }
            _patient[i] = patient;
            if (patient < 0 || ++_treatment[i] < Rules.TreatTicks)
            {
                return;
            }
            _wound[patient] = WoundStatus.Stabilized;
            _soldiers.SetState(patient, SoldierState.Idle);
            _soldiers.SetPosture(patient, Posture.Prone);
            _patient[i] = -1;
            _treatment[i] = 0;
        }

        private bool Treatable(int medic, int j, out Fix distanceSquared)
        {
            distanceSquared = Fix.Zero;
            if (j == medic || _wound[j] != WoundStatus.Severe || _soldiers.IsDead(j) || _visibility.SideOf(j) != _visibility.SideOf(medic))
            {
                return false;
            }
            distanceSquared = FVec2.DistanceSquared(_soldiers.PositionOf(j), _soldiers.PositionOf(medic));
            return distanceSquared <= Rules.MedicRange * Rules.MedicRange;
        }

        private int CheckSide(int side)
        {
            if ((uint)side >= (uint)_evacuation.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, $"{_evacuation.Length} camps");
            }
            return side;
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
