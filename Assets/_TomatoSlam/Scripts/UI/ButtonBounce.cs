using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Buttons grow a little on hover and squash on click.</summary>
    public class ButtonBounce : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        float target = 1f, scale = 1f;
        Selectable selectable;

        void Awake() => selectable = GetComponent<Selectable>();

        public void OnPointerEnter(PointerEventData e) { if (Interactable) target = 1.05f; }
        public void OnPointerExit(PointerEventData e) => target = 1f;
        public void OnPointerDown(PointerEventData e) { if (Interactable) target = 0.94f; }
        public void OnPointerUp(PointerEventData e) => target = 1.05f;

        bool Interactable => selectable == null || selectable.interactable;

        void Update()
        {
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
