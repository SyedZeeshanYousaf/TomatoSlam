using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Drag anywhere on the right half to look around.</summary>
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int pointer = -100;

        public void OnPointerDown(PointerEventData e) { if (pointer == -100) pointer = e.pointerId; }
        public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) TouchInput.AddLook(e.delta); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == pointer) pointer = -100; }
    }
}
