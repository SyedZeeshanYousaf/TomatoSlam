using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Gentle pendulum sway (papel picado flags, hanging signs).</summary>
    public class UISway : MonoBehaviour
    {
        public float angle = 5f;
        public float speed = 1.6f;
        public float phase;
        RectTransform rt;

        void Awake() => rt = (RectTransform)transform;

        void Update()
        {
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * speed + phase) * angle);
        }
    }
}
