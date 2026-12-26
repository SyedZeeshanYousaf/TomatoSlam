using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Right half: drag to look around / aim. (Throwing is a tap on the left half; Tap To Throw here is off.)</summary>
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Tap to throw")]
        [SerializeField] bool tapToThrow = false;
        [Tooltip("Longest touch (seconds) that still counts as a tap.")]
        [SerializeField, Range(0.05f, 0.6f)] float tapMaxTime = 0.25f;
        [Tooltip("How far the finger may slide (fraction of screen height) and still count as a tap.")]
        [SerializeField, Range(0.005f, 0.1f)] float tapMaxMove = 0.035f;

        int pointer = -100;
        float downTime, moved;
        Vector2 downPos;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != -100) return;
            pointer = e.pointerId;
            downTime = Time.unscaledTime; downPos = e.position; moved = 0f;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            TouchInput.AddLook(e.delta);
            moved = Mathf.Max(moved, (e.position - downPos).magnitude);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            pointer = -100;
            if (tapToThrow && Time.unscaledTime - downTime <= tapMaxTime && moved <= tapMaxMove * Screen.height)
                TouchInput.PressFire();   // fire pressed + not held = instant throw at the crosshair
        }

        void OnDisable() => pointer = -100;
    }
}
