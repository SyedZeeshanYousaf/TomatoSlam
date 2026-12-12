using Unity.Cinemachine;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The shop camera made with Cinemachine. The cameras live in the scene under "Shop Cameras" (one CinemachineCamera
    /// per shot), made once with the Shop component's "Build Shop Cameras + Bag (Edit Mode)" and then edited by hand:
    ///   CM Wide, CM BoyFace, CM UncleFace, CM OverShoulder = placed where you want them;
    ///   CM WalkIn, CM Exit = Follow + Rotation Composer on the boy (tune offset / damping in the Inspector).
    /// Changing shot raises that camera's priority and the CinemachineBrain cuts or blends (Ease In Out).
    /// If the scene has no "Shop Cameras", the cameras are made at runtime as a fallback.
    /// This whole assembly is only compiled when the Cinemachine package is installed.
    /// </summary>
    public class CinemachineShopIntro : IShopCamera
    {
        public const string RootName = "Shop Cameras";
        const int Count = 6;

        readonly CinemachineCamera[] cams = new CinemachineCamera[Count];
        readonly bool[] authored = new bool[Count];
        CinemachineBrain brain;
        int topPriority = 10;
        int live = -1;

        public static string NameOf(ShopShot shot) => "CM " + shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => ShopCameraFactory.Create = () => new CinemachineShopIntro();

        public void Init(Camera camera)
        {
            brain = camera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = camera.gameObject.AddComponent<CinemachineBrain>();
            brain.enabled = true;

            var rootGo = GameObject.Find(RootName);
            Transform runtimeRoot = null;
            for (int i = 0; i < Count; i++)
            {
                var t = rootGo != null ? rootGo.transform.Find(NameOf((ShopShot)i)) : null;
                var cm = t != null ? t.GetComponent<CinemachineCamera>() : null;
                if (cm != null)
                {
                    authored[i] = true;
                }
                else
                {
                    // fallback: no camera in the scene for this shot
                    if (runtimeRoot == null) runtimeRoot = new GameObject("Shop Cameras (runtime)").transform;
                    var go = new GameObject(NameOf((ShopShot)i));
                    go.transform.SetParent(runtimeRoot, false);
                    go.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                    cm = go.AddComponent<CinemachineCamera>();
                    var lens = cm.Lens;
                    lens.FieldOfView = camera.fieldOfView;
                    lens.NearClipPlane = camera.nearClipPlane;
                    lens.FarClipPlane = camera.farClipPlane;
                    cm.Lens = lens;
                }
                cm.Priority = 0;
                cams[i] = cm;
            }
        }

        public bool TryGetAuthored(ShopShot shot, out Vector3 position, out Quaternion rotation)
        {
            int i = (int)shot;
            if (authored[i])
            {
                position = cams[i].transform.position;
                rotation = cams[i].transform.rotation;
                return true;
            }
            position = default(Vector3);
            rotation = Quaternion.identity;
            return false;
        }

        public void SetPose(ShopShot shot, Vector3 position, Quaternion rotation, float fov)
        {
            var cm = cams[(int)shot];
            cm.transform.SetPositionAndRotation(position, rotation);
            if (fov <= 0f) return; // keep the lens set in the Inspector
            var lens = cm.Lens;
            if (!Mathf.Approximately(lens.FieldOfView, fov))
            {
                lens.FieldOfView = fov;
                cm.Lens = lens;
            }
        }

        public void Show(ShopShot shot, float blend)
        {
            int i = (int)shot;
            if (i == live) return;
            live = i;
            brain.DefaultBlend = blend <= 0f
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blend);
            cams[i].PreviousStateIsValid = false; // start from its real position, no damping swoop
            cams[i].Priority = ++topPriority;
        }

        public void Tick(float deltaTime) { }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterBake() => ShopCameraFactory.Bake = Bake;

        /// <summary>Edit mode: creates "Shop Cameras" with one CinemachineCamera per shot and a brain on the main camera.</summary>
        static void Bake(ShopCameraBake b)
        {
            var old = GameObject.Find(RootName);
            if (old != null) UnityEditor.Undo.DestroyObjectImmediate(old);

            var root = new GameObject(RootName).transform;
            UnityEditor.Undo.RegisterCreatedObjectUndo(root.gameObject, "Shop Cameras");

            var brain = b.Camera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = UnityEditor.Undo.AddComponent<CinemachineBrain>(b.Camera.gameObject);
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.45f);

            for (int i = 0; i < Count; i++)
            {
                var shot = (ShopShot)i;
                var go = new GameObject(NameOf(shot));
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(b.Positions[i], b.Rotations[i]);
                var cm = go.AddComponent<CinemachineCamera>();
                cm.Priority = shot == ShopShot.Wide ? 1 : 0; // the wide shot shows in the Game view while editing
                var lens = cm.Lens;
                lens.FieldOfView = b.Fovs[i];
                lens.NearClipPlane = b.Camera.nearClipPlane;
                lens.FarClipPlane = b.Camera.farClipPlane;
                cm.Lens = lens;

                if (shot == ShopShot.WalkIn || shot == ShopShot.Exit)
                {
                    cm.Follow = b.Boy;
                    cm.LookAt = b.BoyHead;
                    var follow = go.AddComponent<CinemachineFollow>();
                    // offsets are in the boy's space: +Z = in front of him, -Z = behind him
                    follow.FollowOffset = shot == ShopShot.WalkIn
                        ? new Vector3(-0.35f, b.HeadHeight - 0.3f, 2.4f)
                        : new Vector3(0.3f, 2.4f, -2.1f);
                    follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
                    follow.TrackerSettings.PositionDamping = new Vector3(0.3f, 0.3f, 0.3f);
                    var aim = go.AddComponent<CinemachineRotationComposer>();
                    aim.Damping = new Vector2(0.25f, 0.25f);
                }
            }
        }
#endif
    }
}
