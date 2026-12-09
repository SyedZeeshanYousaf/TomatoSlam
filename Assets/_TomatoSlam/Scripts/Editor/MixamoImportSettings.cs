using System.IO;
using UnityEditor;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Imports Mixamo files in Assets/_TomatoSlam/Animations with the right settings:
    /// Humanoid rig, no materials, loops for idle/run, root motion baked into the pose.
    /// The rig is the file without "@" (Remy.fbx); animations are "Remy@Throw.fbx" etc.
    /// </summary>
    public class MixamoImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/_TomatoSlam/Animations";

        bool InFolder => assetPath.StartsWith(Folder + "/");
        bool IsAnimationFile => Path.GetFileName(assetPath).Contains("@");

        void OnPreprocessModel()
        {
            if (!InFolder) return;
            var importer = (ModelImporter)assetImporter;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = IsAnimationFile;
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!InFolder || !IsAnimationFile) return;
            var importer = (ModelImporter)assetImporter;

            string lower = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool loop = lower.Contains("idle") || lower.Contains("run") || lower.Contains("strafe");

            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
    }
}
