using UnityEditor;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Launch splash + loading-screen art setup.
    /// - Unity's built-in splash (before the first scene): the Tomato Slam artwork, softly blurred, behind the
    ///   Unity logo (the logo is required on the free plan, so the title stays readable in our own loading screen).
    /// - Android static splash image (while the engine starts): the full Tomato Slam artwork.
    /// - Imports the loading-screen pieces in Resources/Splash as sprites (the bar fill is 9-sliced).
    /// Runs automatically when scripts load, from Build Everything, and from Tomato Slam > Apply Splash Screen.
    /// </summary>
    [InitializeOnLoad]
    public static class SplashSetup
    {
        const string ArtPath = "Assets/_TomatoSlam/Art/Splash/TomatoSlam_Splash.png";
        const string LoadingDir = "Assets/_TomatoSlam/Resources/Splash";
        static readonly string[] LoadingSprites =
        {
            "TomatoSlam_LoadingBackground", "LoadingBarFrame", "LoadingBarFill", "LoadingTomato", "LoadingSparks"
        };

        static SplashSetup() => EditorApplication.delayCall += ApplyIfNeeded;

        static void ApplyIfNeeded()
        {
            if (AssetImporter.GetAtPath(ArtPath) == null) return; // art not imported yet
            ImportLoadingSprites();
            var bg = PlayerSettings.SplashScreen.background;
            if (bg == null || AssetDatabase.GetAssetPath(bg) != ArtPath) Apply();
        }

        // (menu hidden) [MenuItem("Tomato Slam/Apply Splash Screen", priority = 25)]
        public static void Apply()
        {
            var art = ImportAsSprite(ArtPath, Vector4.zero, 2048);
            ImportLoadingSprites();
            if (art == null)
            {
                Debug.LogWarning($"[Tomato Slam] Splash art not found at {ArtPath}.");
                return;
            }

            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true; // required on Unity Personal
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            PlayerSettings.SplashScreen.logos = new PlayerSettings.SplashScreenLogo[0];
            PlayerSettings.SplashScreen.background = art;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.98f, 0.72f, 0.38f);
            PlayerSettings.SplashScreen.blurBackgroundImage = true;
            PlayerSettings.SplashScreen.overlayOpacity = 0f; // Unity raises this to its minimum on the free plan

            // Android: the full artwork while the engine starts.
            var playerSettings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            if (playerSettings != null)
            {
                var so = new SerializedObject(playerSettings);
                var prop = so.FindProperty("androidSplashScreen");
                if (prop != null)
                {
                    prop.objectReferenceValue = art.texture;
                    so.ApplyModifiedProperties();
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Tomato Slam] Splash set: Tomato Slam artwork for the launch splash, the Android start image and the loading screen.");
        }

        static void ImportLoadingSprites()
        {
            foreach (var name in LoadingSprites)
            {
                Vector4 border = name == "LoadingBarFill" ? new Vector4(36f, 0f, 36f, 0f) : Vector4.zero;
                ImportAsSprite($"{LoadingDir}/{name}.png", border, name == "TomatoSlam_LoadingBackground" ? 2048 : 1024);
            }
        }

        static Sprite ImportAsSprite(string path, Vector4 border, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            bool changed = importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled
                           || importer.spriteBorder != border || importer.maxTextureSize != maxSize;
            if (changed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.spriteBorder = border;
                importer.maxTextureSize = maxSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
