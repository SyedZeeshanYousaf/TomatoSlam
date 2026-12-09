using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Third-person over-the-shoulder camera with wall collision and an aim zoom while charging a throw.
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

        Camera cam;
        float aimBlend;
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

        void LateUpdate()
        {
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

            transform.SetPositionAndRotation(camPos, rot);
            cam.fieldOfView = Mathf.Lerp(normalFov, aimFov, aimBlend);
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
