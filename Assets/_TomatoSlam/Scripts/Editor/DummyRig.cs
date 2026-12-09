using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Builds a humanoid skeleton with the proportions of the original blocky dummy
    /// (1.95 m tall, short chunky limbs) and a Humanoid Avatar for it, so Mixamo animations
    /// retarget onto the dummy without changing its size or shape.
    /// Built in T-pose facing +Z, which is what Unity's avatar setup expects.
    /// </summary>
    public static class DummyRig
    {
        const string AvatarPath = "Assets/_TomatoSlam/Animations/DummyAvatar.asset";

        // Bone positions in fighter space (metres). Matches the old placeholder body.
        public static readonly Vector3 Hips = new Vector3(0f, 0.86f, 0f);
        public static readonly Vector3 Spine = new Vector3(0f, 1.0f, 0f);
        public static readonly Vector3 Chest = new Vector3(0f, 1.25f, 0f);
        public static readonly Vector3 Neck = new Vector3(0f, 1.56f, 0f);
        public static readonly Vector3 Head = new Vector3(0f, 1.65f, 0f);

        public static Vector3 Shoulder(float side) => new Vector3(0.08f * side, 1.48f, 0f);
        public static Vector3 UpperArm(float side) => new Vector3(0.28f * side, 1.48f, 0f);
        public static Vector3 LowerArm(float side) => new Vector3(0.58f * side, 1.48f, 0f);
        public static Vector3 Hand(float side) => new Vector3(0.84f * side, 1.48f, 0f);
        public static Vector3 UpperLeg(float side) => new Vector3(0.11f * side, 0.84f, 0f);
        public static Vector3 LowerLeg(float side) => new Vector3(0.11f * side, 0.46f, 0f);
        public static Vector3 Foot(float side) => new Vector3(0.11f * side, 0.09f, 0f);
        public static Vector3 Toes(float side) => new Vector3(0.11f * side, 0.03f, 0.14f);

        public class Result
        {
            public Transform Root;
            public Animator Animator;
            public readonly Dictionary<HumanBodyBones, Transform> Bones = new Dictionary<HumanBodyBones, Transform>();
            public Transform this[HumanBodyBones b] => Bones.TryGetValue(b, out var t) ? t : null;
        }

        /// <summary>Creates the skeleton under <paramref name="parent"/> and returns it with a working Animator.</summary>
        public static Result Build(Transform parent, RuntimeAnimatorController controller)
        {
            var r = new Result();
            var root = new GameObject("Visual").transform;
            root.SetParent(parent, false);
            r.Root = root;

            Transform Bone(HumanBodyBones id, Transform boneParent, Vector3 worldPos)
            {
                var t = new GameObject(id.ToString()).transform;
                t.SetParent(boneParent, false);
                t.position = parent.TransformPoint(worldPos);
                r.Bones[id] = t;
                return t;
            }

            var hips = Bone(HumanBodyBones.Hips, root, Hips);
            var spine = Bone(HumanBodyBones.Spine, hips, Spine);
            var chest = Bone(HumanBodyBones.Chest, spine, Chest);
            var neck = Bone(HumanBodyBones.Neck, chest, Neck);
            Bone(HumanBodyBones.Head, neck, Head);

            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                float side = left ? -1f : 1f;
                var shoulder = Bone(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder, chest, Shoulder(side));
                var upperArm = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, shoulder, UpperArm(side));
                var lowerArm = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, upperArm, LowerArm(side));
                Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, lowerArm, Hand(side));

                var upperLeg = Bone(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, hips, UpperLeg(side));
                var lowerLeg = Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, upperLeg, LowerLeg(side));
                var foot = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, lowerLeg, Foot(side));
                Bone(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes, foot, Toes(side));
            }

            var avatar = BuildAvatar(root.gameObject, r);
            var animator = root.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            r.Animator = animator;
            return r;
        }

        static Avatar BuildAvatar(GameObject root, Result r)
        {
            var human = new List<HumanBone>();
            foreach (var pair in r.Bones)
            {
                var hb = new HumanBone
                {
                    boneName = pair.Value.name,
                    humanName = HumanTrait.BoneName[(int)pair.Key]
                };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }

            var skeleton = new List<SkeletonBone>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            var description = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };

            var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            avatar.name = "DummyAvatar";
            if (!avatar.isValid || !avatar.isHuman)
                Debug.LogError("[Tomato Slam] Could not build the dummy Humanoid avatar.");

            if (AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath) != null) AssetDatabase.DeleteAsset(AvatarPath);
            AssetDatabase.CreateAsset(avatar, AvatarPath);
            return avatar;
        }
    }
}
