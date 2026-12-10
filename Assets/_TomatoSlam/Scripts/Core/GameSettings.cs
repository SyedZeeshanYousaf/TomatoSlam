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

        public static TouchControlsMode Next(TouchControlsMode m) => (TouchControlsMode)(((int)m + 1) % 3);

        public static Difficulty Next(Difficulty d) => (Difficulty)(((int)d + 1) % 4);

        public static string Name(Difficulty d) => d.ToString().ToUpperInvariant();

        public static string Describe(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy: return "A shallow tomato puddle (10 cm)";
                case Difficulty.Normal: return "Juice rises over your ankles (22 cm)";
                case Difficulty.Hard: return "Juice up your shins (34 cm)";
                default: return "Knee-deep tomato flood (44 cm)";
            }
        }
    }
}
