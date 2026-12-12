using UnityEditor;
using UnityEditor.SceneManagement;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// In the Editor, pressing Play starts the scene that is open. A real build starts with the Loading scene,
    /// so Play always starts from the Loading screen too (then the main menu), whichever scene is open.
    /// Untick Tomato Slam > Play From Splash to play the open scene directly (e.g. jump straight into the Arena).
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromSplash
    {
        const string Pref = "TomatoSlam.PlayFromSplash";
        const string MenuPath = "Tomato Slam/Play From Splash";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(Pref, true);
            set => EditorPrefs.SetBool(Pref, value);
        }

        static PlayFromSplash()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                EditorSceneManager.playModeStartScene = Enabled
                    ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TomatoSlamBuilder.SplashScenePath)
                    : null;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = null;
            }
        }

        // (menu hidden) [MenuItem(MenuPath, priority = 40)]
        static void Toggle() => Enabled = !Enabled;

        // (menu hidden) [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
