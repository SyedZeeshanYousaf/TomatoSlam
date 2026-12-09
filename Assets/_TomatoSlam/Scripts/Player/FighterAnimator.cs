using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Drives the Mixamo animations:
    /// - Base layer: directional locomotion (idle / run / run backward / strafe left / strafe right),
    ///   blended on the fighter's local velocity, so moving sideways or backward while facing the
    ///   camera looks right. Sprinting plays the run faster. Falls when out.
    /// - Hit layer (upper body): a short flinch whenever a tomato lands.
    /// - Throw layer (upper body): winds up and holds while charging, then throws; the tomato
    ///   leaves the hand at <see cref="releaseTime"/>.
    /// </summary>
    [RequireComponent(typeof(TeamMember))]
    public class FighterAnimator : MonoBehaviour, IThrowAnimator
    {
        const int HitLayer = 1;
        const int ThrowLayer = 2;
        const string ThrowStateName = "Throw";
        const string HitStateName = "Hit";
        const string LocomotionStateName = "Locomotion";
        const float RunAnimSpeed = 4.6f;

        static readonly int HitStateHash = Animator.StringToHash(HitStateName);
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MoveXId = Animator.StringToHash("MoveX");
        static readonly int MoveZId = Animator.StringToHash("MoveZ");
        static readonly int LocoSpeedId = Animator.StringToHash("LocoSpeed");
        static readonly int OutId = Animator.StringToHash("Out");
        static readonly int ThrowSpeedId = Animator.StringToHash("ThrowSpeed");

        [SerializeField] Animator animator;

        [Header("Locomotion")]
        [Tooltip("Smoothing for the movement blend (seconds). Higher = softer transitions.")]
        [SerializeField] float moveDamping = 0.1f;

        [Header("Throw timing (normalized 0-1 along the Throw clip)")]
        [Tooltip("Arm pulled back. The pose holds here while charging.")]
        [SerializeField, Range(0f, 1f)] float windupTime = 0.33f;
        [Tooltip("The tomato leaves the hand here.")]
        [SerializeField, Range(0f, 1f)] float releaseTime = 0.45f;
        [Tooltip("Blend back to the run/idle after this point.")]
        [SerializeField, Range(0f, 1f)] float endTime = 0.75f;

        [Header("Throw speed multipliers")]
        [SerializeField] float windupSpeed = 2.2f;
        [SerializeField] float throwSpeed = 2.0f;

        [Header("Hit flinch")]
        [SerializeField, Range(0f, 1f)] float hitWeight = 0.85f;
        [SerializeField] float hitDuration = 0.45f;

        enum Phase { None, WindUp, Hold, Throwing, Recover }

        CharacterMotor motor;
        TomatoThrower thrower;
        RednessHealth health;

        Phase phase;
        float throwWeight;
        bool released;
        float hitUntil;
        float hitLayerWeight;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Animator target) => animator = target;

        void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            thrower = GetComponent<TomatoThrower>();
            health = GetComponent<RednessHealth>();
            if (animator == null) animator = GetComponentInChildren<Animator>();

            if (thrower != null) thrower.SetAnimator(this);
            if (health != null)
            {
                health.Eliminated += OnEliminated;
                health.RednessChanged += OnRednessChanged;
            }
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Eliminated -= OnEliminated;
                health.RednessChanged -= OnRednessChanged;
            }
        }

        void Update()
        {
            if (animator == null) return;
            float dt = Time.deltaTime;

            UpdateLocomotion(dt);
            UpdateThrow(dt);
            UpdateHit(dt);
        }

        void UpdateLocomotion(float dt)
        {
            if (motor == null) return;

            Vector3 v = motor.Velocity;
            v.y = 0f;
            Vector3 local = transform.InverseTransformDirection(v);
            float speed = v.magnitude;

            animator.SetFloat(SpeedId, speed, moveDamping, dt);
            animator.SetFloat(MoveXId, local.x, moveDamping, dt);
            animator.SetFloat(MoveZId, local.z, moveDamping, dt);

            // Sprinting is faster than the run clip: play the legs faster so feet don't slide.
            float loco = speed > RunAnimSpeed ? speed / RunAnimSpeed : 1f;
            animator.SetFloat(LocoSpeedId, loco, 0.15f, dt);
        }

        void UpdateThrow(float dt)
        {
            var state = animator.GetCurrentAnimatorStateInfo(ThrowLayer);
            bool inThrow = state.IsName(ThrowStateName);
            float t = state.normalizedTime;

            switch (phase)
            {
                case Phase.WindUp:
                    if (inThrow && t >= windupTime)
                    {
                        animator.SetFloat(ThrowSpeedId, 0f);
                        phase = Phase.Hold;
                    }
                    break;

                case Phase.Throwing:
                    if (inThrow && !released && t >= releaseTime)
                    {
                        released = true;
                        thrower.ReleaseFromAnimation();
                    }
                    if (inThrow && t >= endTime) phase = Phase.Recover;
                    break;

                case Phase.Recover:
                    if (throwWeight <= 0.001f) phase = Phase.None;
                    break;
            }

            float target = phase == Phase.None || phase == Phase.Recover ? 0f : 1f;
            float blendSpeed = phase == Phase.Recover ? 4f : 14f;
            throwWeight = Mathf.MoveTowards(throwWeight, target, blendSpeed * dt);
            animator.SetLayerWeight(ThrowLayer, throwWeight);
        }

        void UpdateHit(float dt)
        {
            float target = Time.time < hitUntil ? hitWeight : 0f;
            float speed = target > hitLayerWeight ? 18f : 5f;
            hitLayerWeight = Mathf.MoveTowards(hitLayerWeight, target, speed * dt);
            animator.SetLayerWeight(HitLayer, hitLayerWeight);
        }

        // ---------------------------------------------------------------- IThrowAnimator

        public void OnChargeStarted()
        {
            if (animator == null) return;
            released = false;
            animator.SetFloat(ThrowSpeedId, windupSpeed);
            animator.Play(ThrowStateName, ThrowLayer, 0f);
            phase = Phase.WindUp;
        }

        public void OnChargeCancelled()
        {
            if (animator == null) return;
            animator.SetFloat(ThrowSpeedId, throwSpeed);
            phase = Phase.Recover;
        }

        public void PlayThrow(bool fromCharge)
        {
            if (animator == null)
            {
                thrower.ReleaseFromAnimation();
                return;
            }

            released = false;
            bool continueFromWindup = fromCharge && (phase == Phase.WindUp || phase == Phase.Hold);
            if (!continueFromWindup) animator.Play(ThrowStateName, ThrowLayer, 0f);
            animator.SetFloat(ThrowSpeedId, throwSpeed);
            phase = Phase.Throwing;
        }

        // ---------------------------------------------------------------- health events

        void OnEliminated(RednessHealth h, TeamMember attacker)
        {
            phase = Phase.None;
            throwWeight = 0f;
            hitUntil = 0f;
            hitLayerWeight = 0f;
            if (animator == null) return;
            animator.SetLayerWeight(ThrowLayer, 0f);
            animator.SetLayerWeight(HitLayer, 0f);
            animator.SetBool(OutId, true);
        }

        void OnRednessChanged(float redness)
        {
            if (animator == null) return;

            if (redness > 0f)
            {
                // A tomato landed: flinch.
                if (health.IsOut || !animator.HasState(HitLayer, HitStateHash)) return;
                animator.Play(HitStateHash, HitLayer, 0f);
                hitUntil = Time.time + hitDuration;
                return;
            }

            // Reset to 0 while not out = new round: stand back up.
            if (health.IsOut) return;
            phase = Phase.None;
            throwWeight = 0f;
            hitUntil = 0f;
            hitLayerWeight = 0f;
            animator.SetLayerWeight(ThrowLayer, 0f);
            animator.SetLayerWeight(HitLayer, 0f);
            animator.SetBool(OutId, false);
            animator.SetFloat(ThrowSpeedId, throwSpeed);
            animator.Play(LocomotionStateName, 0, 0f);
        }
    }
}
