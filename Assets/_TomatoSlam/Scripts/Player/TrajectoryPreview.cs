using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Draws the predicted tomato arc and a landing marker while charging.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TrajectoryPreview : MonoBehaviour
    {
        [SerializeField] Transform landingMarker;
        [SerializeField] int maxPoints = 70;
        [SerializeField] float timeStep = 0.035f;

        LineRenderer line;
        Vector3[] points;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Transform marker) => landingMarker = marker;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            points = new Vector3[maxPoints];
            Hide();
        }

        public void Show(Vector3 origin, Vector3 velocity, Transform ignoreRoot)
        {
            Vector3 g = Physics.gravity;
            Vector3 p = origin;
            Vector3 v = velocity;
            int count = 0;
            points[count++] = p;

            bool landed = false;
            Vector3 landPoint = Vector3.zero;
            Vector3 landNormal = Vector3.up;

            for (int i = 1; i < maxPoints; i++)
            {
                Vector3 next = p + v * timeStep + 0.5f * timeStep * timeStep * g;
                v += g * timeStep;
                Vector3 seg = next - p;
                float len = seg.magnitude;

                if (len > 0.0001f && PhysicsUtil.Raycast(p, seg / len, len, ignoreRoot, out var hit))
                {
                    points[count++] = hit.point;
                    landed = true;
                    landPoint = hit.point;
                    landNormal = hit.normal;
                    break;
                }

                points[count++] = next;
                p = next;
            }

            line.positionCount = count;
            for (int i = 0; i < count; i++) line.SetPosition(i, points[i]);
            line.enabled = true;

            if (landingMarker != null)
            {
                landingMarker.gameObject.SetActive(landed);
                if (landed)
                {
                    landingMarker.SetPositionAndRotation(
                        landPoint + landNormal * 0.02f,
                        Quaternion.FromToRotation(Vector3.up, landNormal));
                }
            }
        }

        public void Hide()
        {
            if (line != null)
            {
                line.enabled = false;
                line.positionCount = 0;
            }
            if (landingMarker != null) landingMarker.gameObject.SetActive(false);
        }
    }
}
