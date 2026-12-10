using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Phones and tablets: aim for a steady 60 FPS (Android defaults to 30 when nothing is set).
    /// Change TargetFps here if a device runs hot; 30 saves battery, 60 feels smooth.
    /// </summary>
    static class FrameRateSetup
    {
        const int TargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (!Application.isMobilePlatform) return;
            QualitySettings.vSyncCount = 0;          // targetFrameRate only works with vSync off
            Application.targetFrameRate = TargetFps;
        }
    }
}
