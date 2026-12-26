using UnityEngine;

namespace TomatoSlam
{
    public enum Difficulty { Easy, Normal, Hard, Extreme }

    /// <summary>On-screen joystick/buttons: Auto = only on phones and tablets.</summary>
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

        const string TeamKey = "TomatoSlam.PlayerTeam";

        /// <summary>The team the player picked before the match (the bots get the other one).</summary>
        public static Team PlayerTeam
        {
            get => (Team)Mathf.Clamp(PlayerPrefs.GetInt(TeamKey, (int)Team.Blue), 0, 1);
            set
            {
                PlayerPrefs.SetInt(TeamKey, (int)value);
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

        // ---- Options sliders: Music / Sound / Vibration, 0 = off .. 1 = full (all full by default)
        static readonly float[] levels = { -1f, -1f, -1f };   // read once, then kept in memory (music asks every frame)
        static readonly string[] LevelKeys = { "TomatoSlam.MusicVolume", "TomatoSlam.SoundVolume", "TomatoSlam.VibrationStrength" };
        static readonly string[] OldSwitches = { "TomatoSlam.MusicOn", "TomatoSlam.SoundOn", "TomatoSlam.VibrateOn" };   // the ON/OFF buttons before the sliders

        static float Level(int i)
        {
            if (levels[i] < 0f) levels[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(LevelKeys[i], PlayerPrefs.GetInt(OldSwitches[i], 1)));
            return levels[i];
        }

        static void SetLevel(int i, float value)
        {
            levels[i] = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(LevelKeys[i], levels[i]);   // written to disk when the Options panel closes
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetLevels() { for (int i = 0; i < levels.Length; i++) levels[i] = -1f; }

        public static float MusicVolume { get => Level(0); set => SetLevel(0, value); }
        public static float SoundVolume { get => Level(1); set => SetLevel(1, value); }
        public static float VibrationStrength { get => Level(2); set => SetLevel(2, value); }
        public static bool SoundOn => SoundVolume > 0.001f;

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
