using UnityEditor;
using UnityEditor.SceneManagement;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// In the Editor, pressing Play starts the scene that is open. A real build starts with the Loading scene,
    /// so Play starts from the Loading screen too (then the main menu), except for the scenes in StandaloneScenes (the Shop),
    /// which play directly.
    /// Untick Tomato Slam > Play From Splash to play the open scene directly (e.g. jump straight into the Arena).
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromSplash
    {
        const string Pref = "TomatoSlam.PlayFromSplash";
        const string MenuPath = "Tomato Slam/Play From Splash";

        /// <summary>Scenes that start themselves when you press Play with them open.</summary>
        static readonly string[] StandaloneScenes =
        {
            "Assets/_TomatoSlam/Scenes/Shop.unity",
            "Assets/_TomatoSlam/Scenes/CharacterCustomization.unity"
        };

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
                // scenes that work on their own play directly (the Shop); everything else starts from the Loading screen
                string open = EditorSceneManager.GetActiveScene().path;
                bool standalone = System.Array.IndexOf(StandaloneScenes, open) >= 0;
                EditorSceneManager.playModeStartScene = Enabled && !standalone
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
