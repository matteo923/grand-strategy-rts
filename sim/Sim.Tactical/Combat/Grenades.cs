using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Units;
using Sim.Tactical.Vision;

namespace Sim.Tactical.Combat
{
    /// <summary>
    /// Grenades à main (T-S4-07), tenues par <see cref="FireControl"/>. Par soldat : arme de type grenade, nombre restant, délai
    /// avant le jet suivant (cadence de l'arme) et au plus une grenade en vol (origine, point de chute, ticks du jet et de
    /// l'explosion), dernière explosion (vue).
    /// <para>
    /// Jet (<see cref="Throw"/>) : vers un point à au plus <see cref="WeaponDefinition.ThrowRange"/> m ; un tirage sur le flux
    /// <c>tir</c> (probabilité <c>P_base(d)</c> de l'arme × précision du lanceur) dit si elle tombe au point visé, sinon un rayon
    /// d'explosion plus court ou plus long (second tirage). Jet en arc à 45° : hauteur au-dessus de la droite du jet
    /// <c>d × t × (1 − t)</c> (sommet <c>d / 4</c>), sans ligne de vue ni couverture : un abri ne protège pas d'une grenade.
    /// </para>
    /// <para>
    /// Explosion au tick <see cref="LandingTickOf"/> (<see cref="Step"/>, lanceurs par indice croissant, lanceur mort compris) :
    /// chaque soldat vivant non évacué, des deux camps, à la distance <c>d</c> &lt; rayon est touché avec la probabilité
    /// <c>1 − d / rayon</c>, puis effet selon la létalité de l'arme ; suppression <c>supp × (1 − d / rayon)</c> et, une fois par
    /// escouade touchée par le souffle, « explosion proche » au moral. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class Grenades
    {
        private readonly Soldiers _soldiers;
        private readonly DataRegistry<WeaponDefinition> _weapons;
        private readonly Pcg32 _rng;
        private readonly Morale _morale;
        private readonly Casualties _casualties;
        private readonly int[] _weapon;
        private readonly int[] _count;
        private readonly int[] _cooldown;
        private readonly long[] _launch;
        private readonly long[] _land;
        private readonly FVec2[] _from;
        private readonly FVec2[] _to;
        private readonly long[] _lastExplosion;
        private readonly FVec2[] _lastPoint;

        internal Grenades(Soldiers soldiers, DataRegistry<WeaponDefinition> weapons, Pcg32 rng, Morale morale, Casualties casualties)
        {
            _soldiers = soldiers;
            _weapons = weapons;
            _rng = rng;
            _morale = morale;
            _casualties = casualties;
            int capacity = soldiers.Capacity;
            _weapon = new int[capacity];
            _count = new int[capacity];
            _cooldown = new int[capacity];
            _launch = new long[capacity];
            _land = new long[capacity];
            _from = new FVec2[capacity];
            _to = new FVec2[capacity];
            _lastExplosion = new long[capacity];
            _lastPoint = new FVec2[capacity];
            Array.Fill(_weapon, -1);
            Array.Fill(_launch, -1);
            Array.Fill(_land, -1);
            Array.Fill(_lastExplosion, -1);
        }

        /// <summary>Arme de type grenade portée (rang dans le registre), ou −1.</summary>
        public int WeaponOf(int soldier) => _weapon[Check(soldier)];

        public int CountOf(int soldier) => _count[Check(soldier)];

        public bool InFlight(int soldier) => _land[Check(soldier)] >= 0;

        /// <summary>Rayon d'explosion de la grenade portée, en m (0 sans grenade).</summary>
        public Fix BlastRadiusOf(int soldier) => _weapon[Check(soldier)] < 0 ? Fix.Zero : _weapons[_weapon[soldier]].BlastRadius;

        /// <summary>Tick du jet de la grenade en vol, ou −1.</summary>
        public long LaunchTickOf(int soldier) => _launch[Check(soldier)];

        /// <summary>Tick de l'explosion de la grenade en vol, ou −1.</summary>
        public long LandingTickOf(int soldier) => _land[Check(soldier)];

        public FVec2 OriginOf(int soldier) => _from[Check(soldier)];

        public FVec2 LandingPointOf(int soldier) => _to[Check(soldier)];

        /// <summary>Hauteur de la grenade en vol au-dessus de la droite du jet, en m (0 hors vol) : <c>d × t × (1 − t)</c>.</summary>
        public Fix HeightAt(int soldier, long tick)
        {
            long launch = _launch[Check(soldier)], land = _land[soldier];
            if (land < 0 || tick <= launch || tick >= land)
            {
                return Fix.Zero;
            }
            Fix t = Fix.FromRatio(tick - launch, land - launch);
            return (_to[soldier] - _from[soldier]).Length * t * (Fix.One - t);
        }

        /// <summary>Tick de la dernière explosion d'une grenade de ce soldat, ou −1.</summary>
        public long LastExplosionTickOf(int soldier) => _lastExplosion[Check(soldier)];

        public FVec2 LastExplosionPointOf(int soldier) => _lastPoint[Check(soldier)];

        internal void Set(int soldier, int weapon, int count)
        {
            if (weapon < -1 || weapon >= _weapons.Count || (weapon >= 0 && _weapons[weapon].Type != WeaponType.Grenade))
            {
                throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "grenade attendue (ou −1)");
            }
            if (count < 0 || (weapon < 0 && count > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "nombre de grenades invalide");
            }
            _weapon[Check(soldier)] = weapon;
            _count[soldier] = count;
            _cooldown[soldier] = 0;
        }

