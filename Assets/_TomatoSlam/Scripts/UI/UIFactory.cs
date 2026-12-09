using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Small helpers to build uGUI screens from code.</summary>
    public static class UIFactory
    {
        public static readonly Color PanelColor = new Color(0.106f, 0.078f, 0.063f, 0.82f);
        public static readonly Color Cream = new Color(0.95f, 0.85f, 0.71f);
        public static readonly Color TomatoRed = new Color(0.84f, 0.18f, 0.12f);
        public static readonly Color DarkButton = new Color(0.22f, 0.18f, 0.16f, 0.95f);

        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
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

        public static Image CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            return CreateImage(name, parent, anchor, pivot, position, size, PanelColor, RuntimeSprites.Rounded);
        }

        public static Text CreateText(string name, Transform parent, string text, int fontSize, Color color,
            TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, bool outline = false)
        {
            var rt = CreateRect(name, parent, anchor, pivot, position, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.3f, 0.05f, 0.03f, 0.95f);
                o.effectDistance = new Vector2(3f, -3f);
            }
            return t;
        }

        public static Button CreateButton(string name, Transform parent, string label, Vector2 anchor,
            Vector2 position, Vector2 size, Color background, UnityAction onClick, int fontSize = 34)
        {
            var img = CreateImage(name, parent, anchor, new Vector2(0.5f, 0.5f), position, size, background,
                RuntimeSprites.Rounded);
            img.raycastTarget = true;

            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.92f, 0.85f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            CreateText("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return button;
        }
    }
}
