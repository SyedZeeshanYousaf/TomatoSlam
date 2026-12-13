using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Short phone vibration (Settings > Vibration). Does nothing in the Editor / on PC or when switched off.</summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static bool looked;
#endif

        /// <summary>A quick buzz, e.g. when a tomato hits you.</summary>
        public static void Buzz(long milliseconds = 70)
        {
            if (!GameSettings.VibrateOn) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!looked)
                {
                    looked = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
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