        /// <summary>Vrai si le soldat peut lancer maintenant vers <paramref name="point"/> (stock, cadence, rien en vol, portée).</summary>
        internal bool CanThrow(int soldier, FVec2 point, bool automatic)
        {
            if (_count[soldier] == 0 || _cooldown[soldier] > 0 || _land[soldier] >= 0)
            {
                return false;
            }
            WeaponDefinition weapon = _weapons[_weapon[soldier]];
            Fix distance = (point - _soldiers.PositionOf(soldier)).Length;
            return distance <= weapon.ThrowRange && (!automatic || distance > weapon.BlastRadius);
        }

        internal void Throw(int soldier, FVec2 point, long tick, Fix accuracy)
        {
            WeaponDefinition weapon = _weapons[_weapon[soldier]];
            FVec2 from = _soldiers.PositionOf(soldier);
            FVec2 axis = point - from;
            Fix distance = axis.Length;
            FVec2 to = point;
            if (_rng.NextFix() >= Fix.Min(Fix.One, weapon.BaseHitChance(distance) * accuracy))
            {
                FVec2 unit = distance > Fix.Zero ? axis / distance : new FVec2(Fix.One, Fix.Zero);
                to += unit * (_rng.NextUInt(2) == 0 ? -weapon.BlastRadius : weapon.BlastRadius);
            }
            _count[soldier]--;
            _cooldown[soldier] = Math.Max(1, SoldierMovement.TicksPerSecond * 60 / weapon.RateRpm);
            _launch[soldier] = tick;
            _land[soldier] = tick + weapon.FlightTicks;
            _from[soldier] = from;
            _to[soldier] = to;
        }

        /// <summary>Un tick : cadence, puis explosions dues à <paramref name="tick"/> ; pire effet par soldat dans <paramref name="incoming"/>.</summary>
        internal void Step(long tick, byte[] incoming)
        {
            int n = _soldiers.Count;
            for (int i = 0; i < n; i++)
            {
                if (_cooldown[i] > 0)
                {
                    _cooldown[i]--;
                }
                if (_land[i] == tick)
                {
                    Explode(i, tick, incoming);
                }
            }
        }

        public void WriteHash(StateHasher hasher)
        {
            int n = _soldiers.Count;
            hasher.Write(n);
            for (int i = 0; i < n; i++)
            {
                hasher.Write(_weapon[i]);
                hasher.Write(_count[i]);
                hasher.Write(_cooldown[i]);
                hasher.Write(_launch[i]);
                hasher.Write(_land[i]);
                hasher.Write(_from[i].X);
                hasher.Write(_from[i].Y);
                hasher.Write(_to[i].X);
                hasher.Write(_to[i].Y);
                hasher.Write(_lastExplosion[i]);
                hasher.Write(_lastPoint[i].X);
                hasher.Write(_lastPoint[i].Y);
            }
        }

