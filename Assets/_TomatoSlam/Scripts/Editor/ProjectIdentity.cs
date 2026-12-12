using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Sets the app's package name to the one registered in Firebase (com.gamebuzzz.tomatoslam) when the project
    /// still has Unity's template default. Runs when scripts load; does nothing once the name is set.
    /// Firebase (google-services.json) only accepts this package name.
    /// </summary>
    [InitializeOnLoad]
    static class ProjectIdentity
    {
        public const string PackageName = "com.gamebuzzz.tomatoslam";

        static ProjectIdentity()
        {
            EditorApplication.delayCall += Apply;
        }

        static void Apply()
        {
            Set(NamedBuildTarget.Android);
            Set(NamedBuildTarget.iOS);
            Set(NamedBuildTarget.Standalone);
        }

        static void Set(NamedBuildTarget target)
        {
            string current = PlayerSettings.GetApplicationIdentifier(target);
            if (current == PackageName) return;
            if (!string.IsNullOrEmpty(current) && !current.Contains("unity.template") && !current.StartsWith("com.Unity")) return; // you chose your own
            PlayerSettings.SetApplicationIdentifier(target, PackageName);
            Debug.Log($"[Tomato Slam] Package name for {target.TargetName} set to {PackageName} (was {current}).");
            AssetDatabase.SaveAssets();
        }
    }
}
