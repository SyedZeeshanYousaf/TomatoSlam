using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Short phone vibration (Options > Vibration slider: weaker = shorter and softer). Does nothing in the Editor, on PC or at 0%.</summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool looked;
        static bool canSetStrength;   // Android 8+ and a motor with strength levels
#endif

        /// <summary>A quick buzz, e.g. when a tomato hits you.</summary>
        public static void Buzz(long milliseconds = 70)
        {
            float strength = GameSettings.VibrationStrength;
            if (strength <= 0.001f) return;
            milliseconds = (long)Mathf.Max(12f, milliseconds * Mathf.Lerp(0.3f, 1f, strength));   // shorter too, for phones without strength levels
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!looked)
                {
                    looked = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        canSetStrength = vibrator != null && version.GetStatic<int>("SDK_INT") >= 26 && vibrator.Call<bool>("hasAmplitudeControl");
                }
                if (canSetStrength)
                {
                    using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, Mathf.Clamp(Mathf.RoundToInt(strength * 255f), 1, 255)))
                        vibrator.Call("vibrate", effect);
                    return;
                }
                if (vibrator != null) { vibrator.Call("vibrate", milliseconds); return; }
            }
            catch (System.Exception) { }
            Handheld.Vibrate();   // fallback (also makes Unity add the VIBRATE permission)
#elif UNITY_IOS && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