        public void Save(SnapshotWriter writer)
        {
            int n = _soldiers.Count;
            writer.WriteCount(n);
            for (int i = 0; i < n; i++)
            {
                writer.WriteInt32(_weapon[i]);
                writer.WriteInt32(_count[i]);
                writer.WriteInt32(_cooldown[i]);
                writer.WriteInt64(_launch[i]);
                writer.WriteInt64(_land[i]);
                writer.WriteFix(_from[i].X);
                writer.WriteFix(_from[i].Y);
                writer.WriteFix(_to[i].X);
                writer.WriteFix(_to[i].Y);
                writer.WriteInt64(_lastExplosion[i]);
                writer.WriteFix(_lastPoint[i].X);
                writer.WriteFix(_lastPoint[i].Y);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, pour les mêmes soldats ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int n = reader.ReadCount(4);
            if (n != _soldiers.Count)
            {
                throw new InvalidDataException($"grenades : {n} soldats, {_soldiers.Count} attendus");
            }
            for (int i = 0; i < n; i++)
            {
                _weapon[i] = reader.ReadInt32();
                _count[i] = reader.ReadInt32();
                _cooldown[i] = reader.ReadInt32();
                _launch[i] = reader.ReadInt64();
                _land[i] = reader.ReadInt64();
                _from[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _to[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _lastExplosion[i] = reader.ReadInt64();
                _lastPoint[i] = new FVec2(reader.ReadFix(), reader.ReadFix());
                bool grenade = _weapon[i] >= 0 && _weapon[i] < _weapons.Count && _weapons[_weapon[i]].Type == WeaponType.Grenade;
                if ((_weapon[i] != -1 && !grenade) || _count[i] < 0 || (_weapon[i] < 0 && _count[i] > 0) || _cooldown[i] < 0
                    || (_land[i] >= 0) != (_launch[i] >= 0) || _land[i] < _launch[i] || _lastExplosion[i] < -1)
                {
                    throw new InvalidDataException($"grenades : enregistrement {i} invalide");
                }
            }
        }

        private void Explode(int thrower, long tick, byte[] incoming)
        {
            WeaponDefinition weapon = _weapons[_weapon[thrower]];
            FVec2 center = _to[thrower];
            Fix radius = weapon.BlastRadius;
            _land[thrower] = _launch[thrower] = -1;
            _lastExplosion[thrower] = tick;
            _lastPoint[thrower] = center;
            int n = _soldiers.Count;
            for (int j = 0; j < n; j++)
            {
                if (!InBlast(j, center, radius, out Fix falloff))
                {
                    continue;
                }
                if (_rng.NextFix() < falloff)
                {
                    Fix roll = _rng.NextFix();
                    byte effect = roll < weapon.Kill ? FireControl.KillEffect : roll < weapon.Kill + weapon.Severe ? FireControl.SevereEffect : FireControl.LightEffect;
                    incoming[j] = Math.Max(incoming[j], effect);
                }
                if (_morale == null)
                {
                    continue;
                }
                if (_soldiers.StateOf(j) != SoldierState.Wounded)
                {
                    _morale.Suppress(j, weapon.Suppression * falloff, tick);
                }
                int squad = _soldiers.SquadOf(j);
                bool first = squad < _soldiers.Capacity;
                for (int k = 0; first && k < j; k++)
                {
                    first = _soldiers.SquadOf(k) != squad || !InBlast(k, center, radius, out _);
                }
                if (first)
                {
                    _morale.OnExplosion(squad, tick);
                }
            }
        }

        /// <summary>Vrai si le soldat, vivant et non évacué, est dans le souffle ; <paramref name="falloff"/> = 1 − d / rayon.</summary>
        private bool InBlast(int j, FVec2 center, Fix radius, out Fix falloff)
        {
            falloff = Fix.Zero;
            if (_soldiers.IsDead(j) || (_casualties != null && _casualties.WoundOf(j) == WoundStatus.Evacuated))
            {
                return false;
            }
            Fix d = (_soldiers.PositionOf(j) - center).Length;
            if (d >= radius)
            {
                return false;
            }
            falloff = Fix.One - (d / radius);
            return true;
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
