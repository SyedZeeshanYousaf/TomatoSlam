using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Slides/fades a UI element in when the scene starts (runtime only; the edit-mode position is the end position).</summary>
    public class UIIntro : MonoBehaviour
    {
        public Vector2 from = new Vector2(0f, -80f);
        public float delay;
        public float duration = 0.5f;

        RectTransform rt;
        CanvasGroup group;
        Vector2 target;
        float t;

        void Start()
        {
            rt = (RectTransform)transform;
            target = rt.anchoredPosition;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            Apply(0f);
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((t - delay) / duration);
            Apply(k);
            if (k >= 1f) enabled = false;
        }

        void Apply(float k)
        {
            // ease out back: overshoots a little, like a sign dropping into place
            const float c1 = 1.5f, c3 = c1 + 1f;
            float e = k <= 0f ? 0f : 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            rt.anchoredPosition = target + from * (1f - e);
            group.alpha = Mathf.Clamp01(k * 2.5f);
        }
    }
}
