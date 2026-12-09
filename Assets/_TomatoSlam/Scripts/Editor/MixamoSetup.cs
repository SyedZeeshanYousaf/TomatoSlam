using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Finds the Mixamo rig + clips and builds the Animator Controller:
    /// Base layer: Locomotion (Idle/Run blend on Speed) and Out (fall, when the Out bool is set).
    /// Throw layer (upper body mask): Empty and Throw (speed driven by ThrowSpeed).
    /// </summary>
    public static class MixamoSetup
    {
        const string ControllerPath = "Assets/_TomatoSlam/Animations/Fighter.controller";
        const string MaskPath = "Assets/_TomatoSlam/Animations/UpperBody.mask";

        public class Assets
        {
            public AnimatorController Controller;
            public bool HasFall;
        }

        public static bool TryLoad(out Assets result)
        {
            result = null;

            string folder = MixamoImportSettings.Folder;
            EnsureHumanoidImport(folder);
            AnimationClip idle = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("idle")));
            AnimationClip run = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("run") && !n.Contains("back")));
            AnimationClip runBack = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("back") && !n.Contains("death") && !n.Contains("fall")));
            AnimationClip strafeLeft = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("strafe") && n.Contains("left")));
            AnimationClip strafeRight = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("strafe") && n.Contains("right")));
            AnimationClip hit = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("hit")));
            AnimationClip throwClip = LoadClip(FindFbx(folder, n => n.Contains("@") && n.Contains("throw")));
            AnimationClip fall = LoadClip(FindFbx(folder, n => n.Contains("@") && (n.Contains("death") || n.Contains("fall"))));

            if (idle == null || run == null || throwClip == null)
            {
                if (idle != null || run != null || throwClip != null)
                    Debug.LogWarning("[Tomato Slam] Mixamo animations missing (need @Idle, @Running, @Throw). Using the unanimated fighter.");
                return false;
            }
            if (fall == null)
                Debug.Log("[Tomato Slam] No fall animation found (e.g. Remy@Falling Back Death.fbx). Fighters will tip over in code instead.");

            result = new Assets
            {
                Controller = BuildController(new Clips
                {
                    Idle = idle, Run = run, RunBack = runBack, StrafeLeft = strafeLeft, StrafeRight = strafeRight,
                    Throw = throwClip, Fall = fall, Hit = hit
                }),
                HasFall = fall != null
            };
            return true;
        }

        /// <summary>Files imported before MixamoImportSettings compiled get re-imported with it.</summary>
        static void EnsureHumanoidImport(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter importer &&
                    importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        [MenuItem("Tomato Slam/Reimport Mixamo Files", priority = 40)]
        static void ReimportAll()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MixamoImportSettings.Folder }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log("[Tomato Slam] Mixamo files re-imported. Now run Tomato Slam > Build Everything.");
        }

        static string FindFbx(string folder, System.Func<string, bool> nameMatch)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            return AssetDatabase.FindAssets("t:Model", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault(p => nameMatch(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()));
        }

        static AnimationClip LoadClip(string fbxPath)
        {
            if (fbxPath == null) return null;
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        public const float RunSpeed = 4.6f;

        class Clips
        {
            public AnimationClip Idle, Run, RunBack, StrafeLeft, StrafeRight, Throw, Fall, Hit;
        }

        static AnimatorController BuildController(Clips c)
        {
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("LocoSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Out", AnimatorControllerParameterType.Bool);
            controller.AddParameter("ThrowSpeed", AnimatorControllerParameterType.Float);
            var parameters = controller.parameters;
            foreach (var p in parameters)
                if (p.name == "ThrowSpeed" || p.name == "LocoSpeed") p.defaultFloat = 1f;
            controller.parameters = parameters;

            // ---- Base layer: locomotion + fall
            var baseMachine = controller.layers[0].stateMachine;
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            bool directional = c.RunBack != null || c.StrafeLeft != null || c.StrafeRight != null;
            if (directional)
            {
                // Faces the camera and moves in any direction: blend on local velocity.
                tree.blendType = BlendTreeType.FreeformDirectional2D;
                tree.blendParameter = "MoveX";
                tree.blendParameterY = "MoveZ";
                tree.AddChild(c.Idle, Vector2.zero);
                tree.AddChild(c.Run, new Vector2(0f, RunSpeed));
                if (c.RunBack != null) tree.AddChild(c.RunBack, new Vector2(0f, -RunSpeed));
                if (c.StrafeLeft != null) tree.AddChild(c.StrafeLeft, new Vector2(-RunSpeed, 0f));
                if (c.StrafeRight != null) tree.AddChild(c.StrafeRight, new Vector2(RunSpeed, 0f));
            }
            else
            {
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                tree.AddChild(c.Idle, 0f);
                tree.AddChild(c.Run, RunSpeed);
            }
            locomotion.speedParameter = "LocoSpeed";
            locomotion.speedParameterActive = true;
            baseMachine.defaultState = locomotion;

            if (c.Fall != null)
            {
                var outState = baseMachine.AddState("Out");
                outState.motion = c.Fall;

                var toOut = baseMachine.AddAnyStateTransition(outState);
                toOut.AddCondition(AnimatorConditionMode.If, 0f, "Out");
                toOut.hasExitTime = false;
                toOut.duration = 0.12f;
                toOut.canTransitionToSelf = false;

                var backUp = outState.AddTransition(locomotion);
                backUp.AddCondition(AnimatorConditionMode.IfNot, 0f, "Out");
                backUp.hasExitTime = false;
                backUp.duration = 0.1f;
            }

            var mask = BuildUpperBodyMask();

            // ---- Layer 1: hit flinch (upper body)
            AddUpperBodyLayer(controller, "Hit", mask, c.Hit, null);

            // ---- Layer 2: throw (upper body, above the hit so a throw is never interrupted)
            AddUpperBodyLayer(controller, "Throw", mask, c.Throw, "ThrowSpeed");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void AddUpperBodyLayer(AnimatorController controller, string name, AvatarMask mask, AnimationClip clip, string speedParameter)
        {
            controller.AddLayer(name);
            var layers = controller.layers;
            int index = layers.Length - 1;
            layers[index].avatarMask = mask;
            layers[index].defaultWeight = 0f;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;

            var machine = controller.layers[index].stateMachine;
            var empty = machine.AddState("Empty");
            machine.defaultState = empty;
            if (clip == null) return;

            var state = machine.AddState(name);
            state.motion = clip;
            if (speedParameter != null)
            {
                state.speedParameter = speedParameter;
                state.speedParameterActive = true;
            }
        }

        static AvatarMask BuildUpperBodyMask()
        {
            if (File.Exists(MaskPath)) AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);

            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);

            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }

        /// <summary>Humanoid bone lookup, with a name fallback ("mixamorig:LeftArm" etc.) for edit mode.</summary>
        public static Transform FindBone(Animator animator, Transform root, HumanBodyBones bone)
        {
            Transform t = null;
            if (animator != null && animator.isHuman) t = animator.GetBoneTransform(bone);
            if (t != null) return t;

            string mixamoName = bone switch
            {
                HumanBodyBones.Hips => "Hips",
                HumanBodyBones.Spine => "Spine",
                HumanBodyBones.Chest => "Spine1",
                HumanBodyBones.Neck => "Neck",
                HumanBodyBones.Head => "Head",
                HumanBodyBones.LeftUpperArm => "LeftArm",
                HumanBodyBones.LeftLowerArm => "LeftForeArm",
                HumanBodyBones.LeftHand => "LeftHand",
                HumanBodyBones.RightUpperArm => "RightArm",
                HumanBodyBones.RightLowerArm => "RightForeArm",
                HumanBodyBones.RightHand => "RightHand",
                HumanBodyBones.LeftUpperLeg => "LeftUpLeg",
                HumanBodyBones.LeftLowerLeg => "LeftLeg",
                HumanBodyBones.LeftFoot => "LeftFoot",
                HumanBodyBones.LeftToes => "LeftToeBase",
                HumanBodyBones.RightUpperLeg => "RightUpLeg",
                HumanBodyBones.RightLowerLeg => "RightLeg",
                HumanBodyBones.RightFoot => "RightFoot",
                HumanBodyBones.RightToes => "RightToeBase",
                _ => null
            };
            if (mixamoName == null) return null;

            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                string n = child.name;
                int colon = n.LastIndexOf(':');
                if (colon >= 0) n = n.Substring(colon + 1);
                if (n == mixamoName) return child;
            }
            return null;
        }
    }
}
