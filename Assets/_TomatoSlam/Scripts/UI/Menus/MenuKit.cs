using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Builds the menu pieces (wooden boards, glossy icon buttons, wooden pills, text fields) as normal uGUI objects
    /// with the <see cref="MenuArt"/> sprites. Used once in edit mode to put the menus into their scenes; after that
    /// everything is ordinary objects you can move, resize and recolour. Button clicks are connected at runtime by
    /// object name, so keep the names.
    /// </summary>
    public static class MenuKit
    {
        public static readonly Color Green = new Color(0.45f, 0.86f, 0.20f);
        public static readonly Color Blue = new Color(0.22f, 0.58f, 1f);
        public static readonly Color Purple = new Color(0.66f, 0.40f, 1f);
        public static readonly Color Orange = new Color(1f, 0.66f, 0.14f);
        public static readonly Color Red = new Color(1f, 0.30f, 0.24f);
        public static readonly Color Gold = new Color(1f, 0.80f, 0.26f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.84f);
        public static readonly Color Brown = new Color(0.29f, 0.14f, 0.05f);
        public static readonly Color Sky = new Color(0.56f, 0.77f, 0.91f);

        public static Canvas MakeCanvas(string name, int order) => UIFactory.CreateCanvas(name, order);

        /// <summary>Removes the drop shadow from a heading but keeps its outline (Outline is a Shadow subclass).</summary>
        public static Text NoDropShadow(Text t)
        {
            foreach (var s in t.GetComponents<Shadow>())
                if (s.GetType() == typeof(Shadow)) Object.DestroyImmediate(s);
            return t;
        }

        static Image Img(string name, Transform parent, string sprite, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var img = UIFactory.CreateImage(name, parent, anchor, pivot, pos, size, color, MenuArt.Get(sprite));
            return img;
        }

        /// <summary>A wooden board with a soft shadow. Returns the board root (put the content inside it).</summary>
        public static RectTransform Board(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var root = UIFactory.CreateRect(name, parent, anchor, pivot, pos, size);
            var shadow = Img("Shadow", root, MenuArt.Shadow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f),
                size + new Vector2(70f, 70f), Color.white);
            shadow.raycastTarget = false;
            var wood = Img("Wood", root, MenuArt.WoodBoard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, Color.white);
            wood.raycastTarget = true; // clicks on the board don't fall through to the 3D scene
            return root;
        }

        /// <summary>A tinted wooden plank with a heading on it (e.g. "YOUR PLAYER").</summary>
        public static Image Plank(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
            Color color, string label, int fontSize)
        {
            var img = Img(name, parent, MenuArt.Plank, anchor, pivot, pos, size, color);
            var t = Heading("Label", img.transform, label, fontSize, Brown, TextAnchor.MiddleCenter, Vector2.zero, size);
            var outline = t.GetComponent<Outline>();
            if (outline != null) outline.effectColor = new Color(1f, 0.92f, 0.6f, 0.6f);
            NoDropShadow(t);
            return img;
        }

        /// <summary>Glossy candy button: icon on the left, label (and an optional second line) on the right.</summary>
        public static Button Gloss(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color,
            string icon, string label, string sub = null, int fontSize = 40)
        {
            var img = Img(name, parent, MenuArt.Gloss, anchor, new Vector2(0.5f, 0.5f), pos, size, color);
            img.raycastTarget = true;
            var button = MakeButton(img);

            float iconSize = Mathf.Min(size.y * 0.62f, 80f);
            float textShift = 0f;
            if (!string.IsNullOrEmpty(icon))
            {
                Img("Icon", img.transform, icon, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(size.y * 0.30f + iconSize * 0.5f, 3f), new Vector2(iconSize, iconSize), Color.white);
                textShift = iconSize * 0.45f;
            }

            bool two = !string.IsNullOrEmpty(sub);
            var t = ButtonText("Label", img.transform, label, fontSize, new Vector2(textShift, two ? size.y * 0.13f : 3f),
                new Vector2(size.x - iconSize - 30f, size.y * 0.5f));
            if (two)
                ButtonText("SubLabel", img.transform, sub, Mathf.RoundToInt(fontSize * 0.72f), new Vector2(textShift, -size.y * 0.2f),
                    new Vector2(size.x - iconSize - 30f, size.y * 0.35f));
            return button;
        }

        /// <summary>Dark wooden pill with an orange rim, icon + label (top bar buttons like BACK).</summary>
        public static Button Pill(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
            string icon, string label, int fontSize = 32)
        {
            var img = Img(name, parent, MenuArt.Pill, anchor, pivot, pos, size, Color.white);
            img.raycastTarget = true;
            var button = MakeButton(img);
            float iconSize = size.y * 0.66f;
            float left = size.y * 0.25f;
            if (!string.IsNullOrEmpty(icon))
                Img("Icon", img.transform, icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, 2f),
                    new Vector2(iconSize, iconSize), Color.white);
            float textLeft = left + iconSize + 10f;
            var t = UIFactory.CreateHeading("Label", img.transform, label, fontSize, Cream, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(textLeft, 2f), new Vector2(size.x - textLeft - left, size.y));
            return button;
        }

        /// <summary>Small square wooden button with an icon (the &lt; &gt; arrows).</summary>
        public static Button Square(string name, Transform parent, Vector2 anchor, Vector2 pos, float size, string icon)
        {
            var img = Img(name, parent, MenuArt.Square, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size), Color.white);
            img.raycastTarget = true;
            var button = MakeButton(img);
            Img("Icon", img.transform, icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f),
                new Vector2(size * 0.62f, size * 0.62f), Color.white);
            return button;
        }

        /// <summary>Cream text field with a placeholder.</summary>
        public static InputField Field(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
            string placeholder, int fontSize, int limit)
        {
            var bg = Img(name, parent, MenuArt.Field, anchor, new Vector2(0.5f, 0.5f), pos, size, Color.white);
            bg.raycastTarget = true;
            var inner = size - new Vector2(30f, 10f);
            var text = UIFactory.CreateText("Text", bg.transform, "", fontSize, Brown, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, inner);
            text.font = UIFactory.HeadingFont;
            text.supportRichText = false;
            var ph = UIFactory.CreateText("Placeholder", bg.transform, placeholder, Mathf.RoundToInt(fontSize * 0.8f),
                new Color(0.55f, 0.42f, 0.3f, 0.8f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, inner);
            var field = bg.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = limit;
            return field;
        }

        /// <summary>Cash badge: coin icon + "CASH: 9" (kept up to date by <see cref="MenuCashBadge"/>).</summary>
        public static RectTransform CashBadge(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos)
        {
            var size = new Vector2(330f, 88f);
            var img = Img("CashBadge", parent, MenuArt.Pill, anchor, pivot, pos, size, Color.white);
            Img("Coin", img.transform, MenuArt.IconCoin, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 2f),
                new Vector2(78f, 78f), Color.white);
            var t = UIFactory.CreateHeading("Value", img.transform, "CASH: 0", 34, Gold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 2f), new Vector2(220f, 70f));
            img.gameObject.AddComponent<MenuCashBadge>();
            return img.rectTransform;
        }

        public static Text Heading(string name, Transform parent, string text, int fontSize, Color color, TextAnchor align,
            Vector2 pos, Vector2 size, Vector2? anchor = null, Vector2? pivot = null)
        {
            var a = anchor ?? new Vector2(0.5f, 0.5f);
            return UIFactory.CreateHeading(name, parent, text, fontSize, color, align, a, pivot ?? new Vector2(0.5f, 0.5f), pos, size);
        }

        public static Text Body(string name, Transform parent, string text, int fontSize, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var t = UIFactory.CreateText(name, parent, text, fontSize, color, align, anchor, pivot, pos, size);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.15f, 0.06f, 0.02f, 0.85f);
            s.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Image Icon(string name, Transform parent, string icon, Vector2 anchor, Vector2 pos, float size)
            => Img(name, parent, icon, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size), Color.white);

        static Text ButtonText(string name, Transform parent, string label, int fontSize, Vector2 pos, Vector2 size)
        {
            var t = UIFactory.CreateText(name, parent, label, fontSize, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            t.font = UIFactory.HeadingFont;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.35f);
            o.effectDistance = new Vector2(2f, -2f);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.35f);
            s.effectDistance = new Vector2(0f, -4f);
            return t;
        }

        static Button MakeButton(Image img)
        {
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.97f, 0.9f);
            colors.pressedColor = new Color(0.82f, 0.78f, 0.72f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.75f);
            button.colors = colors;
            img.gameObject.AddComponent<ButtonBounce>();
            return button;
        }

        /// <summary>Finds a child anywhere below root by name.</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = Find(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        public static T Find<T>(Transform root, string name) where T : Component
        {
            var t = Find(root, name);
            return t != null ? t.GetComponent<T>() : null;
        }

        /// <summary>Connects a button by name (adds a click pop). Returns it (or null if it was deleted).</summary>
        public static Button Wire(Transform root, string name, UnityEngine.Events.UnityAction action)
        {
            var b = Find<Button>(root, name);
            if (b != null)
            {
                b.onClick.AddListener(UISfx.Pop);
                b.onClick.AddListener(action);
            }
            return b;
        }
    }

    /// <summary>Shows the wallet on a menu cash badge (child text named "Value").</summary>
    public class MenuCashBadge : MonoBehaviour
    {
        Text value;
        int shown = int.MinValue;

        void Awake() => value = MenuKit.Find<Text>(transform, "Value");

        void Update()
        {
            int w = CashSystem.Wallet;
            if (w == shown || value == null) return;
            shown = w;
            value.text = "CASH: " + w.ToString("N0");
        }
    }

    /// <summary>Slides/fades a UI element in when the scene starts (runtime only; the edit-mode position is the end position).</summary>
    public class UIIntro : MonoBehaviour
    {
        public Vector2 from = new Vector2(0f, -80f);
        public float delay;
        public float duration = 0.5f;

        RectTransform rt;
        CanvasGroup group;
        Vector2 target;
        float t;

        void Start()
        {
            rt = (RectTransform)transform;
            target = rt.anchoredPosition;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            Apply(0f);
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((t - delay) / duration);
            Apply(k);
            if (k >= 1f) enabled = false;
        }

        void Apply(float k)
        {
            // ease out back: overshoots a little, like a sign dropping into place
            const float c1 = 1.5f, c3 = c1 + 1f;
            float e = k <= 0f ? 0f : 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            rt.anchoredPosition = target + from * (1f - e);
            group.alpha = Mathf.Clamp01(k * 2.5f);
        }
    }
}
