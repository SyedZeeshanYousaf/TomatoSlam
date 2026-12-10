using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>On-screen controls' current values, read by PlayerController (offline and online).</summary>
    public static class TouchInput
    {
        public static bool Active;
        public static Vector2 Move;
        public static bool FireHeld;
        public static bool BoardHeld;
        static int fireFrame = -1, jumpFrame = -1, cancelFrame = -1;
        static Vector2 look;

        public static bool FirePressed => fireFrame == Time.frameCount;
        public static bool JumpPressed => jumpFrame == Time.frameCount;
        public static bool CancelPressed => cancelFrame == Time.frameCount;

        public static void PressFire() => fireFrame = Time.frameCount;
        public static void PressJump() => jumpFrame = Time.frameCount;
        public static void PressCancel() => cancelFrame = Time.frameCount;
        public static void AddLook(Vector2 pixels) => look += pixels;

        /// <summary>Look movement since the last call (screen pixels).</summary>
        public static Vector2 ConsumeLook()
        {
            Vector2 l = look;
            look = Vector2.zero;
            return l;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Active = false; Move = Vector2.zero; FireHeld = false; BoardHeld = false;
            fireFrame = jumpFrame = cancelFrame = -1; look = Vector2.zero;
        }

        /// <summary>Should touch controls be shown? (Settings: Auto = phones/tablets and touch screens.)</summary>
        public static bool ShouldShow()
        {
            switch (GameSettings.TouchControls)
            {
                case TouchControlsMode.On: return true;
                case TouchControlsMode.Off: return false;
                default: return Application.isMobilePlatform || Touchscreen.current != null;
            }
        }
    }

    /// <summary>
    /// Builds the on-screen controls in the HUD, Spanish style:
    /// floating joystick (left), THROW button (hold to charge, drag to aim, release to throw),
    /// jump, cancel, pause and leaderboard buttons, and a right-side area to look around.
    /// </summary>
    public class MobileControls : MonoBehaviour
    {
        RectTransform root;
        Image throwCharge, throwFace;
        GameObject cancelButton;
        CanvasGroup group;

        /// <summary>Hidden while the pause menu is open.</summary>
        public bool Hidden { get; set; }

        public void Build(Transform canvas, Action onPause)
        {
            TouchInput.Active = TouchInput.ShouldShow();
            if (!TouchInput.Active) return;

            root = UIFactory.Stretch("TouchControls", canvas);
            group = root.gameObject.AddComponent<CanvasGroup>();

            // Look area: the whole right half (buttons on top take their own touches).
            var look = UIFactory.CreateImage("LookArea", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero,
                new Vector2(960f, 1080f), new Color(0f, 0f, 0f, 0f));
            look.raycastTarget = true;
            look.gameObject.AddComponent<TouchLookArea>();

            // Joystick zone: the lower-left quarter; the stick appears where the thumb lands.
            var zone = UIFactory.CreateImage("JoystickZone", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 150f),
                new Vector2(760f, 640f), new Color(0f, 0f, 0f, 0f));
            zone.raycastTarget = true;
            var stick = zone.gameObject.AddComponent<VirtualJoystick>();
            stick.Build(new Vector2(270f, 170f));

            // THROW (big, bottom-right)
            var throwBtn = RoundButton("Throw", new Vector2(1f, 0f), new Vector2(-240f, 300f), 230f, UIFactory.TomatoRed, "THROW", 34);
            throwFace = throwBtn;
            throwCharge = UIFactory.CreateImage("Charge", throwBtn.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(262f, 262f), UIFactory.Saffron, RuntimeSprites.Ring);
            throwCharge.type = Image.Type.Filled;
            throwCharge.fillMethod = Image.FillMethod.Radial360;
            throwCharge.fillOrigin = (int)Image.Origin360.Top;
            throwCharge.fillAmount = 0f;
            // a little tomato icon
            var icon = UIFactory.CreateImage("Tomato", throwBtn.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f),
                new Vector2(70f, 64f), new Color(0.95f, 0.25f, 0.15f), RuntimeSprites.Circle);
            UIFactory.CreateImage("Stem", icon.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f),
                new Vector2(28f, 12f), UIFactory.Olive, RuntimeSprites.Rounded);
            var fire = throwBtn.gameObject.AddComponent<TouchButton>();
            fire.onDown = () => { TouchInput.FireHeld = true; TouchInput.PressFire(); };
            fire.onUp = () => TouchInput.FireHeld = false;
            fire.aimWhileHeld = true;

            // CANCEL (only while charging)
            var cancel = RoundButton("Cancel", new Vector2(1f, 0f), new Vector2(-440f, 470f), 110f, UIFactory.DarkButton, "X", 44);
            cancel.gameObject.AddComponent<TouchButton>().onDown = () => { TouchInput.PressCancel(); TouchInput.FireHeld = false; };
            cancelButton = cancel.gameObject;
            cancelButton.SetActive(false);

            // JUMP
            var jump = RoundButton("Jump", new Vector2(1f, 0f), new Vector2(-470f, 200f), 140f, UIFactory.Azul, "JUMP", 26);
            jump.gameObject.AddComponent<TouchButton>().onDown = TouchInput.PressJump;

            // PAUSE + LEADERBOARD (top right, under the yellow team panel)
            var pause = RoundButton("Pause", new Vector2(1f, 1f), new Vector2(-82f, -205f), 92f, UIFactory.DarkButton, "II", 34);
            pause.gameObject.AddComponent<TouchButton>().onDown = () => onPause?.Invoke();
            var board = RoundButton("Board", new Vector2(1f, 1f), new Vector2(-190f, -205f), 92f, UIFactory.DarkButton, "", 30);
            UIFactory.CreateImage("Crown", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(52f, 52f), UIFactory.Gold, RuntimeSprites.Crown);
            var boardBtn = board.gameObject.AddComponent<TouchButton>();
            boardBtn.onDown = () => TouchInput.BoardHeld = true;
            boardBtn.onUp = () => TouchInput.BoardHeld = false;
        }

        Image RoundButton(string name, Vector2 anchor, Vector2 position, float size, Color color, string label, int fontSize)
        {
            var shadow = UIFactory.CreateImage(name + "Shadow", root, anchor, new Vector2(0.5f, 0.5f), position + new Vector2(4f, -7f),
                new Vector2(size, size), new Color(0f, 0f, 0f, 0.35f), RuntimeSprites.Circle);
            var img = UIFactory.CreateImage(name, root, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(size, size),
                new Color(color.r, color.g, color.b, 0.92f), RuntimeSprites.Circle);
            img.raycastTarget = true;
            var rim = UIFactory.CreateImage("Rim", img.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size, size), UIFactory.Gold, RuntimeSprites.Ring);
            rim.raycastTarget = false;
            if (!string.IsNullOrEmpty(label))
            {
                var t = UIFactory.CreateHeading("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, name == "Throw" ? -38f : 0f), new Vector2(size, size * 0.5f));
            }
            shadow.transform.SetSiblingIndex(img.transform.GetSiblingIndex());
            return img;
        }

        void Update()
        {
            if (root == null) return;
            var match = MatchManager.Instance;
            var local = match != null ? match.LocalPlayer : null;
            bool alive = local != null && local.IsAlive;
            bool playing = match != null && match.State == MatchState.Playing;

            group.alpha = Mathf.MoveTowards(group.alpha, alive ? 1f : 0.35f, Time.unscaledDeltaTime * 3f);
            bool hideForBoard = match != null && (match.State == MatchState.MatchOver);
            bool show = !hideForBoard && !Hidden;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);

            var thrower = local != null ? local.Thrower : null;
            bool charging = thrower != null && thrower.IsCharging && TouchInput.FireHeld;
            throwCharge.fillAmount = charging ? Mathf.Max(0.03f, thrower.Charge) : 0f;
            float pulse = charging ? 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 18f) * thrower.Charge : 1f;
            throwFace.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            cancelButton.SetActive(playing && TouchInput.FireHeld);
        }

        void OnDestroy()
        {
            TouchInput.Move = Vector2.zero;
            TouchInput.FireHeld = false;
            TouchInput.BoardHeld = false;
        }
    }

    /// <summary>Floating joystick: the base appears under the thumb, the knob follows (clamped).</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float Radius = 115f;
        RectTransform zone, stickBase, knob;
        Image baseImg, knobImg;
        Vector2 home;
        int pointer = -100;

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

    /// <summary>Drag anywhere on the right half to look around.</summary>
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int pointer = -100;

        public void OnPointerDown(PointerEventData e) { if (pointer == -100) pointer = e.pointerId; }
        public void OnDrag(PointerEventData e) { if (e.pointerId == pointer) TouchInput.AddLook(e.delta); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == pointer) pointer = -100; }
    }
}
