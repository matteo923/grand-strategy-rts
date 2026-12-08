using System;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Interpolation de la vue entre deux ticks (T-S3-07) : garde, par soldat, la pose du tick précédent et celle du tick
    /// courant (position x, y, z en m et orientation en radians, sens de la simulation) et rend la pose à la fraction
    /// <c>alpha</c> ∈ [0, 1] (<see cref="TickClock.Alpha"/>) : jamais d'extrapolation. Orientation par l'arc le plus court ;
    /// un déplacement plus long que la distance de téléportation est montré d'un coup. Aucune allocation après la
    /// construction ; sans <c>UnityEngine</c>, compilée aussi par <c>tests/unit</c>.
    /// </summary>
    public sealed class TickInterpolator
    {
        private const float TwoPi = (float)(2 * Math.PI);

        private readonly float[] _previous;
        private readonly float[] _current;
        private readonly float _snapSquared;

        public TickInterpolator(int capacity, float snapDistanceM)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "capacité négative");
            }
            if (!(snapDistanceM > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(snapDistanceM), snapDistanceM, "distance de téléportation ≤ 0");
            }
            _previous = new float[capacity * 4];
            _current = new float[capacity * 4];
            _snapSquared = snapDistanceM * snapDistanceM;
        }

        public int Capacity => _current.Length / 4;

        /// <summary>Pose sans mouvement (mise en place, chargement) : précédente = courante.</summary>
        public void Reset(int unit, float x, float y, float z, float facing)
        {
            Write(_current, unit, x, y, z, facing);
            Write(_previous, unit, x, y, z, facing);
        }

        /// <summary>Nouveau tick : la pose courante devient la précédente, la pose donnée devient la courante.</summary>
        public void Commit(int unit, float x, float y, float z, float facing)
        {
            int k = Check(unit) * 4;
            Array.Copy(_current, k, _previous, k, 4);
            Write(_current, unit, x, y, z, facing);
        }

        /// <summary>Pose interpolée à <paramref name="alpha"/> (borné à [0, 1]) entre le tick précédent et le courant.</summary>
        public void Sample(int unit, float alpha, out float x, out float y, out float z, out float facing)
        {
            int k = Check(unit) * 4;
            float t = alpha < 0f ? 0f : alpha > 1f ? 1f : alpha;
            float dx = _current[k] - _previous[k], dz = _current[k + 2] - _previous[k + 2];
            if ((dx * dx) + (dz * dz) > _snapSquared)
            {
                t = 1f; // téléportation : aucun glissement
            }
            x = _previous[k] + (dx * t);
            y = _previous[k + 1] + ((_current[k + 1] - _previous[k + 1]) * t);
            z = _previous[k + 2] + (dz * t);
            float turn = _current[k + 3] - _previous[k + 3];
            turn -= TwoPi * (float)Math.Floor((turn + Math.PI) / TwoPi); // dans [−π, π)
            facing = _previous[k + 3] + (turn * t);
        }

        /// <summary>Vitesse au sol du dernier tick (distance horizontale / durée d'un tick), en m/s.</summary>
        public float SpeedOf(int unit, float tickSeconds)
        {
            int k = Check(unit) * 4;
            float dx = _current[k] - _previous[k], dz = _current[k + 2] - _previous[k + 2];
            return (float)Math.Sqrt((dx * dx) + (dz * dz)) / tickSeconds;
        }

        private void Write(float[] into, int unit, float x, float y, float z, float facing)
        {
            int k = Check(unit) * 4;
            into[k] = x;
            into[k + 1] = y;
            into[k + 2] = z;
            into[k + 3] = facing;
        }

        private int Check(int unit)
        {
            if ((uint)unit >= (uint)Capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(unit), unit, "unité hors de la capacité");
            }
            return unit;
        }
    }
}
