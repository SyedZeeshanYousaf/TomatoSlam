using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Press/hold button; optional: dragging while held also aims the camera.</summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public Action onDown, onUp;
        public bool aimWhileHeld;
        float scale = 1f, target = 1f;
        int pointer = -100;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != -100) return;
            pointer = e.pointerId;
            target = 0.9f;
            onDown?.Invoke();
        }

        public void OnDrag(PointerEventData e)
        {
            if (aimWhileHeld && e.pointerId == pointer) TouchInput.AddLook(e.delta);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            pointer = -100;
            target = 1f;
            onUp?.Invoke();
        }

        void OnDisable()
        {
            if (pointer != -100) onUp?.Invoke();
            pointer = -100;
        }

        void Update()
        {
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
