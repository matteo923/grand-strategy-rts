// T-S3-07 : interpolation entre deux ticks. La simulation tourne à 20 Hz, l'affichage à 60 images/s : après chaque tick,
// Capture garde l'état du tick précédent et celui du tick courant (positions en m, orientations en rad, en flottants) ;
// chaque image affiche Sample(alpha), alpha = part du tick suivant déjà écoulée (SimRunner.TickProgressMillionths).
// Un tick de retard d'affichage, en échange d'un mouvement continu. Un soldat apparu ou déplacé de plus de
// snap_distance_m en un tick est montré à sa place (aucune glissade). Sans allocation après la construction.
using System;
using Core.Math;
using Sim.Tactical.Units;

namespace Game.Presentation.Units
{
    public sealed class TickFrames
    {
        private const double FixOne = 4294967296.0; // 2^32 : Fix est un Q32.32
        private const float TwoPi = 6.2831855f;
        private const float Pi = 3.1415927f;

        private readonly float _snapSquared;
        private readonly float[] _prevX, _prevY, _prevFacing;
        private readonly float[] _curX, _curY, _curFacing;

        public TickFrames(int capacity, float snapDistanceM)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _snapSquared = snapDistanceM * snapDistanceM;
            _prevX = new float[capacity];
            _prevY = new float[capacity];
            _prevFacing = new float[capacity];
            _curX = new float[capacity];
            _curY = new float[capacity];
            _curFacing = new float[capacity];
        }

        /// <summary>Soldats capturés (ceux de la dernière <see cref="Capture"/>).</summary>
        public int Count { get; private set; }

        /// <summary>À appeler après chaque tick joué : le tick courant devient le précédent, puis l'état est relu.</summary>
        public void Capture(Soldiers soldiers)
        {
            int count = Math.Min(soldiers.Count, _curX.Length);
            ReadOnlySpan<FVec2> positions = soldiers.Positions;
            for (int i = 0; i < count; i++)
            {
                float x = ToFloat(positions[i].X);
                float y = ToFloat(positions[i].Y);
                float facing = ToFloat(soldiers.FacingOf(i));
                float dx = x - _curX[i], dy = y - _curY[i];
                bool fresh = i >= Count || (dx * dx) + (dy * dy) > _snapSquared;
                _prevX[i] = fresh ? x : _curX[i];
                _prevY[i] = fresh ? y : _curY[i];
                _prevFacing[i] = fresh ? facing : _curFacing[i];
                _curX[i] = x;
                _curY[i] = y;
                _curFacing[i] = facing;
            }
            Count = count;
        }

        /// <summary>
        /// Position (m) et orientation (rad) affichées de <paramref name="soldier"/> à <paramref name="alpha"/> ∈ [0, 1]
        /// entre le tick précédent et le courant ; l'orientation tourne par l'arc le plus court.
        /// </summary>
        public void Sample(int soldier, float alpha, out float x, out float y, out float facing)
        {
            if ((uint)soldier >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, $"soldat non capturé ({Count})");
            }
            float t = alpha < 0f ? 0f : alpha > 1f ? 1f : alpha;
            x = _prevX[soldier] + ((_curX[soldier] - _prevX[soldier]) * t);
            y = _prevY[soldier] + ((_curY[soldier] - _prevY[soldier]) * t);
            float turn = _curFacing[soldier] - _prevFacing[soldier];
            if (turn > Pi)
            {
                turn -= TwoPi;
            }
            else if (turn < -Pi)
            {
                turn += TwoPi;
            }
            facing = _prevFacing[soldier] + (turn * t);
        }

        private static float ToFloat(Fix value) => (float)(value.Raw / FixOne);
    }
}
