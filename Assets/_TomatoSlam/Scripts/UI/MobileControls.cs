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
    /// static joystick (left half) with tap-to-throw anywhere else on the left half, camera drag
    /// (right half), plus jump, cancel, pause and leaderboard buttons.
    /// </summary>
    public class MobileControls : MonoBehaviour
    {
        // ---- saved in the scene by HUD "Build HUD (Edit Mode)" (under HUD Canvas/TouchControls)
        [Header("Touch controls in the scene (filled by 'Build HUD')")]
        [SerializeField] RectTransform root;
        [SerializeField] Image throwCharge, throwFace;
        [SerializeField] GameObject cancelButton;
        [SerializeField] CanvasGroup group;
        [SerializeField] TouchButton throwTouch, cancelTouch, jumpTouch, pauseTouch, boardTouch;
        [Tooltip("Show the big THROW button (hold to charge). Off = tap the right half to throw (drag there to look).")]
        [SerializeField] bool throwButton = false;

        // Touch layout: left half = static joystick + tap to throw; right half = drag to look.
        static readonly Vector2 JoystickHome = new Vector2(270f, 320f);   // where the stick rests, from the zone's bottom-left

        /// <summary>Hidden while the pause menu is open.</summary>
        public bool Hidden { get; set; }

        /// <summary>What the pause button does (set by the HUD).</summary>
        public Action OnPause;

        void Start()
        {
            TouchInput.Active = TouchInput.ShouldShow();
            if (root == null) return;
            root.gameObject.SetActive(TouchInput.Active);

            ShowThrowButton(throwButton);

            // button actions are hooked up here (not saved in the scene)
            if (throwTouch != null)
            {
                throwTouch.onDown = () => { TouchInput.FireHeld = true; TouchInput.PressFire(); };
                throwTouch.onUp = () => TouchInput.FireHeld = false;
            }
            if (cancelTouch != null) cancelTouch.onDown = () => { TouchInput.PressCancel(); TouchInput.FireHeld = false; };
            if (jumpTouch != null) jumpTouch.onDown = TouchInput.PressJump;
            if (pauseTouch != null) pauseTouch.onDown = () => OnPause?.Invoke();
            if (boardTouch != null)
            {
                boardTouch.onDown = () => TouchInput.BoardHeld = true;
                boardTouch.onUp = () => TouchInput.BoardHeld = false;
            }
        }

        public void Build(Transform canvas)
        {
            root = UIFactory.Stretch("TouchControls", canvas);
            group = root.gameObject.AddComponent<CanvasGroup>();

            // Right half: drag = look around (the buttons on top take their own touches).
            var look = UIFactory.CreateImage("LookArea", root, Vector2.zero, Vector2.zero, Vector2.zero,
                Vector2.zero, new Color(0f, 0f, 0f, 0f));
            look.raycastTarget = true;
            look.gameObject.AddComponent<TouchLookArea>();

            // Joystick zone: the whole left half; the stick appears where the thumb lands.
            var zone = UIFactory.CreateImage("JoystickZone", root, Vector2.zero, Vector2.zero, Vector2.zero,
                Vector2.zero, new Color(0f, 0f, 0f, 0f));
            zone.raycastTarget = true;
            var stick = zone.gameObject.AddComponent<VirtualJoystick>();
            stick.Build(JoystickHome);
            FitZones(look.rectTransform, zone.rectTransform);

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
            throwTouch = throwBtn.gameObject.AddComponent<TouchButton>();
            throwTouch.aimWhileHeld = true;

            // CANCEL (only while charging)
            var cancel = RoundButton("Cancel", new Vector2(1f, 0f), new Vector2(-440f, 470f), 110f, UIFactory.DarkButton, "X", 44);
            cancelTouch = cancel.gameObject.AddComponent<TouchButton>();
            cancelButton = cancel.gameObject;
            cancelButton.SetActive(false);

            // JUMP
            var jump = RoundButton("Jump", new Vector2(1f, 0f), new Vector2(-470f, 200f), 140f, UIFactory.Azul, "JUMP", 26);
            jumpTouch = jump.gameObject.AddComponent<TouchButton>();

            // PAUSE + LEADERBOARD (top right, under the yellow team panel)
            var pause = RoundButton("Pause", new Vector2(1f, 1f), new Vector2(-82f, -205f), 92f, UIFactory.DarkButton, "II", 34);
            pauseTouch = pause.gameObject.AddComponent<TouchButton>();
            var board = RoundButton("Board", new Vector2(1f, 1f), new Vector2(-190f, -205f), 92f, UIFactory.DarkButton, "", 30);
            UIFactory.CreateImage("Crown", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(52f, 52f), UIFactory.Gold, RuntimeSprites.Crown);
            boardTouch = board.gameObject.AddComponent<TouchButton>();
        }

        void ShowThrowButton(bool on)
        {
            if (throwFace == null) return;
            throwFace.gameObject.SetActive(on);
            var shadow = throwFace.transform.parent != null ? throwFace.transform.parent.Find(throwFace.name + "Shadow") : null;
            if (shadow != null) shadow.gameObject.SetActive(on);
        }

        /// <summary>Joystick zone = left half, camera zone = right half (both stretch with the screen).</summary>
        static void FitZones(RectTransform look, RectTransform zone)
        {
            if (look != null)
            {
                look.anchorMin = new Vector2(0.5f, 0f); look.anchorMax = Vector2.one;
                look.pivot = new Vector2(0f, 0f); look.anchoredPosition = Vector2.zero; look.sizeDelta = Vector2.zero;
            }
            if (zone != null)
            {
                zone.anchorMin = Vector2.zero; zone.anchorMax = new Vector2(0.5f, 1f);
                zone.pivot = new Vector2(0f, 0f); zone.anchoredPosition = Vector2.zero; zone.sizeDelta = Vector2.zero;
            }
        }

        /// <summary>Transparent right-half touch area that throws on a quick tap (first child = behind everything else).</summary>
        RectTransform AddTapThrowArea()
        {
            var t = root.Find("TapThrowArea") as RectTransform;
            if (t == null)
            {
                var img = UIFactory.CreateImage("TapThrowArea", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
                img.raycastTarget = true;
                img.gameObject.AddComponent<TapThrowArea>();
                t = img.rectTransform;
            }
            t.anchorMin = new Vector2(0.5f, 0f); t.anchorMax = Vector2.one;   // the right half, on any screen shape
            t.pivot = Vector2.zero; t.anchoredPosition = Vector2.zero; t.sizeDelta = Vector2.zero;
            t.SetSiblingIndex(0);
            return t;
        }

#if UNITY_EDITOR
        /// <summary>Saved HUD: tap the right side to throw (tap area + look area), joystick no longer throws, THROW button hidden.</summary>
        public bool TouchZonesInEditor()
        {
            if (root == null) return false;
            var look = root.Find("LookArea") as RectTransform;
            var zone = root.Find("JoystickZone") as RectTransform;
            if (look == null || zone == null) return false;
            FitZones(look, zone);
            var tap = root.Find("TapThrowArea");
            if (tap != null) tap.gameObject.SetActive(false);   // throwing is a tap on the left half (outside the joystick), so the extra tap area is not needed
            foreach (var l in look.GetComponentsInChildren<TouchLookArea>(true))
            { var so = new UnityEditor.SerializedObject(l); so.FindProperty("tapToThrow").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            foreach (var j in zone.GetComponentsInChildren<VirtualJoystick>(true))
            {
                var so = new UnityEditor.SerializedObject(j);
                so.FindProperty("tapToThrow").boolValue = true;
                so.FindProperty("isStatic").boolValue = true;
                so.FindProperty("home").vector2Value = JoystickHome;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var me = new UnityEditor.SerializedObject(this);
            me.FindProperty("throwButton").boolValue = false;
            me.ApplyModifiedPropertiesWithoutUndo();
            ShowThrowButton(false);
            // only the joystick + pause + leaderboard stay: Jump, THROW and the cancel (X) button are hidden
            foreach (var n in new[] { "Jump", "JumpShadow", "Cancel", "CancelShadow", "Throw", "ThrowShadow" })
            { var b = root.Find(n); if (b != null) b.gameObject.SetActive(false); }
            UnityEditor.EditorUtility.SetDirty(look); UnityEditor.EditorUtility.SetDirty(zone);
            return true;
        }

        /// <summary>Show/hide the big THROW button (bottom-right: hold to charge, slide to aim, release to throw). Nothing else changes.</summary>
        public bool ThrowButtonInEditor(bool on)
        {
            if (root == null) return false;
            var me = new UnityEditor.SerializedObject(this);
            me.FindProperty("throwButton").boolValue = on;
            me.ApplyModifiedPropertiesWithoutUndo();
            ShowThrowButton(on);
            UnityEditor.EditorUtility.SetDirty(this);
            return true;
        }

        public bool TapThrowInEditor()
        {
            if (root == null) return false;
            AddTapThrowArea();
            foreach (var j in root.GetComponentsInChildren<VirtualJoystick>(true))
            { var so = new UnityEditor.SerializedObject(j); so.FindProperty("tapToThrow").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            foreach (var l in root.GetComponentsInChildren<TouchLookArea>(true))
            { var so = new UnityEditor.SerializedObject(l); so.FindProperty("tapToThrow").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            var me = new UnityEditor.SerializedObject(this);
            me.FindProperty("throwButton").boolValue = false;
            me.ApplyModifiedPropertiesWithoutUndo();
            ShowThrowButton(false);
            return true;
        }
#endif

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
            if (!TouchInput.Active)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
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




}
