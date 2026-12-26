using UnityEngine;

namespace TomatoSlam
{
    public static class Ballistics
    {
        public static float Gravity => -Physics.gravity.y;

        /// <summary>Can a throw at this speed reach the target at all?</summary>
        public static bool InRange(Vector3 origin, Vector3 target, float speed, float gravity)
        {
            Vector3 d = target - origin;
            float x2 = d.x * d.x + d.z * d.z, v2 = speed * speed;
            return v2 * v2 - gravity * (gravity * x2 + 2f * d.y * v2) >= 0f;
        }

        /// <summary>
        /// Launch velocity that lands a projectile thrown at <paramref name="speed"/> on <paramref name="target"/>,
        /// using the flatter of the two possible arcs. If the target is out of range it throws at 45°
        /// (maximum distance) toward it.
        /// </summary>
        public static Vector3 SolveVelocity(Vector3 origin, Vector3 target, float speed, float gravity)
        {
            Vector3 delta = target - origin;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float x = flat.magnitude;
            float y = delta.y;

            if (x < 0.05f)
                return (delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.up) * speed;
            if (gravity <= 0.0001f)
                return delta.normalized * speed;

            float v2 = speed * speed;
            float disc = v2 * v2 - gravity * (gravity * x * x + 2f * y * v2);
            float angle = disc < 0f
                ? 45f * Mathf.Deg2Rad
                : Mathf.Atan2(v2 - Mathf.Sqrt(disc), gravity * x);

            Vector3 dir = flat / x;
            return dir * (Mathf.Cos(angle) * speed) + Vector3.up * (Mathf.Sin(angle) * speed);
        }
    }
}
