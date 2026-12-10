using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Third-person over-the-shoulder camera with wall collision and an aim zoom while charging a throw.
    /// Tomato Slam moments:
    ///  - your tomato hits someone, or a tomato hits you: a quick zoom punch + small shake (no slow motion);
    ///  - you knock someone out: SLOW MOTION with a zoom-in, then back to speed.
    ///    (Online the game can't slow down time for everyone, so there it's the zoom + shake only.)
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class OverShoulderCamera : MonoBehaviour
    {
        [SerializeField] Transform target;

        [Header("Framing")]
        [SerializeField] Vector3 pivotOffset = new Vector3(0f, 1.55f, 0f);
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.7f, 0.2f, -3.3f);
        [SerializeField] Vector3 aimOffset = new Vector3(0.55f, 0.15f, -2.0f);
        [SerializeField] float normalFov = 62f;
        [SerializeField] float aimFov = 50f;
        [SerializeField] float aimBlendSpeed = 6f;

        [Header("Look limits")]
        [SerializeField] float minPitch = -30f;
        [SerializeField] float maxPitch = 55f;

        [Header("Collision & smoothing")]
        [SerializeField] float collisionRadius = 0.22f;
        [SerializeField] float pivotSmoothTime = 0.04f;

        [Header("Slam effects")]
        [Tooltip("Zoom punch (degrees of FOV) when your tomato hits someone.")]
        [SerializeField] float hitFovKick = 5f;
        [SerializeField] float hitShake = 0.05f;
        [Tooltip("Camera shake (metres) when a tomato hits YOU. A little bit, felt for about a third of a second.")]
        [SerializeField] float hitOnMeShake = 0.11f;
        [Tooltip("How much the view also tilts while shaking (degrees per metre of shake). 0 = move only.")]
        [SerializeField] float shakeTilt = 14f;
        [Tooltip("Game speed during a knockout slow-motion (0.25 = 4x slower).")]
        [SerializeField, Range(0.05f, 1f)] float slowMoScale = 0.25f;
        [Tooltip("Slow motion length in real seconds.")]
        [SerializeField] float slowMoDuration = 1.1f;
        [SerializeField] float slowMoFovKick = 14f;

        Camera cam;
        float aimBlend;
        float fovKick, shake, slowTimer;
        float baseFixedDelta = 0.02f;
        MatchManager subscribed;
        Vector3 smoothedPivot;
        Vector3 pivotVelocity;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 8f;
        public bool Aiming { get; set; }
        public Transform Target => target;
        public Camera Cam => cam;

        public Vector3 PlanarForward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public Vector3 PlanarRight => Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFixedDelta = Time.timeScale > 0.99f ? Time.fixedDeltaTime : 0.02f;
            if (target != null) SetTarget(target, true);
        }

        public void SetTarget(Transform newTarget, bool snap)
        {
            target = newTarget;
            if (newTarget == null || !snap) return;

            Yaw = newTarget.eulerAngles.y;
            Pitch = 8f;
            smoothedPivot = newTarget.position + pivotOffset;
            pivotVelocity = Vector3.zero;
        }

        public void AddLook(Vector2 delta)
        {
            Yaw += delta.x;
            Pitch = Mathf.Clamp(Pitch - delta.y, minPitch, maxPitch);
        }

        void OnEnable() => RednessHealth.AnyHit += OnAnyHit;

        void OnDisable()
        {
            RednessHealth.AnyHit -= OnAnyHit;
            if (subscribed != null) subscribed.Elimination -= OnElimination;
            subscribed = null;
            EndSlowMo();
        }

        void OnDestroy() => EndSlowMo();

        TeamMember Me => MatchManager.Instance != null ? MatchManager.Instance.LocalPlayer : null;

        void OnAnyHit(RednessHealth victim, TeamMember attacker)
        {
            var me = Me;
            if (me == null) return;
            bool hitByMe = attacker == me;
            bool hitOnMe = victim != null && victim.gameObject == me.gameObject;
            if (hitByMe || hitOnMe)
            {
                fovKick = Mathf.Max(fovKick, hitFovKick);   // SPLAT! small zoom punch + shake
                shake = Mathf.Max(shake, hitOnMe ? hitOnMeShake : hitShake); // a hit ON you shakes a bit more
            }
        }

        void OnElimination(TeamMember victim, TeamMember attacker)
        {
            var me = Me;
            if (me == null) return;
            if (attacker == me && victim != me) StartSlowMo(); // only when YOU knock someone out
        }

        /// <summary>Slow-motion + zoom (e.g. for a knockout). Safe to call any time.</summary>
        public void StartSlowMo()
        {
            slowTimer = slowMoDuration;
            fovKick = Mathf.Max(fovKick, slowMoFovKick);
            shake = Mathf.Max(shake, hitShake * 2f);
            UISfx.Whoosh();
        }

        void UpdateSlamEffects(float udt)
        {
            if (subscribed != MatchManager.Instance)
            {
                if (subscribed != null) subscribed.Elimination -= OnElimination;
                subscribed = MatchManager.Instance;
                if (subscribed != null) subscribed.Elimination += OnElimination;
            }

            if (slowTimer > 0f)
            {
                slowTimer -= udt;
                float t = 1f - Mathf.Clamp01(slowTimer / slowMoDuration);       // 0 -> 1
                float speed = t < 0.7f ? slowMoScale : Mathf.Lerp(slowMoScale, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f));
                if (!NetBridge.IsOnline) SetTimeScale(speed);                  // online: never slow the shared match
                if (slowTimer <= 0f) EndSlowMo();
                fovKick = Mathf.MoveTowards(fovKick, 0f, udt * slowMoFovKick * 0.6f); // hold the zoom, ease out
            }
            else
            {
                fovKick = Mathf.MoveTowards(fovKick, 0f, udt * 40f);           // quick punch
            }
            shake = Mathf.MoveTowards(shake, 0f, udt * 0.35f);
        }

        void SetTimeScale(float s)
        {
            Time.timeScale = s;
            Time.fixedDeltaTime = baseFixedDelta * s; // keep physics (flying tomatoes) smooth in slow motion
        }

        void EndSlowMo()
        {
            slowTimer = 0f;
            if (!Mathf.Approximately(Time.timeScale, 1f) && !NetBridge.IsOnline) SetTimeScale(1f);
        }

        void LateUpdate()
        {
            float udt = Time.unscaledDeltaTime;
            UpdateSlamEffects(udt);
            if (target == null) return;

            aimBlend = Mathf.MoveTowards(aimBlend, Aiming ? 1f : 0f, aimBlendSpeed * Time.deltaTime);

            Vector3 pivotTarget = target.position + pivotOffset;
            smoothedPivot = (smoothedPivot - pivotTarget).sqrMagnitude > 25f
                ? pivotTarget
                : Vector3.SmoothDamp(smoothedPivot, pivotTarget, ref pivotVelocity, pivotSmoothTime);

            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 offset = Vector3.Lerp(shoulderOffset, aimOffset, aimBlend);

            // Pivot -> shoulder (don't push the camera into a wall beside the player).
            Vector3 shoulder = smoothedPivot + rot * new Vector3(offset.x, offset.y, 0f);
            Vector3 toShoulder = shoulder - smoothedPivot;
            float toShoulderLen = toShoulder.magnitude;
            if (toShoulderLen > 0.001f &&
                PhysicsUtil.SphereCast(smoothedPivot, collisionRadius, toShoulder / toShoulderLen, toShoulderLen, target, out var sideHit))
            {
                shoulder = smoothedPivot + toShoulder / toShoulderLen * sideHit.distance;
            }

            // Shoulder -> back (pull in when a wall is behind).
            Vector3 back = rot * new Vector3(0f, 0f, offset.z);
            float backLen = back.magnitude;
            Vector3 camPos = shoulder + back;
            if (backLen > 0.001f &&
                PhysicsUtil.SphereCast(shoulder, collisionRadius, back / backLen, backLen, target, out var backHit))
            {
                camPos = shoulder + back / backLen * Mathf.Max(0.2f, backHit.distance);
            }

            // Shake (smooth noise, real time so it also shakes in slow motion).
            Quaternion finalRot = rot;
            if (shake > 0.0005f)
            {
                float tt = Time.unscaledTime * 28f;
                float nx = (Mathf.PerlinNoise(tt, 0.3f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(0.7f, tt) - 0.5f) * 2f;
                camPos += rot * new Vector3(nx, ny, 0f) * shake;

                // A small tilt on top of the movement makes a hit feel like an impact.
                float nz = (Mathf.PerlinNoise(tt, 5.1f) - 0.5f) * 2f;
                finalRot = rot * Quaternion.Euler(ny * shake * shakeTilt, nx * shake * shakeTilt, nz * shake * shakeTilt);
            }

            transform.SetPositionAndRotation(camPos, finalRot);
            cam.fieldOfView = Mathf.Lerp(normalFov, aimFov, aimBlend) - fovKick;
        }

        /// <summary>The world point under the crosshair (screen centre).</summary>
        public Vector3 GetAimPoint(Transform ignoreRoot, float maxDistance = 120f)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            // Start the ray level with the character so walls behind the player aren't picked.
            float skip = target != null ? Mathf.Max(0f, Vector3.Dot(smoothedPivot - ray.origin, ray.direction)) : 0f;
            Vector3 origin = ray.origin + ray.direction * skip;

            if (PhysicsUtil.Raycast(origin, ray.direction, maxDistance, ignoreRoot, out var hit))
                return hit.point;
            return origin + ray.direction * maxDistance;
        }
    }
}
