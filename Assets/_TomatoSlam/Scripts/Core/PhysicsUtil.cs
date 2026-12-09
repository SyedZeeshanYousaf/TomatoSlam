using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Ray and sphere casts that skip one character (its root) and any flying tomatoes.
    /// </summary>
    public static class PhysicsUtil
    {
        static readonly RaycastHit[] Buffer = new RaycastHit[48];

        public static bool Raycast(Vector3 origin, Vector3 direction, float distance, Transform ignoreRoot, out RaycastHit hit)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Buffer, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return PickClosest(count, ignoreRoot, out hit);
        }

        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, Transform ignoreRoot, out RaycastHit hit)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, Buffer, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return PickClosest(count, ignoreRoot, out hit);
        }

        static bool PickClosest(int count, Transform ignoreRoot, out RaycastHit hit)
        {
            hit = default;
            bool found = false;
            float best = float.MaxValue;
            Transform root = ignoreRoot != null ? ignoreRoot.root : null;

            for (int i = 0; i < count; i++)
            {
                var h = Buffer[i];
                if (h.collider == null) continue;
                if (root != null && h.collider.transform.root == root) continue;

                // Skip dynamic bodies (tomatoes in flight, splash droplets).
                var rb = h.rigidbody;
                if (rb != null && !rb.isKinematic) continue;

                if (h.distance < best)
                {
                    best = h.distance;
                    hit = h;
                    found = true;
                }
            }

            return found;
        }
    }
}
