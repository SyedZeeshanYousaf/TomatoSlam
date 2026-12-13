using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Keeps the 1920x1080 UI from overlapping on any screen shape.
    /// Phones (16:9 and wider, e.g. 20:9): the canvases match HEIGHT, so the full 1080 units of height always fit
    /// and wider screens just get extra room at the sides (this is what the scenes are saved with).
    /// Narrower screens (tablets, 4:3, 16:10): they match WIDTH instead, so nothing is cut off at the sides.
    /// Only changes the CanvasScaler setting; it creates nothing.
    /// </summary>
    public static class CanvasFit
    {
        const float DesignAspect = 1920f / 1080f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += (scene, mode) => ApplyAll();
            ApplyAll();
        }

        /// <summary>Applies the rule to every canvas currently loaded (including switched-off ones).</summary>
        public static void ApplyAll()
        {
            foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Apply(scaler);
        }

        public static void Apply(CanvasScaler scaler)
        {
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return;
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : DesignAspect;
            scaler.matchWidthOrHeight = aspect >= DesignAspect - 0.01f ? 1f : 0f;
        }
    }
}
