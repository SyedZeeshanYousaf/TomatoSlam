using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Small helpers to build uGUI screens from code, in a Spanish fiesta style:
    /// deep wine panels with a double gold trim, red/gold buttons, azulejo tile strips,
    /// papel picado bunting and ribbon banners.
    /// Fonts: drop TTF files in Assets/_TomatoSlam/Resources/Fonts named "Heading" and/or "Body" to use them.
    /// </summary>
    public static class UIFactory
    {
        // ---- Spanish palette -------------------------------------------------------
        public static readonly Color Wine = new Color(0.33f, 0.06f, 0.05f, 0.93f);
        public static readonly Color Gold = new Color(0.97f, 0.74f, 0.18f);
        public static readonly Color Saffron = new Color(0.98f, 0.80f, 0.22f);
        public static readonly Color Terracotta = new Color(0.78f, 0.38f, 0.19f);
        public static readonly Color Azul = new Color(0.10f, 0.29f, 0.60f);
        public static readonly Color Olive = new Color(0.33f, 0.50f, 0.18f);
        public static readonly Color Ink = new Color(0.20f, 0.07f, 0.03f);

        // Kept for existing screens
        public static readonly Color PanelColor = Wine;
        public static readonly Color Cream = new Color(0.98f, 0.91f, 0.76f);
        public static readonly Color TomatoRed = new Color(0.80f, 0.14f, 0.09f);
        public static readonly Color DarkButton = new Color(0.30f, 0.12f, 0.08f, 0.96f);

        static Font font, headingFont;

        /// <summary>Body font: Resources/Fonts/Body if present, else Unity's built-in.</summary>
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/Body");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Display font for titles, banners and buttons: Resources/Fonts/Heading if present.</summary>
        public static Font HeadingFont
        {
            get
            {
                if (headingFont == null) headingFont = Resources.Load<Font>("Fonts/Heading");
                return headingFont != null ? headingFont : Font;
            }
        }

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image CreateImage(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color, Sprite sprite = null)
        {
            var rt = CreateRect(name, parent, anchor, pivot, position, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }
            return img;
        }

        /// <summary>Adds the double gold trim inside an element.</summary>
        public static Image AddTrim(Transform parent, Color color, float inset = 0f)
        {
            var rt = Stretch("Trim", parent);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RuntimeSprites.FrameBorder;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Wine panel with a double gold trim.</summary>
        public static Image CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var img = CreateImage(name, parent, anchor, pivot, position, size, PanelColor, RuntimeSprites.Rounded);
            AddTrim(img.transform, Gold);
            return img;
        }

        public static Text CreateText(string name, Transform parent, string text, int fontSize, Color color,
            TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, bool outline = false)
        {
            var rt = CreateRect(name, parent, anchor, pivot, position, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = outline ? HeadingFont : Font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = HeadingFont != Font && outline ? FontStyle.Normal : FontStyle.Bold;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.95f);
                o.effectDistance = new Vector2(3f, -3f);
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.45f);
                s.effectDistance = new Vector2(4f, -6f);
            }
            return t;
        }

        /// <summary>Big display text (title font, gold-ink outline).</summary>
        public static Text CreateHeading(string name, Transform parent, string text, int fontSize, Color color,
            TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            return CreateText(name, parent, text, fontSize, color, alignment, anchor, pivot, position, size, true);
        }

        public static Button CreateButton(string name, Transform parent, string label, Vector2 anchor,
            Vector2 position, Vector2 size, Color background, UnityAction onClick, int fontSize = 34)
        {
            var img = CreateImage(name, parent, anchor, new Vector2(0.5f, 0.5f), position, size, background,
                RuntimeSprites.Rounded);
            img.raycastTarget = true;
            AddTrim(img.transform, Gold);

            // soft top highlight
            var hl = CreateImage("Shine", img.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f),
                new Vector2(size.x - 24f, size.y * 0.42f), new Color(1f, 1f, 1f, 0.12f), RuntimeSprites.Rounded);
            hl.raycastTarget = false;

            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.93f, 0.8f);
            colors.pressedColor = new Color(0.8f, 0.72f, 0.62f);
            colors.disabledColor = new Color(0.55f, 0.5f, 0.48f, 0.7f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);
            img.gameObject.AddComponent<ButtonBounce>();

            var text = CreateText("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            text.font = HeadingFont;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.8f);
            shadow.effectDistance = new Vector2(2f, -3f);
            return button;
        }

        /// <summary>A strip of azulejo tiles (decoration). Height = tile size on screen.</summary>
        public static Image CreateTileStrip(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, float tileSize = 56f)
        {
            var img = CreateImage(name, parent, anchor, pivot, position, size, Color.white, RuntimeSprites.Azulejo);
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 96f / tileSize;
            return img;
        }

        /// <summary>A ribbon banner with notched ends.</summary>
        public static Image CreateRibbon(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size, Color color)
        {
            var img = CreateImage(name, parent, anchor, pivot, position, size, color, RuntimeSprites.Ribbon);
            img.type = Image.Type.Sliced;
            return img;
        }

        static readonly Color[] FlagColors =
        {
            new Color(0.84f, 0.16f, 0.10f), new Color(0.98f, 0.76f, 0.14f), new Color(0.12f, 0.33f, 0.66f),
            new Color(0.38f, 0.62f, 0.22f), new Color(0.95f, 0.45f, 0.62f), new Color(0.98f, 0.55f, 0.10f)
        };

        /// <summary>Papel picado bunting hanging across the top of a parent. Flags sway gently.</summary>
        public static RectTransform CreateBunting(string name, Transform parent, float y, float width, float flagWidth = 64f)
        {
            var root = CreateRect(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(width, flagWidth * 1.3f));
            CreateImage("String", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -3f),
                new Vector2(width, 3f), new Color(0.95f, 0.9f, 0.8f, 0.9f));
            int count = Mathf.Max(1, Mathf.FloorToInt(width / (flagWidth * 1.08f)));
            float step = width / count;
            for (int i = 0; i < count; i++)
            {
                var flag = CreateImage($"Flag{i}", root, new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(step * (i + 0.5f), -2f), new Vector2(flagWidth, flagWidth * 1.17f),
                    FlagColors[i % FlagColors.Length], RuntimeSprites.PapelPicado);
                var sway = flag.gameObject.AddComponent<UISway>();
                sway.phase = i * 0.7f;
            }
            return root;
        }
    }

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
