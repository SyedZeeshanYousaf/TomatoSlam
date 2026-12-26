using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Left half of the screen. Static joystick: it stays at its resting spot and only moves when you press on it.
    /// Quick tap anywhere else on this half = throw a tomato (if Tap To Throw is ticked). Untick Static for a floating stick.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float Radius = 115f;
        [SerializeField] RectTransform zone, stickBase, knob;
        [SerializeField] Image baseImg, knobImg;
        [SerializeField] Vector2 home;

        [Header("Static joystick")]
        [Tooltip("On: the stick stays at its resting spot and must be pressed there. Off: it appears under the thumb anywhere in the zone.")]
        [SerializeField] bool isStatic = true;
        [Tooltip("How far from the stick centre a press still grabs it (1 = the knob's travel radius).")]
        [SerializeField, Range(1f, 2f)] float grabScale = 1.4f;

        [Header("Tap to throw")]
        [Tooltip("A quick tap on this zone (outside the joystick when it is static) throws a tomato.")]
        [SerializeField] bool tapToThrow = false;
        [Tooltip("Longest touch (seconds) that still counts as a tap.")]
        [SerializeField, Range(0.05f, 0.6f)] float tapMaxTime = 0.25f;
        [Tooltip("How far the finger may slide (fraction of screen height) and still count as a tap.")]
        [SerializeField, Range(0.005f, 0.1f)] float tapMaxMove = 0.035f;

        int pointer = -100;
        struct Touchdown { public float time; public Vector2 start; public float moved; }
        readonly System.Collections.Generic.Dictionary<int, Touchdown> touches = new System.Collections.Generic.Dictionary<int, Touchdown>();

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
            if (isStatic)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out Vector2 zl);
                Vector2 inZone = zl + zone.rect.size * zone.pivot;   // from the zone's bottom-left, like the stick's resting position
                bool onStick = pointer == -100 && (inZone - home).magnitude <= Radius * grabScale;
                if (!onStick)
                {   // not on the stick: this finger can only tap to throw
                    touches[e.pointerId] = new Touchdown { time = Time.unscaledTime, start = e.position, moved = 0f };
                    return;
                }
                pointer = e.pointerId;   // the stick finger never throws
                OnDrag(e);
                return;
            }
            touches[e.pointerId] = new Touchdown { time = Time.unscaledTime, start = e.position, moved = 0f };
            if (pointer != -100) return;   // a second finger: can only tap-throw
            pointer = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out Vector2 local);
            stickBase.anchoredPosition = local + zone.rect.size * zone.pivot; // zone-local -> anchored (anchor at bottom-left)
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (touches.TryGetValue(e.pointerId, out var td))
            {
                td.moved = Mathf.Max(td.moved, (e.position - td.start).magnitude);
                touches[e.pointerId] = td;
            }
            if (e.pointerId != pointer) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase, e.position, e.pressEventCamera, out Vector2 local);
            Vector2 offset = Vector2.ClampMagnitude(local, Radius);
            knob.anchoredPosition = offset;
            Vector2 v = offset / Radius;
            TouchInput.Move = v.magnitude < 0.12f ? Vector2.zero : v; // small dead zone
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (touches.TryGetValue(e.pointerId, out var td))
            {
                touches.Remove(e.pointerId);
                bool quick = Time.unscaledTime - td.time <= tapMaxTime;
                bool still = td.moved <= tapMaxMove * Screen.height;
                if (tapToThrow && quick && still) TouchInput.PressFire();   // fire pressed + not held = instant throw
            }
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
            touches.Clear();
            pointer = -100;
            TouchInput.Move = Vector2.zero;
        }
    }
}
