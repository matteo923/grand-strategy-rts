// T-S3-07 : machine d'états d'animation des soldats, pilotée par l'état de simulation. À chaque image, l'état d'animation
// est déduit de (SoldierState, Posture, Gait) ; un changement lance un fondu de la pose courante vers la nouvelle, sur
// crossfade_s. La mort est définitive. Pas de clip d'animation : la pose d'une capsule (longueur, inclinaison, balancement
// du pas) suffit en S3. Présentation seulement, temps réel en flottants ; rien n'est écrit dans la simulation.
using System;
using Core.Math;
using Sim.Tactical.Units;

namespace Game.Presentation.Units
{
    public sealed class SoldierAnimator
    {
        private const float HalfPi = 1.5707964f;
        private const float Pi = 3.1415927f;

        private readonly SoldierViewStyle _style;
        private readonly SoldierAnimState[] _state;
        private readonly Posture[] _posture;
        private readonly SoldierPose[] _from;
        private readonly float[] _elapsed;
        private readonly float[] _phase;
        private readonly bool[] _started;

        public SoldierAnimator(int capacity, SoldierViewStyle style)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _style = style ?? throw new ArgumentNullException(nameof(style));
            _state = new SoldierAnimState[capacity];
            _posture = new Posture[capacity];
            _from = new SoldierPose[capacity];
            _elapsed = new float[capacity];
            _phase = new float[capacity];
            _started = new bool[capacity];
        }

        /// <summary>État d'animation voulu pour un soldat dans cet état de simulation, cette posture et cette allure.</summary>
        public static SoldierAnimState Classify(SoldierState state, Posture posture, Gait gait)
        {
            switch (state)
            {
                case SoldierState.Dead:
                    return SoldierAnimState.Dead;
                case SoldierState.Wounded:
                    return SoldierAnimState.Wounded;
                case SoldierState.Aiming:
                    return SoldierAnimState.Aim;
                case SoldierState.Firing:
                    return SoldierAnimState.Fire;
                case SoldierState.Reloading:
                    return SoldierAnimState.Reload;
                case SoldierState.Moving:
                    return posture == Posture.Prone ? SoldierAnimState.Crawl
                        : posture == Posture.Crouched ? SoldierAnimState.CrouchWalk
                        : gait == Gait.Run ? SoldierAnimState.Run : SoldierAnimState.Walk;
                default:
                    return posture == Posture.Prone ? SoldierAnimState.ProneIdle
                        : posture == Posture.Crouched ? SoldierAnimState.CrouchIdle : SoldierAnimState.Idle;
            }
        }

        public SoldierAnimState StateOf(int soldier) => _state[soldier];

        /// <summary>Pose à afficher : fondu de la pose au moment du changement vers celle de l'état courant.</summary>
        public SoldierPose PoseOf(int soldier)
        {
            SoldierPose target = Target(_state[soldier], _posture[soldier], _phase[soldier]);
            float t = _elapsed[soldier] / _style.CrossfadeSeconds;
            return t >= 1f ? target : SoldierPose.Lerp(_from[soldier], target, t);
        }

        /// <summary>Avance l'animation d'un soldat de <paramref name="dt"/> secondes, d'après son état de simulation.</summary>
        public void Step(int soldier, SoldierState state, Posture posture, Gait gait, float dt)
        {
            SoldierAnimState next = Classify(state, posture, gait);
            if (!_started[soldier])
            {
                _started[soldier] = true;
                _state[soldier] = next;
                _posture[soldier] = posture;
                _elapsed[soldier] = _style.CrossfadeSeconds;
            }
            else if (_state[soldier] == SoldierAnimState.Dead)
            {
                next = SoldierAnimState.Dead; // définitif, même si l'état lu se contredit
                posture = _posture[soldier];
            }
            if (next != _state[soldier] || posture != _posture[soldier])
            {
                _from[soldier] = PoseOf(soldier);
                _state[soldier] = next;
                _posture[soldier] = posture;
                _elapsed[soldier] = 0f;
            }
            _elapsed[soldier] = Math.Min(_elapsed[soldier] + dt, _style.CrossfadeSeconds);
            float steps = StepsPerSecond(next);
            float phase = steps > 0f ? _phase[soldier] + (dt * steps) : 0f;
            _phase[soldier] = phase - (float)Math.Floor(phase);
        }

        /// <summary>
        /// Avance l'animation de tous les soldats (une fois par image ; sans allocation). Un soldat « en marche » de vitesse
        /// nulle au dernier tick (arrêté par Hold, chef qui attend, bloqué) est montré au repos : l'état Moving persiste dans
        /// la simulation après un arrêt (voir HANDOFF, décisions à valider).
        /// </summary>
        public void StepAll(Soldiers soldiers, SoldierMovement movement, float dt)
        {
            int count = Math.Min(soldiers.Count, _state.Length);
            ReadOnlySpan<FVec2> velocities = soldiers.Velocities;
            for (int i = 0; i < count; i++)
            {
                SoldierState state = soldiers.StateOf(i);
                if (state == SoldierState.Moving && velocities[i] == FVec2.Zero)
                {
                    state = SoldierState.Idle;
                }
                Step(i, state, soldiers.PostureOf(i), movement.GaitOf(i), dt);
            }
        }

        private SoldierPose Target(SoldierAnimState state, Posture posture, float phase)
        {
            float bob = BobOf(state) * (float)Math.Abs(Math.Sin(Pi * phase));
            switch (state)
            {
                case SoldierAnimState.Dead:
                case SoldierAnimState.ProneIdle:
                case SoldierAnimState.Crawl:
                    return new SoldierPose(_style.StandingM, HalfPi, bob);
                case SoldierAnimState.Wounded:
                    return new SoldierPose(_style.CrouchedM, _style.WoundedTiltRad, 0f);
                case SoldierAnimState.CrouchIdle:
                case SoldierAnimState.CrouchWalk:
                    return new SoldierPose(_style.CrouchedM, 0f, bob);
                case SoldierAnimState.Aim:
                case SoldierAnimState.Fire:
                case SoldierAnimState.Reload:
                    // Pas d'arme affichée avant S4 : la posture seule distingue ces états.
                    return posture == Posture.Prone ? new SoldierPose(_style.StandingM, HalfPi, 0f)
                        : new SoldierPose(posture == Posture.Crouched ? _style.CrouchedM : _style.StandingM, 0f, 0f);
                default:
                    return new SoldierPose(_style.StandingM, 0f, bob);
            }
        }

        private float BobOf(SoldierAnimState state) => state switch
        {
            SoldierAnimState.Walk => _style.WalkBobM,
            SoldierAnimState.CrouchWalk => _style.WalkBobM,
            SoldierAnimState.Run => _style.RunBobM,
            SoldierAnimState.Crawl => _style.CrawlBobM,
            _ => 0f,
        };

        private float StepsPerSecond(SoldierAnimState state) => state switch
        {
            SoldierAnimState.Walk => _style.WalkStepsPerSecond,
            SoldierAnimState.CrouchWalk => _style.WalkStepsPerSecond,
            SoldierAnimState.Run => _style.RunStepsPerSecond,
            SoldierAnimState.Crawl => _style.CrawlStepsPerSecond,
            _ => 0f,
        };
    }
}
