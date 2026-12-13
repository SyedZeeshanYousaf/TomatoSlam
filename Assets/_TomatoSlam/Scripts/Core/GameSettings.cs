using UnityEngine;

namespace TomatoSlam
{
    public enum Difficulty { Easy, Normal, Hard, Extreme }

    /// <summary>On-screen joystick/buttons: Auto = only on phones, tablets and touch screens.</summary>
    public enum TouchControlsMode { Auto, On, Off }

    /// <summary>Player-chosen settings that survive between scenes and sessions.</summary>
    public static class GameSettings
    {
        const string DifficultyKey = "TomatoSlam.Difficulty";

        public static Difficulty Difficulty
        {
            get => (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)Difficulty.Normal), 0, 3);
            set
            {
                PlayerPrefs.SetInt(DifficultyKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        const string TouchKey = "TomatoSlam.TouchControls";

        public static TouchControlsMode TouchControls
        {
            get => (TouchControlsMode)Mathf.Clamp(PlayerPrefs.GetInt(TouchKey, (int)TouchControlsMode.Auto), 0, 2);
            set
            {
                PlayerPrefs.SetInt(TouchKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        // ---- Settings panel: Music / Sound / Vibration (all on by default)
        public static bool MusicOn { get => PlayerPrefs.GetInt("TomatoSlam.MusicOn", 1) == 1; set { PlayerPrefs.SetInt("TomatoSlam.MusicOn", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool SoundOn { get => PlayerPrefs.GetInt("TomatoSlam.SoundOn", 1) == 1; set { PlayerPrefs.SetInt("TomatoSlam.SoundOn", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool VibrateOn { get => PlayerPrefs.GetInt("TomatoSlam.VibrateOn", 1) == 1; set { PlayerPrefs.SetInt("TomatoSlam.VibrateOn", value ? 1 : 0); PlayerPrefs.Save(); } }

        public static TouchControlsMode Next(TouchControlsMode m) => (TouchControlsMode)(((int)m + 1) % 3);

        public static Difficulty Next(Difficulty d) => (Difficulty)(((int)d + 1) % 4);

        public static string Name(Difficulty d) => d.ToString().ToUpperInvariant();

        public static string Describe(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy: return "75% aim · shallow puddle (10 cm)";
                case Difficulty.Normal: return "60% aim · juice over ankles (22 cm)";
                case Difficulty.Hard: return "45% aim · juice up shins (34 cm)";
                default: return "30% aim · knee-deep flood (44 cm)";
            }
        }
    }
}
