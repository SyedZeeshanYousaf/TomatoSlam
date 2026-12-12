using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Floating joystick: the base appears under the thumb, the knob follows (clamped).</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float Radius = 115f;
        [SerializeField] RectTransform zone, stickBase, knob;
        [SerializeField] Image baseImg, knobImg;
        [SerializeField] Vector2 home;
        int pointer = -100;

        void Awake()
        {
            if (zone == null) zone = (RectTransform)transform;
        }

        public void Build(Vector2 homePosition)
        {
            zone = (RectTransform)transform;
            home = homePosition;
            baseImg = UIFactory.CreateImage("Base", zone, Vector2.zero, new Vector2(0.5f, 0.5f), home, new Vector2(Radius * 2.2f, Radius * 2.2f),
                new Color(UIFactory.Azul.r, UIFactory.Azul.g, UIFactory.Azul.b, 0.35f), RuntimeSprites.Circle);
            UIFactory.CreateImage("Rim", baseImg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(Radius * 2.2f, Radius * 2.2f), new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.85f), RuntimeSprites.Ring);
            // four little direction tiles
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var d = UIFactory.CreateImage("Dot" + i, baseImg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Radius * 0.82f, new Vector2(18f, 18f), UIFactory.Saffron, RuntimeSprites.Circle);
                d.raycastTarget = false;
            }
            stickBase = baseImg.rectTransform;
            knobImg = UIFactory.CreateImage("Knob", stickBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(110f, 110f), UIFactory.TomatoRed, RuntimeSprites.Circle);
            UIFactory.CreateImage("KnobRim", knobImg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(110f, 110f), UIFactory.Gold, RuntimeSprites.Ring);
            UIFactory.CreateImage("Shine", knobImg.transform, new Vector2(0.35f, 0.68f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(30f, 22f), new Color(1f, 1f, 1f, 0.45f), RuntimeSprites.Circle);
            knob = knobImg.rectTransform;
            baseImg.raycastTarget = false;
            knobImg.raycastTarget = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != -100) return;
            pointer = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out Vector2 local);
            stickBase.anchoredPosition = local + zone.rect.size * zone.pivot; // zone-local -> anchored (anchor at bottom-left)
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase, e.position, e.pressEventCamera, out Vector2 local);
            Vector2 offset = Vector2.ClampMagnitude(local, Radius);
            knob.anchoredPosition = offset;
            Vector2 v = offset / Radius;
            TouchInput.Move = v.magnitude < 0.12f ? Vector2.zero : v; // small dead zone
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            pointer = -100;
            knob.anchoredPosition = Vector2.zero;
            TouchInput.Move = Vector2.zero;
        }

        void Update()
        {
            bool active = pointer != -100;
            if (!active) stickBase.anchoredPosition = Vector2.Lerp(stickBase.anchoredPosition, home, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            float a = active ? 0.9f : 0.5f;
            baseImg.color = new Color(UIFactory.Azul.r, UIFactory.Azul.g, UIFactory.Azul.b, 0.35f * a);
            knobImg.color = new Color(UIFactory.TomatoRed.r, UIFactory.TomatoRed.g, UIFactory.TomatoRed.b, a + 0.1f);
        }

        void OnDisable()
        {
            pointer = -100;
            TouchInput.Move = Vector2.zero;
        }
    }
}
