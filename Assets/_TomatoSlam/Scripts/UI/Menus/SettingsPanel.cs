using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// OPTIONS panel of the lobby: Music, Sound, Vibration (buzz when a tomato hits you) and Difficulty.
    /// Saved in the scene as normal objects; only the button actions are hooked up at runtime.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [SerializeField] Button openButton;
        [SerializeField] GameObject panel;
        [SerializeField] Slider musicSlider, soundSlider, vibrationSlider;
        [SerializeField] Text musicValue, soundValue, vibrationValue;
        [SerializeField] Button doneButton;

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            Hook(openButton, () => Show(true));
            Hook(doneButton, () => Show(false));
            Hook(musicSlider, musicValue, v => GameSettings.MusicVolume = v, null);              // the music itself follows the slider
            Hook(soundSlider, soundValue, v => GameSettings.SoundVolume = v, UISfx.Pop);          // let go: hear how loud it is
            Hook(vibrationSlider, vibrationValue, v => GameSettings.VibrationStrength = v, () => Haptics.Buzz());   // let go: feel it
            Refresh();
        }

        static void Hook(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b == null) return;
            b.onClick.AddListener(a);
            b.onClick.AddListener(UISfx.Pop);
        }

        static void Hook(Slider s, Text value, System.Action<float> set, System.Action onRelease)
        {
            if (s == null) return;
            s.onValueChanged.AddListener(v =>
            {
                set(v / 100f);
                ShowValue(value, v);
            });
            if (onRelease == null) return;
            var trigger = s.GetComponent<EventTrigger>();
            if (trigger == null) trigger = s.gameObject.AddComponent<EventTrigger>();
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onRelease());
            trigger.triggers.Add(up);
        }

        public void Show(bool on)
        {
            if (panel == null) return;
            panel.SetActive(on);
            if (on) Refresh();
            else PlayerPrefs.Save();
        }

        void OnDisable() => PlayerPrefs.Save();

        void Refresh()
        {
            Set(musicSlider, musicValue, GameSettings.MusicVolume);
            Set(soundSlider, soundValue, GameSettings.SoundVolume);
            Set(vibrationSlider, vibrationValue, GameSettings.VibrationStrength);
        }

        static void Set(Slider s, Text value, float level)
        {
            if (s != null) s.SetValueWithoutNotify(Mathf.Round(level * 100f));
            ShowValue(value, Mathf.Round(level * 100f));
        }

        static void ShowValue(Text t, float percent) { if (t != null) t.text = Mathf.RoundToInt(percent) + "%"; }

        /// <summary>Builds the hidden OPTIONS panel (music, sound, vibration, difficulty) in this canvas. Difficulty is run by LobbyMenu.</summary>
        public static SettingsPanel Build(Transform canvas, Button open)
        {
            var old = canvas.Find("Settings");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var holder = UIFactory.Stretch("Settings", canvas);
            holder.SetAsLastSibling();
            var sp = holder.gameObject.AddComponent<SettingsPanel>();
            sp.openButton = open;

            var dim = Dim("SettingsPanel", holder);
            sp.panel = dim;

            var board = MenuKit.Board("SettingsBoard", dim.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 780f));
            MenuKit.Heading("Title", board, "OPTIONS", 64, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, 310f), new Vector2(600f, 90f));

            sp.musicSlider = Row(board, "MUSIC", 200f, out sp.musicValue);
            sp.soundSlider = Row(board, "SOUND", 90f, out sp.soundValue);
            sp.vibrationSlider = Row(board, "VIBRATION", -20f, out sp.vibrationValue);

            var diff = MenuKit.Gloss("DifficultyButton", board, new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(620f, 96f), MenuKit.Orange,
                null, "DIFFICULTY: NORMAL", null, 34);
            MenuKit.Square("DifficultyPrev", diff.transform, new Vector2(0f, 0.5f), new Vector2(50f, 3f), 66f, MenuArt.IconLeft);
            MenuKit.Square("DifficultyNext", diff.transform, new Vector2(1f, 0.5f), new Vector2(-50f, 3f), 66f, MenuArt.IconRight);
            var diffLabel = MenuKit.Find<RectTransform>(diff.transform, "Label");
            diffLabel.sizeDelta = new Vector2(440f, 60f);

            sp.doneButton = MenuKit.Gloss("DoneButton", board, new Vector2(0.5f, 0.5f), new Vector2(0f, -304f), new Vector2(360f, 92f),
                MenuKit.Green, null, "DONE", null, 42);

            dim.SetActive(false);
            return sp;
        }

        /// <summary>One line: name, slider (0-100) and the percentage.</summary>
        static Slider Row(Transform board, string label, float y, out Text value)
        {
            var mid = new Vector2(0.5f, 0.5f);
            MenuKit.Heading(label + "Label", board, label, 42, MenuKit.Cream, TextAnchor.MiddleLeft, new Vector2(-240f, y), new Vector2(270f, 70f));
            value = MenuKit.Heading(label + "Value", board, "100%", 36, MenuKit.Gold, TextAnchor.MiddleRight, new Vector2(320f, y), new Vector2(120f, 60f));

            // the whole 84-high strip can be grabbed, not only the thin bar
            var grab = UIFactory.CreateImage(label + "Slider", board, mid, mid, new Vector2(75f, y), new Vector2(340f, 84f), new Color(0f, 0f, 0f, 0f));
            grab.raycastTarget = true;
            var slider = grab.gameObject.AddComponent<Slider>();

            Bar("Track", grab.transform, new Color(0.20f, 0.09f, 0.03f), 30f);
            var area = UIFactory.CreateRect("FillArea", grab.transform, mid, mid, Vector2.zero, Vector2.zero);
            area.anchorMin = new Vector2(0f, 0.5f); area.anchorMax = new Vector2(1f, 0.5f); area.sizeDelta = new Vector2(-8f, 22f);
            var fill = UIFactory.CreateImage("Fill", area, mid, mid, Vector2.zero, Vector2.zero, MenuKit.Green, RuntimeSprites.Rounded);
            fill.raycastTarget = false;
            var fr = fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.sizeDelta = Vector2.zero;

            var slide = UIFactory.CreateRect("HandleArea", grab.transform, mid, mid, Vector2.zero, Vector2.zero);
            slide.anchorMin = Vector2.zero; slide.anchorMax = Vector2.one; slide.sizeDelta = new Vector2(-44f, 0f);
            var knob = UIFactory.CreateImage("Knob", slide, mid, mid, Vector2.zero, new Vector2(60f, 60f), new Color(0.29f, 0.14f, 0.05f), RuntimeSprites.Circle);
            knob.raycastTarget = false;
            var face = UIFactory.CreateImage("Face", knob.transform, mid, mid, Vector2.zero, new Vector2(48f, 48f), MenuKit.Cream, RuntimeSprites.Circle);
            face.raycastTarget = false;

            slider.fillRect = fr;
            slider.handleRect = knob.rectTransform;
            slider.targetGraphic = face;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 100f; slider.wholeNumbers = true;
            slider.value = 100f;
            knob.rectTransform.sizeDelta = new Vector2(60f, -24f);   // the slider stretches the knob over the 84-high strip: 60 high
            return slider;
        }

        static void Bar(string name, Transform parent, Color color, float height)
        {
            var mid = new Vector2(0.5f, 0.5f);
            var img = UIFactory.CreateImage(name, parent, mid, mid, Vector2.zero, Vector2.zero, color, RuntimeSprites.Rounded);
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = new Vector2(0f, 0.5f); r.anchorMax = new Vector2(1f, 0.5f); r.sizeDelta = new Vector2(0f, height);
        }

        /// <summary>Full-screen dark layer behind a panel (blocks clicks on the menu).</summary>
        public static GameObject Dim(string name, Transform parent)
        {
            var dim = UIFactory.CreateImage(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            var r = dim.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero;
            dim.raycastTarget = true;
            return dim.gameObject;
        }
    }
}
