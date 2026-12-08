using System;
using Sim.Tactical.Units;

namespace Game.Presentation.Infantry
{
    /// <summary>
    /// Machine d'états d'animation des soldats (T-S3-07), pilotée par l'état de simulation : <see cref="SoldierState"/>,
    /// <see cref="Posture"/> et <see cref="Gait"/> choisissent l'état (<see cref="SoldierAnimState"/>), la vitesse au sol
    /// fait avancer le cycle de pas (un cycle par foulée parcourue : les pieds ne glissent pas). Un arrêt plus court que
    /// <c>stop_grace_seconds</c> garde l'animation de déplacement ; la hauteur passe d'une posture à l'autre en
    /// <c>blend_seconds</c> ; la mort joue une chute de <c>death_seconds</c> puis reste définitive.
    /// Lecture seule de la simulation : la vue n'écrit jamais l'état. Aucune allocation après la construction ; sans
    /// <c>UnityEngine</c>, compilée aussi par <c>tests/unit</c>.
    /// </summary>
    public sealed class SoldierAnimator
    {
        private readonly SoldierAnimationSettings _settings;
        private readonly SoldierAnimState[] _state;
        private readonly float[] _sinceMoving;
        private readonly float[] _cycles;
        private readonly float[] _height;
        private readonly float[] _heightFrom;
        private readonly float[] _heightTarget;
        private readonly float[] _blend;
        private readonly float[] _lean;
        private readonly float[] _fall;
        private readonly bool[] _started;

