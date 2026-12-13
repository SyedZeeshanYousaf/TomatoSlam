using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Gear button + SETTINGS panel: Music, Sound and Vibration (buzz when a tomato hits you) on/off.
    /// Saved in the scene by PhoneBridge "settings-panel" (or the context menu); only the button actions are hooked up at runtime.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [SerializeField] Button openButton;
        [SerializeField] GameObject panel;
        [SerializeField] Button musicButton, soundButton, vibrateButton, doneButton;

        static readonly Color OnColor = MenuKit.Green, OffColor = new Color(0.55f, 0.5f, 0.48f);

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            Hook(openButton, () => Show(true));
            Hook(doneButton, () => Show(false));
            Hook(musicButton, () => { GameSettings.MusicOn = !GameSettings.MusicOn; Refresh(); });
            Hook(soundButton, () => { GameSettings.SoundOn = !GameSettings.SoundOn; Refresh(); });
            Hook(vibrateButton, () => { GameSettings.VibrateOn = !GameSettings.VibrateOn; Refresh(); if (GameSettings.VibrateOn) Haptics.Buzz(); });
            Refresh();
        }

        static void Hook(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b == null) return;
            b.onClick.AddListener(a);
            b.onClick.AddListener(UISfx.Pop);   // (silent when sound is off)
        }

        public void Show(bool on)
        {
            if (panel == null) return;
            panel.SetActive(on);
            if (on) Refresh();
        }

        void Refresh()
        {
            Set(musicButton, GameSettings.MusicOn);
            Set(soundButton, GameSettings.SoundOn);
            Set(vibrateButton, GameSettings.VibrateOn);
        }

        static void Set(Button b, bool on)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null) img.color = on ? OnColor : OffColor;
            var label = MenuKit.Find<Text>(b.transform, "Label");
            if (label != null) label.text = on ? "ON" : "OFF";
        }

#if UNITY_EDITOR
        /// <summary>Builds the gear button (top right, under the account button) and the hidden panel in this canvas.</summary>
        public static SettingsPanel BuildInEditor(Transform canvas, Vector2 gearPos)
        {
            var old = canvas.Find("Settings");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var holder = UIFactory.Stretch("Settings", canvas);
            holder.SetAsLastSibling();
            var sp = holder.gameObject.AddComponent<SettingsPanel>();

            sp.openButton = MenuKit.Square("SettingsButton", holder, new Vector2(1f, 1f), gearPos, 84f, MenuArt.IconGear);

            var dim = UIFactory.CreateImage("SettingsPanel", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            var dr = dim.rectTransform; dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.sizeDelta = Vector2.zero;
            dim.raycastTarget = true;   // blocks clicks behind the panel
            sp.panel = dim.gameObject;

            var board = MenuKit.Board("SettingsBoard", dim.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 620f));
            MenuKit.Heading("Title", board, "SETTINGS", 64, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, 232f), new Vector2(600f, 90f));

            string[] names = { "MUSIC", "SOUND", "VIBRATION" };
            var buttons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 110f - i * 120f;
                MenuKit.Heading(names[i] + "Label", board, names[i], 44, MenuKit.Cream, TextAnchor.MiddleLeft, new Vector2(-120f, y), new Vector2(340f, 70f));
                buttons[i] = MenuKit.Gloss(names[i].Substring(0, 1) + names[i].Substring(1).ToLowerInvariant() + "Toggle", board,
                    new Vector2(0.5f, 0.5f), new Vector2(190f, y), new Vector2(220f, 92f), OnColor, null, "ON", null, 40);
            }
            sp.musicButton = buttons[0]; sp.soundButton = buttons[1]; sp.vibrateButton = buttons[2];
            MenuKit.Body("VibrationHint", board, "buzz when a tomato hits you", 22, MenuKit.Gold, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120f, -165f), new Vector2(340f, 30f));
            sp.doneButton = MenuKit.Gloss("DoneButton", board, new Vector2(0.5f, 0.5f), new Vector2(0f, -240f), new Vector2(360f, 92f),
                MenuKit.Orange, null, "DONE", null, 42);

            dim.gameObject.SetActive(false);
            return sp;
        }
#endif
    }
}
