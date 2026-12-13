using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Roblox-style procedural animation for the blocky dummy: stiff, straight limbs that swing from
    /// shoulder and hip pivots. No skeleton or animation clips.
    /// - Idle: gentle arm sway and breathing.
    /// - Walk/run: arms and legs swing opposite each other; swing grows with speed.
    /// - Jump/fall: arms up.
    /// - Throw: a frame timeline (default 0.25 seconds, 5 frames of 0.05 s). The first frame(s) rotate the right arm from the
    ///   bottom up to the top (default: in 1 frame); the remaining frames rotate it from the top back down. The tomato leaves the
    ///   hand at <see cref="releaseFrame"/>. While charging, the arm holds at the top.
    /// - Hit: the torso jolts back.
    /// - Out: limbs go still (RednessHealth tips the whole body over).
    /// </summary>
    [RequireComponent(typeof(TeamMember))]
    public class BlockyAnimator : MonoBehaviour, IThrowAnimator
    {
        [Header("Pivots")]
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform armLeft;
        [SerializeField] Transform armRight;
        [SerializeField] Transform legLeft;
        [SerializeField] Transform legRight;

        [Header("Walk / run (feet stay planted: step tempo is worked out from leg length and speed)")]
        [Tooltip("Limb swing (degrees) when walking.")]
        [SerializeField] float walkSwing = 40f;
        [Tooltip("Limb swing (degrees) when sprinting.")]
        [SerializeField] float runSwing = 60f;
        [Tooltip("Walking speed (m/s). Match CharacterMotor's Walk Speed.")]
        [SerializeField] float walkSpeed = 3.45f;
        [Tooltip("Sprinting speed (m/s). Match CharacterMotor's Sprint Speed.")]
        [SerializeField] float runSpeed = 5.25f;
        [Tooltip("Hip to sole (m). Sets the stride length, so the feet don't slide.")]
        [SerializeField] float legLength = 0.8f;
        [SerializeField] float runLean = 8f;
        [SerializeField] float bobHeight = 0.05f;
        [Tooltip("How fast limbs snap toward their pose. Higher = stiffer, more Roblox-like.")]
        [SerializeField] float snappiness = 30f;

        [Header("Throw animation: right arm rotation on the X axis (0 = down, -90 = ahead, -180 = up)")]
        [Tooltip("Length of the whole throw in seconds.")]
        [SerializeField] float throwDuration = 0.25f;
        [Tooltip("Number of frames in the throw.")]
        [SerializeField, Min(2)] int throwFrames = 5;
        [Tooltip("Frame where the arm reaches the top. Frames 0 to this one rotate bottom to top.")]
        [SerializeField, Min(1)] int topFrame = 1;
        [Tooltip("Frame where the tomato leaves the hand (from Top Frame onward).")]
        [SerializeField, Min(1)] int releaseFrame = 2;
        [Tooltip("Arm angle at frame 0 (bottom).")]
        [SerializeField] float bottomAngle = 0f;
        [Tooltip("Arm angle at the top frame.")]
        [SerializeField] float topAngle = -180f;
        [Tooltip("Arm angle at the last frame.")]
        [SerializeField] float endAngle = 0f;
        [Tooltip("Off = smooth. On = jumps frame by frame like a sprite flipbook.")]
        [SerializeField] bool steppedFrames = false;
        [Tooltip("The throwing arm never goes outside this X range (min, max).")]
        [SerializeField] Vector2 throwArmLimits = new Vector2(-180f, 0f);

        [Header("Hit jolt")]
        [SerializeField] float hitTilt = 16f;
        [SerializeField] float hitRecover = 5f;

        enum ThrowPhase { None, Charging, Playing }

        CharacterMotor motor;
        TomatoThrower thrower;
        RednessHealth health;

        Vector3 torsoRestPos;
        Quaternion torsoRest, headRest, armLeftRest, armRightRest, legLeftRest, legRightRest;

        float cycle;
        float swingAmount;   // 0..1, how much the walk/run is playing
        float amplitude;     // current limb swing in degrees
        float armLeftAngle, armRightAngle, legLeftAngle, legRightAngle, torsoTilt, headTilt;
        float airBlend;
        float hitKick;

        ThrowPhase phase;
        float throwFrame;
        bool released;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Transform torsoPivot, Transform headPivot, Transform armL, Transform armR, Transform legL, Transform legR)
        {
            torso = torsoPivot;
            head = headPivot;
            armLeft = armL;
            armRight = armR;
            legLeft = legL;
            legRight = legR;
        }

        void OnValidate()
        {
            throwFrames = Mathf.Max(2, throwFrames);
            topFrame = Mathf.Clamp(topFrame, 1, throwFrames - 1);
            releaseFrame = Mathf.Clamp(releaseFrame, topFrame, throwFrames);
            throwDuration = Mathf.Max(0.05f, throwDuration);
        }

        float FrameTime => throwDuration / throwFrames;

        /// <summary>Arm angle at a (fractional) frame of the throw timeline.</summary>
        float AngleAtFrame(float frame)
        {
            if (steppedFrames) frame = Mathf.Floor(frame);
            if (frame <= topFrame)
                return Mathf.Lerp(bottomAngle, topAngle, frame / topFrame);
            return Mathf.Lerp(topAngle, endAngle, (frame - topFrame) / (throwFrames - topFrame));
        }

        void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            thrower = GetComponent<TomatoThrower>();
            health = GetComponent<RednessHealth>();

            if (torso != null) { torsoRest = torso.localRotation; torsoRestPos = torso.localPosition; }
            if (head != null) headRest = head.localRotation;
            if (armLeft != null) armLeftRest = armLeft.localRotation;
            if (armRight != null) armRightRest = armRight.localRotation;
            if (legLeft != null) legLeftRest = legLeft.localRotation;
            if (legRight != null) legRightRest = legRight.localRotation;

            if (thrower != null) thrower.SetAnimator(this);
            if (health != null)
            {
                health.RednessChanged += OnRednessChanged;
                health.Eliminated += OnEliminated;
            }
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.RednessChanged -= OnRednessChanged;
                health.Eliminated -= OnEliminated;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool alive = health == null || !health.IsOut;

            // ---------------------------------------------------------------- locomotion
            Vector3 v = motor != null ? motor.Velocity : Vector3.zero;
            float speed = new Vector3(v.x, 0f, v.z).magnitude;
            bool grounded = motor == null || motor.IsGrounded;

            bool moving = alive && grounded && speed > 0.2f;
            float targetAmp = 0f;
            if (moving)
            {
                // Walk swing up to walking speed, growing to the run swing when sprinting.
                var tune = TomatoFlood.Tuning;
                float walkS = tune != null ? tune.walkSpeed : walkSpeed, runS = tune != null ? tune.runSpeed : runSpeed;
                targetAmp = Mathf.Lerp(walkSwing, runSwing, Mathf.InverseLerp(walkS, runS, speed));
                if (speed < walkS) targetAmp *= Mathf.Lerp(0.6f, 1f, speed / walkS);   // smaller steps when just starting
            }
            amplitude = Mathf.MoveTowards(amplitude, targetAmp, 600f * dt);
            swingAmount = Mathf.Clamp01(amplitude / Mathf.Max(1f, runSwing));

            // Feet planted: one step covers 2 x leg x sin(swing); a full cycle is two steps.
            float stride = 4f * legLength * Mathf.Sin(Mathf.Max(amplitude, 15f) * Mathf.Deg2Rad);
            cycle += speed / Mathf.Max(0.2f, stride) * Mathf.PI * 2f * dt;
            if (!moving && amplitude <= 0.01f) cycle = 0f;   // next walk starts from standing
            float wave = Mathf.Sin(cycle);

            airBlend = Mathf.MoveTowards(airBlend, alive && !grounded ? 1f : 0f, dt * 8f);

            // Idle sway when standing still.
            float idle = (1f - swingAmount) * (alive ? 1f : 0f);
            float sway = Mathf.Sin(Time.time * 1.6f) * 4f * idle;

            float swing = wave * amplitude;
            float targetLegL = swing;
            float targetLegR = -swing;
            float targetArmL = -swing + sway;
            float targetArmR = swing - sway;

            // Jump / fall: arms up in front, legs together.
            targetArmL = Mathf.Lerp(targetArmL, -170f, airBlend);
            targetArmR = Mathf.Lerp(targetArmR, -170f, airBlend);
            targetLegL = Mathf.Lerp(targetLegL, 12f, airBlend);
            targetLegR = Mathf.Lerp(targetLegR, -8f, airBlend);

            // Out: arms stay flung up while the body tips over.
            if (!alive)
            {
                targetArmL = targetArmR = -170f;
                targetLegL = targetLegR = 0f;
            }

            float k = 1f - Mathf.Exp(-snappiness * dt);
            legLeftAngle = Mathf.Lerp(legLeftAngle, targetLegL, k);
            legRightAngle = Mathf.Lerp(legRightAngle, targetLegR, k);
            armLeftAngle = Mathf.Lerp(armLeftAngle, targetArmL, k);

            // ---------------------------------------------------------------- throw (right arm)
            UpdateThrow(dt);
            if (phase == ThrowPhase.None)
            {
                armRightAngle = Mathf.Lerp(armRightAngle, targetArmR, k);
            }
            else
            {
                armRightAngle = Mathf.Clamp(AngleAtFrame(throwFrame) + Tremble(),
                    Mathf.Min(throwArmLimits.x, throwArmLimits.y), Mathf.Max(throwArmLimits.x, throwArmLimits.y));
                // Left arm reaches forward for balance while throwing.
                armLeftAngle = Mathf.Lerp(armLeftAngle, -45f, k);
            }

            // ---------------------------------------------------------------- torso & head
            hitKick = Mathf.MoveTowards(hitKick, 0f, hitRecover * dt);
            float lean = runLean * swingAmount;
            float targetTilt = lean - hitTilt * hitKick;
            if (phase == ThrowPhase.Playing && throwFrame > topFrame) targetTilt += 22f;   // bend over the front as the arm comes down
            else if (phase != ThrowPhase.None) targetTilt -= 6f;                            // lean back while the arm goes up
            torsoTilt = Mathf.Lerp(torsoTilt, targetTilt, k);
            headTilt = Mathf.Lerp(headTilt, -hitKick * 10f + Mathf.Sin(Time.time * 1.6f) * 1.5f * idle, k);

            Apply(alive, wave);
        }

        void UpdateThrow(float dt)
        {
            if (phase == ThrowPhase.None) return;

            float step = dt / FrameTime;
            if (phase == ThrowPhase.Charging)
            {
                // Rotate up to the top, then hold there until released.
                throwFrame = Mathf.Min(throwFrame + step, topFrame);
                return;
            }

            throwFrame += step;
            if (!released && throwFrame >= releaseFrame)
            {
                released = true;
                thrower.ReleaseFromAnimation();
            }
            if (throwFrame >= throwFrames)
            {
                throwFrame = 0f;
                armRightAngle = endAngle;
                phase = ThrowPhase.None;
            }
        }

        /// <summary>Small shake at the top that grows with charge.</summary>
        float Tremble()
        {
            if (phase != ThrowPhase.Charging || throwFrame < topFrame || thrower == null) return 0f;
            return Mathf.Sin(Time.time * 40f) * 1.5f * thrower.Charge;
        }

        void Apply(bool alive, float wave)
        {
            // Positive angle = limb swings backward; negative = forward. 180 = straight up.
            if (legLeft != null) legLeft.localRotation = legLeftRest * Quaternion.Euler(legLeftAngle, 0f, 0f);
            if (legRight != null) legRight.localRotation = legRightRest * Quaternion.Euler(legRightAngle, 0f, 0f);
            if (armLeft != null) armLeft.localRotation = armLeftRest * Quaternion.Euler(armLeftAngle, 0f, 0f);
            if (armRight != null) armRight.localRotation = armRightRest * Quaternion.Euler(armRightAngle, 0f, 0f);

            if (torso != null)
            {
                // Torso tilt: positive leans forward. Bob twice per stride.
                torso.localRotation = torsoRest * Quaternion.Euler(torsoTilt, 0f, 0f);
                float bob = alive ? Mathf.Abs(wave) * bobHeight * swingAmount : 0f;
                torso.localPosition = torsoRestPos + new Vector3(0f, bob, 0f);
            }
            if (head != null) head.localRotation = headRest * Quaternion.Euler(headTilt, 0f, 0f);
        }

        // ---------------------------------------------------------------- IThrowAnimator

        public void OnChargeStarted()
        {
            released = false;
            throwFrame = 0f;
            phase = ThrowPhase.Charging;
        }

        public void OnChargeCancelled()
        {
            phase = ThrowPhase.None;
            throwFrame = 0f;
        }

        public void PlayThrow(bool fromCharge)
        {
            released = false;
            // Long or short press: carry on from wherever the charge got to.
            // Bots (no charge): play the whole throw from frame 0.
            if (!fromCharge || phase != ThrowPhase.Charging) throwFrame = 0f;
            phase = ThrowPhase.Playing;
        }

        // ---------------------------------------------------------------- health events

        void OnRednessChanged(float redness)
        {
            if (health.IsOut) return;
            if (redness > 0f)
            {
                hitKick = 1f;
                return;
            }

            // New round: reset pose.
            phase = ThrowPhase.None;
            throwFrame = 0f;
            armRightAngle = armLeftAngle = legLeftAngle = legRightAngle = 0f;
            torsoTilt = headTilt = hitKick = 0f;
        }

        void OnEliminated(RednessHealth h, TeamMember attacker)
        {
            phase = ThrowPhase.None;
            hitKick = 0f;
            // Arms flung up as they fall, the classic blocky "oof".
            armLeftAngle = armRightAngle = -170f;
            legLeftAngle = legRightAngle = 0f;
        }
    }
}