        public SoldierAnimator(int capacity, SoldierAnimationSettings settings)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "capacité négative");
            }
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _state = new SoldierAnimState[capacity];
            _sinceMoving = new float[capacity];
            _cycles = new float[capacity];
            _height = new float[capacity];
            _heightFrom = new float[capacity];
            _heightTarget = new float[capacity];
            _blend = new float[capacity];
            _lean = new float[capacity];
            _fall = new float[capacity];
            _started = new bool[capacity];
        }

        public int Capacity => _state.Length;

        public SoldierAnimState StateOf(int soldier) => _state[Check(soldier)];

        /// <summary>Cycles de pas parcourus depuis le début (la partie fractionnaire est la phase du pas).</summary>
        public float CyclesOf(int soldier) => _cycles[Check(soldier)];

        /// <summary>Hauteur du corps, fraction de la hauteur debout (posture en fondu).</summary>
        public float HeightOf(int soldier) => _height[Check(soldier)];

        /// <summary>Rebond vertical du pas en cours, en m (nul à l'arrêt et à la reptation).</summary>
        public float BobOf(int soldier)
        {
            float bob;
            switch (_state[Check(soldier)])
            {
                case SoldierAnimState.Walk:
                case SoldierAnimState.CrouchMove:
                    bob = _settings.WalkBobM;
                    break;
                case SoldierAnimState.Run:
                    bob = _settings.RunBobM;
                    break;
                default:
                    return 0f;
            }
            return bob * (float)Math.Abs(Math.Sin(2 * Math.PI * _cycles[soldier])); // deux appuis par cycle
        }

        /// <summary>Inclinaison vers l'avant, en degrés (course).</summary>
        public float LeanOf(int soldier) => _lean[Check(soldier)];

        /// <summary>Avancement de la chute à la mort, dans [0, 1] (1 = au sol).</summary>
        public float FallOf(int soldier) => _fall[Check(soldier)];

        /// <summary>Avance l'animation d'un soldat de <paramref name="dt"/> secondes d'après son état de simulation.</summary>
        public void Update(int soldier, SoldierState state, Posture posture, Gait gait, float speedMps, float dt)
        {
            Check(soldier);
            SoldierAnimState now = _state[soldier];
            if (now == SoldierAnimState.Dying || now == SoldierAnimState.Dead)
            {
                Fall(soldier, dt);
                return; // définitif : les entrées ne comptent plus
            }
            if (state == SoldierState.Dead)
            {
                _state[soldier] = SoldierAnimState.Dying;
                _fall[soldier] = 0f;
                Fall(soldier, dt);
                return;
            }
            if (!_started[soldier])
            {
                _started[soldier] = true;
                _sinceMoving[soldier] = float.MaxValue;
                _height[soldier] = _heightFrom[soldier] = _heightTarget[soldier] = HeightFor(posture);
                _blend[soldier] = 1f;
            }
            bool moving = state == SoldierState.Moving;
            _sinceMoving[soldier] = moving ? 0f : _sinceMoving[soldier] + dt;
            bool showMoving = moving || (_sinceMoving[soldier] < _settings.StopGraceSeconds && IsMoving(now));
            SoldierAnimState next = Choose(state, posture, gait, showMoving);
            _state[soldier] = next;
            float stride = StrideOf(next);
            if (stride > 0f)
            {
                _cycles[soldier] += speedMps * dt / stride;
                if (_cycles[soldier] > 1_000_000f)
                {
                    _cycles[soldier] -= (float)Math.Floor(_cycles[soldier]); // précision des flottants
                }
            }
            BlendHeight(soldier, HeightFor(posture), dt);
            float leanTarget = next == SoldierAnimState.Run ? _settings.RunLeanDeg : 0f;
            float leanStep = _settings.RunLeanDeg * dt / _settings.BlendSeconds;
            _lean[soldier] = _lean[soldier] < leanTarget ? Math.Min(leanTarget, _lean[soldier] + leanStep)
                : Math.Max(leanTarget, _lean[soldier] - leanStep);
        }

        private static SoldierAnimState Choose(SoldierState state, Posture posture, Gait gait, bool moving)
        {
            switch (state)
            {
                case SoldierState.Aiming:
                    return SoldierAnimState.Aim;
                case SoldierState.Firing:
                    return SoldierAnimState.Fire;
                case SoldierState.Reloading:
                    return SoldierAnimState.Reload;
                case SoldierState.Wounded:
                    return SoldierAnimState.Wounded;
            }
            switch (posture)
            {
                case Posture.Crouched:
                    return moving ? SoldierAnimState.CrouchMove : SoldierAnimState.CrouchIdle;
                case Posture.Prone:
                    return moving ? SoldierAnimState.Crawl : SoldierAnimState.ProneIdle;
                default:
                    return !moving ? SoldierAnimState.Idle : gait == Gait.Run ? SoldierAnimState.Run : SoldierAnimState.Walk;
            }
        }

        private static bool IsMoving(SoldierAnimState s) =>
            s == SoldierAnimState.Walk || s == SoldierAnimState.Run || s == SoldierAnimState.CrouchMove || s == SoldierAnimState.Crawl;

        private float StrideOf(SoldierAnimState s)
        {
            switch (s)
            {
                case SoldierAnimState.Walk:
                    return _settings.WalkStrideM;
                case SoldierAnimState.Run:
                    return _settings.RunStrideM;
                case SoldierAnimState.CrouchMove:
                    return _settings.CrouchStrideM;
                case SoldierAnimState.Crawl:
                    return _settings.CrawlStrideM;
                default:
                    return 0f;
            }
        }

        private float HeightFor(Posture posture) =>
            posture == Posture.Crouched ? _settings.CrouchHeight : posture == Posture.Prone ? _settings.ProneHeight : 1f;

        private void BlendHeight(int soldier, float target, float dt)
        {
            if (target != _heightTarget[soldier])
            {
                _heightFrom[soldier] = _height[soldier];
                _heightTarget[soldier] = target;
                _blend[soldier] = 0f;
            }
            _blend[soldier] = Math.Min(1f, _blend[soldier] + (dt / _settings.BlendSeconds));
            _height[soldier] = _heightFrom[soldier] + ((target - _heightFrom[soldier]) * _blend[soldier]);
        }

        private void Fall(int soldier, float dt)
        {
            _fall[soldier] = Math.Min(1f, _fall[soldier] + (dt / _settings.DeathSeconds));
            _lean[soldier] = 0f;
            if (_fall[soldier] >= 1f)
            {
                _state[soldier] = SoldierAnimState.Dead;
            }
        }

        private int Check(int soldier)
        {
            if ((uint)soldier >= (uint)Capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(soldier), soldier, "soldat hors de la capacité");
            }
            return soldier;
        }
    }
}
