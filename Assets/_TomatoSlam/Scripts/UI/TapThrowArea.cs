using UnityEngine;
using UnityEngine.EventSystems;

namespace TomatoSlam
{
    /// <summary>
    /// Right side of the screen: a quick tap throws a tomato (tap tap = throw throw).
    /// Covers any gap the look area leaves on wide phones; the look area itself also throws on a tap.
    /// Sits behind the joystick and buttons, so those still get their own touches.
    /// </summary>
    public class TapThrowArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("Longest touch (seconds) that still counts as a tap.")]
        [SerializeField, Range(0.05f, 0.6f)] float tapMaxTime = 0.25f;
        [Tooltip("How far the finger may slide (fraction of screen height) and still count as a tap.")]
        [SerializeField, Range(0.005f, 0.1f)] float tapMaxMove = 0.035f;

        struct Touchdown { public float time; public Vector2 start; public float moved; }
        readonly System.Collections.Generic.Dictionary<int, Touchdown> touches = new System.Collections.Generic.Dictionary<int, Touchdown>();

        public void OnPointerDown(PointerEventData e) =>
            touches[e.pointerId] = new Touchdown { time = Time.unscaledTime, start = e.position, moved = 0f };

        public void OnDrag(PointerEventData e)
        {
            if (!touches.TryGetValue(e.pointerId, out var td)) return;
            td.moved = Mathf.Max(td.moved, (e.position - td.start).magnitude);
            touches[e.pointerId] = td;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!touches.TryGetValue(e.pointerId, out var td)) return;
            touches.Remove(e.pointerId);
            if (Time.unscaledTime - td.time <= tapMaxTime && td.moved <= tapMaxMove * Screen.height)
                TouchInput.PressFire();   // fire pressed + not held = instant throw at the crosshair
        }

        void OnDisable() => touches.Clear();
    }
}
