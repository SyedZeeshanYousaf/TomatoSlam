using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// The "Shop" scene. Put this one component in an empty scene and it builds everything at runtime:
    /// the street stall, Uncle Fumy, your player, the cinematic camera (Cinemachine when installed),
    /// the dialog box and the "how many kg?" box.
    /// Shots: 1 wide street (Uncle waves, boy not there yet), 2 the boy walks in with the camera backing up in front of him,
    /// 3 dialog face close-ups that cut to whoever talks, 4 over the boy's shoulder while he types the kilos,
    /// 5 back camera as he walks away (with a bag of tomatoes after buying), then the Arena (or the menu after LEAVE).
    /// 1 kg = 10 tomatoes = $1. The cash comes from <see cref="CashSystem"/>.
    /// </summary>
    public class ShopScene : MonoBehaviour
    {
        const string MenuScene = "CharacterCustomization"; // LEAVE goes back here if nobody set ReturnTo
        /// <summary>The scene LEAVE goes back to (set by the menu that opens the shop: Lobby or Customize).</summary>
        public static string ReturnTo;
        const string ArenaScene = "Arena";

        // Arena street (assigned in Shop.unity): the same merged mesh + palette material the Arena scene uses.
        // If either is missing, a small hand-built street is made instead.
        [SerializeField] Mesh arenaMesh;
        [SerializeField] Material arenaMaterial;

        // Where the stall stands inside the Arena street: the main street just north of the fountain, clear of its basin.
        // Everything (stall, Uncle Fumy, player, camera shots) is placed relative to this point.
        static readonly Vector3 Anchor = new Vector3(0f, 0f, 7f);

        static readonly Color SkyColor = new Color(0.56f, 0.77f, 0.91f); // same sky as the Arena

        enum Mood { Idle, Wave, Happy, Sad }

        Camera cam;
        Transform shotWide, boyStartMarker, boyExitMarker; // markers under "Shop Shots" (baked scene only)
        Vector3 uncleBasePos = new Vector3(0f, 0f, 1.05f);
        Quaternion uncleBaseRot = Quaternion.Euler(0f, 180f, 0f);
        BlockyDummy uncle, player;
        Mood mood = Mood.Idle;
        float moodUntil;

        // cinematic
        enum Phase { Intro, Dialog, Exit }
        enum Speaker { Uncle, Boy }
        IShopCamera shopCam;
        Phase phase = Phase.Intro;
        bool dialogStarted;
        Coroutine introRoutine, reactionRoutine;
        Vector3 boySpot, boyStart, boyExit, talkAxis;   // talkAxis: flat direction from the boy to Uncle Fumy
        float boyHeadHeight = 2f;
        Vector3 camSmooth, camVel;
        string exitScene;
        bool sceneLoading;

        // boy walk animation + shopping bag
        float walkPhase, walkAmount;
        bool boyHappy; // after buying: the boy cheers (arms up, little hops)
        bool cheerOnReactionCut; // the boy starts cheering at the moment the camera cuts to his face
        Transform[] legParts;
        Vector3[] legBase;
        GameObject bag;

        // ui
        Text stockText, bodyText, previewText, popupError;
        GameObject dialogButtons, popup;
        InputField kgField;
        Coroutine typing;
        bool leaving;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            if (!BindBakedWorld()) BuildWorld();
            if (!BindBakedUi()) BuildUi();
            SetupCinematic();
            introRoutine = StartCoroutine(Intro());
        }

        // ================================================================== world

        void BuildWorld()
        {
            // light + ambient: same as the Arena
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.75f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.7f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.38f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyColor;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 170f;

            // camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250f;
            camGo.AddComponent<AudioListener>();

            BuildStreet();

            var world = new GameObject("Shop World").transform;
            world.position = Anchor;

            BuildStall(world);

            // Uncle Fumy: behind the counter, looking toward the player (-Z)
            uncle = BlockyDummy.Build("Uncle Fumy", world, new Color(0.93f, 0.74f, 0.58f), new Color(0.82f, 0.22f, 0.18f),
                new Color(0.3f, 0.3f, 0.33f), true);
            uncle.Root.localPosition = uncleBasePos;
            uncle.Root.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // you: standing in front of the counter, seen from behind
            player = BlockyDummy.Build("Player", world, new Color(0.96f, 0.8f, 0.68f), new Color(0.2f, 0.4f, 0.85f),
                new Color(0.28f, 0.35f, 0.55f), false);
            player.Root.localPosition = new Vector3(-0.7f, 0f, -1.9f);
            player.Root.localRotation = Quaternion.identity;

            // start the camera at the wide shot
            WidePose(out var wp, out var wr);
            cam.transform.SetPositionAndRotation(wp, wr);
        }

        // ================================================================== edit-mode scene (so you can move things yourself)

        /// <summary>
        /// If the scene was built in edit mode ("Shop World" exists), use those objects as they are
        /// (stall, Uncle Fumy, player, camera, "Shop Shots" markers) instead of building new ones.
        /// </summary>
        bool BindBakedWorld()
        {
            var world = GameObject.Find("Shop World");
            if (world == null) return false;

            var u = world.transform.Find("Uncle Fumy");
            var p = world.transform.Find("Player");
            var camGo = GameObject.Find("Main Camera");
            var un = u != null ? BlockyDummy.Bind(u) : null;
            var pl = p != null ? BlockyDummy.Bind(p) : null;
            if (un == null || pl == null || camGo == null || camGo.GetComponent<Camera>() == null)
            {
                Debug.LogWarning("[Shop] The edit-mode scene is incomplete; building a fresh one at runtime. Re-run 'Build Shop Scene (Edit Mode)'.");
                return false;
            }

            uncle = un;
            player = pl;
            uncleBasePos = uncle.Root.localPosition;
            uncleBaseRot = uncle.Root.rotation;
            cam = camGo.GetComponent<Camera>();

            var shots = GameObject.Find("Shop Shots");
            if (shots != null)
            {
                shotWide = shots.transform.Find("Shot1_Wide");
                boyStartMarker = shots.transform.Find("BoyStart");
                boyExitMarker = shots.transform.Find("BoyExit");
            }

            WidePose(out var wp, out var wr);
            cam.transform.SetPositionAndRotation(wp, wr);
            return true;
        }

#if UNITY_EDITOR
        /// <summary>Right-click the Shop component header, "Build Shop Scene (Edit Mode)". Works without Play.</summary>
        [ContextMenu("Build Shop Scene (Edit Mode)")]
        void BakeInEditor()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Shop] Stop Play mode first."); return; }
            if (!EditorUtility.DisplayDialog("Build Shop scene",
                    "This replaces 'Shop World', 'Shop Shots', 'Arena Street', 'Sun' and 'Main Camera' in this scene with fresh editable objects. Continue?",
                    "Build", "Cancel")) return;

            BakeNow();
        }

        /// <summary>Command line: Unity -batchmode -executeMethod TomatoSlam.ShopScene.BakeFromCommandLine</summary>
        public static void BakeFromCommandLine()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_TomatoSlam/Scenes/Shop.unity", OpenSceneMode.Single);
            ShopScene shop = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                shop = root.GetComponent<ShopScene>();
                if (shop != null) break;
            }
            if (shop == null) { Debug.LogError("[Shop] No ShopScene component found in Shop.unity"); EditorApplication.Exit(2); return; }
            shop.BakeNow();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shop] Baked and saved Shop.unity");
            EditorApplication.Exit(0);
        }

        void BakeNow()
        {
            Undo.SetCurrentGroupName("Build Shop scene");
            foreach (var n in new[] { "Shop World", "Shop Shots", "Arena Street", "Sun", "Main Camera" })
            {
                GameObject g;
                while ((g = GameObject.Find(n)) != null) DestroyImmediate(g);
            }

            shotWide = boyStartMarker = boyExitMarker = null;
            uncleBasePos = new Vector3(0f, 0f, 1.05f);
            BlockyDummy.MaterialOverride = BakedMaterial;
            try
            {
                BuildWorld();
                CreateShotMarkers();
            }
            finally { BlockyDummy.MaterialOverride = null; }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Shop] Scene built. Move 'Shop World' (stall + characters), 'Arena Street', and the markers under 'Shop Shots' (wide camera, boy start, boy exit). Save with Ctrl+S.");
        }

        static Material BakedMaterial(Color c)
        {
            const string parent = "Assets/_TomatoSlam/Art/Materials";
            const string dir = parent + "/Shop";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(parent, "Shop");
            string path = dir + "/Shop_" + ColorUtility.ToHtmlStringRGBA(c) + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = BlockyDummy.NewMat(c);
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        /// <summary>
        /// Right-click the Shop component: puts the Cinemachine cameras ("Shop Cameras", one per shot, brain on Main Camera)
        /// and the tomato bag (hidden, under Player/ArmR) into the scene so you can edit them. Nothing else is touched.
        /// </summary>
        [ContextMenu("Build Shop Cameras + Bag (Edit Mode)")]
        void BakeCamerasAndBag()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Shop] Stop Play mode first."); return; }
            var world = GameObject.Find("Shop World");
            var camGo = GameObject.Find("Main Camera");
            var u = world != null ? world.transform.Find("Uncle Fumy") : null;
            var p = world != null ? world.transform.Find("Player") : null;
            var un = u != null ? BlockyDummy.Bind(u) : null;
            var pl = p != null ? BlockyDummy.Bind(p) : null;
            if (un == null || pl == null || camGo == null || camGo.GetComponent<Camera>() == null)
            {
                Debug.LogWarning("[Shop] Needs 'Shop World' (with 'Uncle Fumy' and 'Player') and 'Main Camera'. Run 'Build Shop Scene (Edit Mode)' first.");
                return;
            }
            if (GameObject.Find("Shop Cameras") != null &&
                !EditorUtility.DisplayDialog("Build Shop Cameras", "This replaces 'Shop Cameras' (and your camera edits) and the tomato bag. Continue?", "Build", "Cancel"))
                return;

            uncle = un;
            player = pl;
            cam = camGo.GetComponent<Camera>();
            var shots = GameObject.Find("Shop Shots");
            shotWide = shots != null ? shots.transform.Find("Shot1_Wide") : null;
            ReadLayout();
            ComputeShotPoses(out var pos, out var rot, out var fov);

            if (ShopCameraFactory.Bake != null)
                ShopCameraFactory.Bake(new ShopCameraBake
                {
                    Camera = cam, Boy = player.Root, BoyHead = player.Head, HeadHeight = boyHeadHeight,
                    Positions = pos, Rotations = rot, Fovs = fov
                });
            else
                Debug.LogWarning("[Shop] Cinemachine is not installed, so no scene cameras were made (the code camera will be used).");

            var oldBag = FindUi<Transform>(player.Root, "Shopping Bag");
            // (works for the cube dummy and for the game character)
            if (oldBag != null) Undo.DestroyObjectImmediate(oldBag.gameObject);
            BlockyDummy.MaterialOverride = BakedMaterial;
            try
            {
                var b = CreateBag(player.ArmR);
                b.SetActive(false);
                Undo.RegisterCreatedObjectUndo(b, "Shopping Bag");
            }
            finally { BlockyDummy.MaterialOverride = null; }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Shop] Cameras built under 'Shop Cameras' and the bag under Player/ArmR (hidden). Edit them, then save with Ctrl+S.");
        }

        const string FighterPrefabPath = "Assets/_TomatoSlam/Prefabs/Fighter.prefab";

        /// <summary>
        /// Right-click the Shop component: replaces Shop World/Player with your game character (a Fighter prefab instance,
        /// same place and rotation). Its gameplay scripts are switched off (it can't move or throw here); the shop scene
        /// animates its bones and dresses it in the player's look. Also moves the tomato bag to its hand and points the
        /// follow cameras (CM WalkIn, CM Exit) at it.
        /// </summary>
        [ContextMenu("Use Game Character As Player (Edit Mode)")]
        void UseFighterAsPlayer()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Shop] Stop Play mode first."); return; }
            var world = GameObject.Find("Shop World");
            var old = world != null ? world.transform.Find("Player") : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FighterPrefabPath);
            if (old == null || prefab == null) { Debug.LogWarning("[Shop] Needs 'Shop World/Player' and " + FighterPrefabPath); return; }
            if (old.GetComponentInChildren<SkinnedMeshRenderer>(true) != null &&
                !EditorUtility.DisplayDialog("Shop player", "The player is already the game character. Replace it with a fresh one?", "Replace", "Cancel"))
                return;

            Vector3 lp = old.localPosition;
            Quaternion lr = old.localRotation;
            int index = old.GetSiblingIndex();
            Undo.DestroyObjectImmediate(old.gameObject);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, world.transform);
            Undo.RegisterCreatedObjectUndo(go, "Shop player");
            go.name = "Player";
            go.transform.localPosition = lp;
            go.transform.localRotation = lr;
            go.transform.SetSiblingIndex(index);

            // shop only: no gameplay on this character (saved as prefab overrides, so you can see them unticked)
            foreach (var b in go.GetComponents<Behaviour>())
                if (b is CharacterMotor || b is PlayerController || b is BotBrain || b is TomatoThrower ||
                    b is TrajectoryPreview || b is BlockyAnimator || b is RednessHealth)
                    b.enabled = false;
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            var line = go.GetComponent<LineRenderer>();
            if (line != null) line.enabled = false;
            var marker = BlockyDummy.FindDeep(go.transform, "LandingMarker");
            if (marker != null) marker.gameObject.SetActive(false);

            // tomato bag in the new hand (hidden until he buys)
            var arm = BlockyDummy.FindDeep(go.transform, "ArmR");
            if (arm != null)
            {
                BlockyDummy.MaterialOverride = BakedMaterial;
                try
                {
                    var bagGo = CreateBag(arm);
                    bagGo.SetActive(false);
                    Undo.RegisterCreatedObjectUndo(bagGo, "Shopping Bag");
                }
                finally { BlockyDummy.MaterialOverride = null; }
            }

            RetargetFollowCameras(go.transform, BlockyDummy.FindDeep(go.transform, "Head"));
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Selection.activeGameObject = go;
            Debug.Log("[Shop] Player is now your game character (Fighter prefab). Gameplay scripts are off on it. Save with Ctrl+S.");
        }

        /// <summary>Points CM WalkIn / CM Exit (if they are in the scene) at the new player.</summary>
        static void RetargetFollowCameras(Transform boy, Transform head)
        {
            var root = GameObject.Find("Shop Cameras");
            if (root == null) return;
            foreach (var n in new[] { "CM WalkIn", "CM Exit" })
            {
                var t = root.transform.Find(n);
                if (t == null) continue;
                foreach (var c in t.GetComponents<Component>())
                {
                    var follow = c.GetType().GetProperty("Follow");
                    var look = c.GetType().GetProperty("LookAt");
                    if (follow == null || look == null || !follow.CanWrite || !look.CanWrite) continue;
                    Undo.RecordObject(c, "Retarget shop camera");
                    follow.SetValue(c, boy);
                    look.SetValue(c, head != null ? head : boy);
                    EditorUtility.SetDirty(c);
                }
            }
        }

        /// <summary>Right-click the Shop component: the wide shot starts from where your Main Camera is in the Scene.</summary>
        [ContextMenu("Set Wide Shot From Main Camera")]
        void WideFromMainCamera()
        {
            var camGo = GameObject.Find("Main Camera");
            var shots = GameObject.Find("Shop Shots");
            var wide = shots != null ? shots.transform.Find("Shot1_Wide") : null;
            if (camGo == null || wide == null) { Debug.LogWarning("[Shop] Need 'Main Camera' and 'Shop Shots/Shot1_Wide'."); return; }
            Undo.RecordObject(wide, "Wide shot from camera");
            wide.SetPositionAndRotation(camGo.transform.position, camGo.transform.rotation);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        /// <summary>
        /// Right-click the Shop component: saves a copy of the Arena street mesh without the fountain
        /// (Art/Meshes/Shop_Environment.asset) and uses it in this scene. The Arena itself is not changed.
        /// </summary>
        [ContextMenu("Remove Fountain From Street")]
        void RemoveFountain()
        {
            if (arenaMesh == null) { Debug.LogWarning("[Shop] No Arena mesh linked."); return; }
            const string path = "Assets/_TomatoSlam/Art/Meshes/Shop_Environment.asset";
            var mesh = Object.Instantiate(arenaMesh);
            mesh.name = "Shop_Environment";
            var v = mesh.vertices;
            int removed = 0;
            var keep = new System.Collections.Generic.List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                keep.Clear();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    if (InFountain(v[tris[i]]) && InFountain(v[tris[i + 1]]) && InFountain(v[tris[i + 2]])) { removed++; continue; }
                    keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                }
                mesh.SetTriangles(keep, sub);
            }
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(this, "Remove fountain");
            arenaMesh = mesh;
            var street = GameObject.Find("Arena Street");
            var mf = street != null ? street.GetComponentInChildren<MeshFilter>() : null;
            if (mf != null) { Undo.RecordObject(mf, "Remove fountain"); mf.sharedMesh = mesh; }
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log($"[Shop] Fountain removed ({removed} triangles). Saved {path}.");
        }

        // the fountain sits at the plaza centre: basin radius 2.5 m, top about 3 m
        static bool InFountain(Vector3 p) => new Vector2(p.x, p.z).magnitude < 2.65f && p.y > -0.05f && p.y < 3.1f;

        void CreateShotMarkers()
        {
            var root = new GameObject("Shop Shots").transform;
            AddMissingMarkers(root);
        }

        /// <summary>Right-click the Shop component header: adds the walk markers without touching anything else.</summary>
        [ContextMenu("Add Missing Shot Markers")]
        void AddMissingMarkersMenu()
        {
            var go = GameObject.Find("Shop Shots");
            Transform root;
            if (go != null) root = go.transform;
            else
            {
                root = new GameObject("Shop Shots").transform;
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Shop Shots");
            }
            // the old push-in / over-the-shoulder markers are no longer used (those shots now follow the characters)
            foreach (var old in new[] { "Shot2_PushIn", "Shot3_OverShoulder" })
            {
                var t = root.Find(old);
                if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
            }
            AddMissingMarkers(root);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        void AddMissingMarkers(Transform root)
        {
            if (root.Find("Shot1_Wide") == null)
            {
                WidePose(out var wp, out var wr);
                Marker(root, "Shot1_Wide", wp, wr);
            }

            var world = GameObject.Find("Shop World");
            var p = world != null ? world.transform.Find("Player") : null;
            var u = world != null ? world.transform.Find("Uncle Fumy") : null;
            if (p == null || u == null) return;
            Vector3 axis = Flat(u.position - p.position);
            if (root.Find("BoyStart") == null) Marker(root, "BoyStart", p.position - axis * 7f, Quaternion.LookRotation(axis));
            if (root.Find("BoyExit") == null) Marker(root, "BoyExit", p.position - axis * 9f, Quaternion.LookRotation(-axis));
        }

        static void Marker(Transform root, string name, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(pos, rot);
            Undo.RegisterCreatedObjectUndo(t.gameObject, name);
        }
#endif

        // Scene view helpers: yellow frustum = wide shot camera, green = where the boy starts walking, red = where he walks away to.
        void OnDrawGizmos()
        {
            var shots = GameObject.Find("Shop Shots");
            if (shots == null) return;
            var saved = Gizmos.matrix;
            var wide = shots.transform.Find("Shot1_Wide");
            if (wide != null)
            {
                Gizmos.color = new Color(1f, 0.8f, 0.2f);
                Gizmos.matrix = Matrix4x4.TRS(wide.position, wide.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, WideFov, 4f, 0.3f, 16f / 9f);
                Gizmos.matrix = saved;
            }

            var world = GameObject.Find("Shop World");
            var p = world != null ? world.transform.Find("Player") : null;
            var start = shots.transform.Find("BoyStart");
            var exit = shots.transform.Find("BoyExit");
            if (start != null)
            {
                Gizmos.color = new Color(0.3f, 1f, 0.4f);
                Gizmos.DrawWireSphere(start.position + Vector3.up * 0.2f, 0.35f);
                if (p != null) Gizmos.DrawLine(start.position, p.position);
            }
            if (exit != null)
            {
                Gizmos.color = new Color(1f, 0.35f, 0.3f);
                Gizmos.DrawWireSphere(exit.position + Vector3.up * 0.2f, 0.35f);
                if (p != null) Gizmos.DrawLine(p.position, exit.position);
            }
        }

        void BuildStreet()
        {
            var street = new GameObject("Arena Street").transform;

            if (arenaMesh != null && arenaMaterial != null)
            {
                // The real Arena environment: ground, buildings, fountain, carts, bunting.
                var go = new GameObject("Environment_Merged");
                go.transform.SetParent(street, false);
                go.AddComponent<MeshFilter>().sharedMesh = arenaMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = arenaMaterial;
                return;
            }

            // Fallback (Arena mesh not linked): a small sand street with houses so the shop still works.
            var sand = new Color(0.92f, 0.78f, 0.55f);
            BlockyDummy.Prim(PrimitiveType.Cube, "Ground", street, new Vector3(0f, -0.1f, 0f), new Vector3(60f, 0.2f, 50f), sand);
            Color[] wall = { new Color(0.93f, 0.66f, 0.4f), new Color(0.96f, 0.85f, 0.5f), new Color(0.88f, 0.55f, 0.38f) };
            for (int i = 0; i < 5; i++)
            {
                float x = -12f + i * 6f;
                float h = 6f + (i % 3) * 1.5f;
                BlockyDummy.Prim(PrimitiveType.Cube, "House" + i, street, new Vector3(x, h * 0.5f, Anchor.z + 9f), new Vector3(5.6f, h, 3f), wall[i % 3]);
            }
        }

        void BuildStall(Transform world)
        {
            var wood = new Color(0.55f, 0.36f, 0.2f);
            var dark = new Color(0.42f, 0.27f, 0.15f);

            BlockyDummy.Prim(PrimitiveType.Cube, "Counter", world, new Vector3(0f, 0.5f, 0f), new Vector3(4f, 1f, 1.1f), wood);
            BlockyDummy.Prim(PrimitiveType.Cube, "CounterTop", world, new Vector3(0f, 1.06f, 0f), new Vector3(4.3f, 0.12f, 1.3f), dark);
            BlockyDummy.Prim(PrimitiveType.Cube, "BackBoard", world, new Vector3(0f, 1.3f, 2.1f), new Vector3(4.4f, 2.6f, 0.1f), new Color(0.3f, 0.5f, 0.3f));

            float[] px = { -2.1f, 2.1f };
            foreach (float x in px)
            {
                BlockyDummy.Prim(PrimitiveType.Cube, "PostFront", world, new Vector3(x, 1.5f, -0.65f), new Vector3(0.14f, 3f, 0.14f), dark);
                BlockyDummy.Prim(PrimitiveType.Cube, "PostBack", world, new Vector3(x, 1.5f, 2.05f), new Vector3(0.14f, 3f, 0.14f), dark);
            }

            // striped awning
            var awning = new GameObject("Awning").transform;
            awning.SetParent(world, false);
            awning.localPosition = new Vector3(0f, 3.05f, 0.7f);
            awning.localRotation = Quaternion.Euler(9f, 0f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float x = -2.1f + i * 0.6f;
                BlockyDummy.Prim(PrimitiveType.Cube, "Stripe" + i, awning, new Vector3(x + 0.3f - 0.0f, 0f, 0f), new Vector3(0.6f, 0.08f, 3.1f),
                    i % 2 == 0 ? new Color(0.85f, 0.15f, 0.12f) : new Color(0.97f, 0.95f, 0.9f));
            }

            // crates full of tomatoes on the counter
            var rnd = new System.Random(7);
            float[] cx = { -1.35f, 0f, 1.35f };
            for (int c = 0; c < cx.Length; c++)
            {
                BlockyDummy.Prim(PrimitiveType.Cube, "Crate" + c, world, new Vector3(cx[c], 1.3f, -0.05f), new Vector3(1.05f, 0.34f, 0.7f), wood);
                for (int t = 0; t < 12; t++)
                {
                    float tx = cx[c] + ((float)rnd.NextDouble() - 0.5f) * 0.85f;
                    float tz = -0.05f + ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                    float ty = 1.52f + (float)rnd.NextDouble() * 0.06f;
                    BlockyDummy.Prim(PrimitiveType.Sphere, "Tomato", world, new Vector3(tx, ty, tz), Vector3.one * 0.22f,
                        new Color(0.85f, 0.1f + rnd.Next(0, 3) * 0.03f, 0.08f));
                }
            }

            // sign above the awning
            BlockyDummy.Prim(PrimitiveType.Cube, "SignBoard", world, new Vector3(0f, 3.85f, 0.15f), new Vector3(3.8f, 0.75f, 0.12f), new Color(0.13f, 0.28f, 0.55f));
            var tm = new GameObject("SignText").AddComponent<TextMesh>();
            tm.transform.SetParent(world, false);
            tm.transform.localPosition = new Vector3(0f, 3.85f, 0.05f);
            tm.text = "UNCLE FUMY'S TOMATOES\n$1 per KG";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 80;
            tm.characterSize = 0.045f;
            tm.color = new Color(1f, 0.9f, 0.4f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                tm.font = font;
                tm.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        // ================================================================== cinematic camera

        // timings and lenses (edit here)
        const float WideTime = 2.2f;      // shot 1: establishing wide
        const float WalkSpeed = 1.7f;     // boy walk speed, metres per second
        const float ShotBlend = 0.45f;    // Ease In Out blend between shots (dialog faces use hard cuts)
        const float ExitWalkTime = 3.2f;  // shot 5 length before the next scene loads
        const float WideFov = 52f, WalkFov = 46f, FaceFov = 40f, OtsFov = 42f, ExitFov = 50f;
        const float FaceDistance = 2.3f;   // close-up camera distance from the face
        const float FaceLift = 0.22f;      // aim below the face so it sits above the dialog box

        const string BoyGreeting = "Salam Uncle Fumy! I need fresh tomatoes for the big tomato fight!";
        const string BoyThanks = "Thank you, Uncle Fumy! See you after the fight!";
        const string WelcomeLine = "Ah, welcome, my friend! Fresh red tomatoes, straight from my farm! One kilo is ten tomatoes, and it costs only one dollar. How many kilos do you want?";

        static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary>Wide shot camera: the "Shot1_Wide" marker if the scene has one, otherwise the default angle.</summary>
        void WidePose(out Vector3 pos, out Quaternion rot)
        {
            if (shotWide != null)
            {
                pos = shotWide.position;
                rot = shotWide.rotation;
                return;
            }
            pos = Anchor + new Vector3(-9f, 4.6f, -13f);
            rot = Quaternion.LookRotation(Anchor + new Vector3(0f, 1.8f, 1f) - pos);
        }

        string BoyName
        {
            get
            {
                string n = PlayerProfile.Name;
                return string.IsNullOrWhiteSpace(n) ? "YOU" : n.ToUpperInvariant();
            }
        }

        /// <summary>
        /// Reads your scene layout (where the boy stands at the counter and where Uncle Fumy is) and places the
        /// fixed shots from it, so the cameras follow wherever you put the characters.
        /// </summary>
        void SetupCinematic()
        {
            ReadLayout();

            boyStart = boyStartMarker != null ? boyStartMarker.position : boySpot - talkAxis * 7f;
            boyExit = boyExitMarker != null ? boyExitMarker.position : boySpot - talkAxis * 9f;
            boyStart.y = boyExit.y = boySpot.y;

            if (!player.IsRigged) CacheLegs();
            var member = player.Root.GetComponent<TeamMember>();
            if (member != null) member.SetLook(PlayerProfile.Look); // your avatar colours from the menu

            shopCam = ShopCameraFactory.Create != null ? ShopCameraFactory.Create() : new CodeShopCamera();
            shopCam.Init(cam);

            // the close-ups and over-the-shoulder: your "Shop Cameras" if the scene has them, otherwise computed from the layout
            ComputeShotPoses(out var sp, out var sr, out var sf);
            foreach (var shot in new[] { ShopShot.BoyFace, ShopShot.UncleFace, ShopShot.OverShoulder })
                if (!shopCam.TryGetAuthored(shot, out _, out _))
                    shopCam.SetPose(shot, sp[(int)shot], sr[(int)shot], sf[(int)shot]);
        }

        /// <summary>Where the boy stands at the counter and which way he faces Uncle Fumy (your scene layout).</summary>
        void ReadLayout()
        {
            boySpot = player.Root.position;
            boyHeadHeight = player.Head.position.y - player.Root.position.y + (player.IsRigged ? 0.22f : 0f);
            talkAxis = Flat(uncle.Head.position - boySpot);
        }

        /// <summary>Default pose of every shot, worked out from the layout (used by the edit-mode camera builder and the fallback).</summary>
        void ComputeShotPoses(out Vector3[] pos, out Quaternion[] rot, out float[] fov)
        {
            pos = new Vector3[6];
            rot = new Quaternion[6];
            fov = new float[6];
            Vector3 up = Vector3.up;
            Vector3 right = Vector3.Cross(up, talkAxis);
            Vector3 uncleFace = uncle.Head.position;
            Vector3 boyFace = boySpot + up * boyHeadHeight;

            WidePose(out var wp, out var wr);
            SetShot(pos, rot, fov, ShopShot.Wide, wp, wp + wr * Vector3.forward, WideFov);
            // walk-in: in front of the boy, a bit low and to his left
            SetShot(pos, rot, fov, ShopShot.WalkIn, boyFace + talkAxis * 2.4f - right * 0.35f - up * 0.3f, boyFace - up * 0.15f, WalkFov);
            // dialog close-ups: each camera stands between the two, a little to the side, so only one face is in frame
            SetShot(pos, rot, fov, ShopShot.UncleFace, uncleFace - talkAxis * FaceDistance + right * 0.35f, uncleFace - up * FaceLift, FaceFov);
            SetShot(pos, rot, fov, ShopShot.BoyFace, boyFace + talkAxis * FaceDistance - right * 0.35f, boyFace - up * FaceLift, FaceFov);
            // over the boy's right shoulder, aimed a little right of Uncle so he sits left of centre (kilo box on the right)
            SetShot(pos, rot, fov, ShopShot.OverShoulder, boyFace - talkAxis * 1.1f + right * 0.55f + up * 0.15f, uncleFace - up * 0.3f + right * 0.55f, OtsFov);
            // exit: behind and above the boy as he walks away from the stall
            SetShot(pos, rot, fov, ShopShot.Exit, boySpot + talkAxis * 2.1f + up * 2.4f, boyFace, ExitFov);
        }

        static void SetShot(Vector3[] pos, Quaternion[] rot, float[] fov, ShopShot shot, Vector3 p, Vector3 look, float f)
        {
            pos[(int)shot] = p;
            rot[(int)shot] = Quaternion.LookRotation(look - p);
            fov[(int)shot] = f;
        }

        IEnumerator Intro()
        {
            phase = Phase.Intro;
            mood = Mood.Wave;
            moodUntil = Time.time + 3.4f; // waves in shot 1, finishes his greeting early in the walk-in
            player.Root.gameObject.SetActive(false); // the boy is not there yet

            // Shot 1: establishing wide, slow drift forward and a little to the right
            WidePose(out var wp, out var wr);
            float wideFov = WideFov;
            if (shopCam.TryGetAuthored(ShopShot.Wide, out var ap, out var ar)) { wp = ap; wr = ar; wideFov = 0f; } // your CM Wide (keeps its lens)
            Vector3 drift = wr * new Vector3(0.7f, 0f, 1.4f);
            shopCam.SetPose(ShopShot.Wide, wp, wr, wideFov);
            shopCam.Show(ShopShot.Wide, 0f);
            for (float t = 0f; t < WideTime; t += Time.deltaTime)
            {
                shopCam.SetPose(ShopShot.Wide, wp + drift * Ease(t / WideTime), wr, wideFov);
                yield return null;
            }

            // Shot 2: hard cut to the boy walking toward the stall; the camera backs up in front of him
            player.Root.gameObject.SetActive(true);
            player.Root.SetPositionAndRotation(boyStart, Quaternion.LookRotation(Flat(boySpot - boyStart)));
            UpdateWalkCam(0f, true);
            shopCam.Show(ShopShot.WalkIn, 0f);
            yield return WalkTo(boySpot, talkAxis, UpdateWalkCam);

            introRoutine = null;
            BeginDialog(ShotBlend); // Shot 3 starts: blend into the boy's face close-up
        }

        /// <summary>Walks the boy to a point with the walk animation. onStep(progress 0..1, snap) runs every frame.</summary>
        IEnumerator WalkTo(Vector3 target, Vector3 faceAtEnd, System.Action<float, bool> onStep)
        {
            Vector3 start = player.Root.position;
            float dur = Mathf.Max(0.3f, Vector3.Distance(start, target) / WalkSpeed);
            Quaternion walkRot = Quaternion.LookRotation(Flat(target - start));
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                walkAmount = Mathf.MoveTowards(walkAmount, k > 0.9f ? 0f : 1f, Time.deltaTime * 5f);
                walkPhase += Time.deltaTime * WalkSpeed * 5.5f;
                float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.045f * walkAmount;
                player.Root.SetPositionAndRotation(Vector3.Lerp(start, target, k) + Vector3.up * bob,
                    Quaternion.Slerp(player.Root.rotation, walkRot, Time.deltaTime * 8f));
                onStep?.Invoke(k, false);
                yield return null;
            }
            walkAmount = 0f;
            player.Root.SetPositionAndRotation(target, Quaternion.LookRotation(faceAtEnd));
            onStep?.Invoke(1f, false);
        }

        /// <summary>Shot 2 camera: in front of the boy, a bit low and to his left, getting closer as he arrives.</summary>
        void UpdateWalkCam(float k, bool snap)
        {
            if (shopCam.TryGetAuthored(ShopShot.WalkIn, out _, out _)) return; // CM WalkIn follows the boy itself
            Vector3 right = Vector3.Cross(Vector3.up, talkAxis);
            Vector3 head = player.Root.position + Vector3.up * boyHeadHeight;
            Vector3 target = head + talkAxis * Mathf.Lerp(4.2f, 2.3f, Ease(k)) - right * 0.35f - Vector3.up * 0.3f;
            camSmooth = snap ? target : Vector3.SmoothDamp(camSmooth, target, ref camVel, 0.12f);
            if (snap) camVel = Vector3.zero;
            Vector3 look = head - Vector3.up * 0.15f;
            shopCam.SetPose(ShopShot.WalkIn, camSmooth, Quaternion.LookRotation(look - camSmooth), WalkFov);
        }

        /// <summary>Clicking / Space / a tap during the intro: boy straight to the counter, dialog starts now.</summary>
        void SkipIntro()
        {
            if (phase != Phase.Intro || dialogStarted) return;
            if (introRoutine != null) { StopCoroutine(introRoutine); introRoutine = null; }
            player.Root.gameObject.SetActive(true);
            player.Root.SetPositionAndRotation(boySpot, Quaternion.LookRotation(talkAxis));
            walkAmount = 0f;
            mood = Mood.Idle;
            BeginDialog(0f); // hard cut to the boy's close-up
        }

        /// <summary>Starts the conversation once (guarded, so skipping on the last frame can't start it twice).</summary>
        void BeginDialog(float blend)
        {
            if (dialogStarted) return;
            dialogStarted = true;
            phase = Phase.Dialog;
            if (skipHint != null) skipHint.SetActive(false);
            dialogRoot.SetActive(true);
            dialogButtons.SetActive(false);
            StartCoroutine(Greeting(blend));
        }

        IEnumerator Greeting(float blend)
        {
            yield return SayAndWait(Speaker.Boy, BoyGreeting, blend, 0.6f);
            if (leaving) yield break;
            mood = Mood.Wave;
            moodUntil = Time.time + 1.2f;
            Say(Speaker.Uncle, WelcomeLine);
            dialogButtons.SetActive(true);
        }

        /// <summary>Shot 5: the boy turns around and walks away, camera behind his back; then fade and load.</summary>
        IEnumerator Exit(bool withBag)
        {
            phase = Phase.Exit;
            exitScene = withBag ? ArenaScene : (string.IsNullOrEmpty(ReturnTo) ? MenuScene : ReturnTo);
            dialogRoot.SetActive(false);
            popup.SetActive(false);
            if (withBag) ShowBag();
            mood = Mood.Wave;
            moodUntil = Time.time + 2.5f;

            // he turns around first (still on the close-up), then the camera blends to behind his back
            Vector3 dir = Flat(boyExit - player.Root.position);
            Quaternion from = player.Root.rotation, away = Quaternion.LookRotation(dir);
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                player.Root.rotation = Quaternion.Slerp(from, away, Ease(t / 0.45f));
                yield return null;
            }
            player.Root.rotation = away;
            UpdateExitCam(dir, true);
            shopCam.Show(ShopShot.Exit, 0.5f);

            Vector3 start = player.Root.position;
            float maxDist = Vector3.Distance(start, new Vector3(boyExit.x, start.y, boyExit.z));
            for (float t = 0f; t < ExitWalkTime && !sceneLoading; t += Time.deltaTime)
            {
                walkAmount = Mathf.MoveTowards(walkAmount, 1f, Time.deltaTime * 5f);
                walkPhase += Time.deltaTime * WalkSpeed * 5.5f;
                float d = Mathf.Min(maxDist, t * WalkSpeed);
                float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.045f * walkAmount;
                player.Root.position = start + dir * d + Vector3.up * bob;
                player.Root.rotation = away;
                UpdateExitCam(dir, false);
                fade.color = new Color(0f, 0f, 0f, Mathf.InverseLerp(ExitWalkTime - 0.6f, ExitWalkTime, t));
                yield return null;
            }
            LoadExitScene();
        }

        /// <summary>Exit camera: behind and above the boy's back, looking down the street he walks into.</summary>
        void UpdateExitCam(Vector3 dir, bool snap)
        {
            if (shopCam.TryGetAuthored(ShopShot.Exit, out _, out _)) return; // CM Exit follows the boy itself
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 b = player.Root.position;
            Vector3 target = b - dir * 2.0f + Vector3.up * 2.4f + right * 0.3f;
            camSmooth = snap ? target : Vector3.SmoothDamp(camSmooth, target, ref camVel, 0.15f);
            if (snap) camVel = Vector3.zero;
            Vector3 look = b + dir * 3f + Vector3.up * 1.1f;
            shopCam.SetPose(ShopShot.Exit, camSmooth, Quaternion.LookRotation(look - camSmooth), ExitFov);
        }

        void LoadExitScene()
        {
            if (sceneLoading) return;
            sceneLoading = true;
            SceneManager.LoadScene(string.IsNullOrEmpty(exitScene) ? MenuScene : exitScene);
        }

        /// <summary>Shows the tomato bag in the boy's right hand ("Shopping Bag" under Player/ArmR in the scene).</summary>
        void ShowBag()
        {
            if (bag == null)
            {
                var t = FindUi<Transform>(player.Root, "Shopping Bag");
                bag = t != null ? t.gameObject : CreateBag(player.ArmR); // fallback if it is not in the scene
            }
            bag.SetActive(true);
        }

        /// <summary>A paper shopping bag full of tomatoes, parented to the arm (hangs at the hand).</summary>
        static GameObject CreateBag(Transform arm)
        {
            var root = new GameObject("Shopping Bag").transform;
            root.SetParent(arm, false);
            var hand = BlockyDummy.FindDeep(arm, "ThrowPoint"); // the game character's hand
            root.localPosition = hand != null ? hand.localPosition + new Vector3(0f, -0.14f, 0f) : new Vector3(0f, -0.74f, 0.04f);
            var paper = new Color(0.78f, 0.6f, 0.38f);
            BlockyDummy.Prim(PrimitiveType.Cube, "Bag", root, Vector3.zero, new Vector3(0.34f, 0.36f, 0.24f), paper);
            BlockyDummy.Prim(PrimitiveType.Cube, "Handle", root, new Vector3(0f, 0.22f, 0f), new Vector3(0.05f, 0.1f, 0.18f), new Color(0.45f, 0.32f, 0.2f));
            var red = new Color(0.86f, 0.12f, 0.08f);
            BlockyDummy.Prim(PrimitiveType.Sphere, "Tomato", root, new Vector3(-0.08f, 0.2f, -0.05f), Vector3.one * 0.15f, red);
            BlockyDummy.Prim(PrimitiveType.Sphere, "Tomato", root, new Vector3(0.08f, 0.21f, 0.04f), Vector3.one * 0.15f, red);
            BlockyDummy.Prim(PrimitiveType.Sphere, "Tomato", root, new Vector3(0.07f, 0.19f, -0.06f), Vector3.one * 0.13f, red);
            BlockyDummy.Prim(PrimitiveType.Sphere, "Tomato", root, new Vector3(-0.06f, 0.22f, 0.06f), Vector3.one * 0.14f, red);
            BlockyDummy.Prim(PrimitiveType.Sphere, "Leaf", root, new Vector3(0.08f, 0.29f, 0.04f), new Vector3(0.06f, 0.02f, 0.06f), new Color(0.25f, 0.55f, 0.22f));
            return root.gameObject;
        }

        /// <summary>Finds the boy's legs and shoes so they can swing around the hip while walking.</summary>
        void CacheLegs()
        {
            string[] names = { "LegL", "ShoeL", "LegR", "ShoeR" };
            legParts = new Transform[names.Length];
            legBase = new Vector3[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                legParts[i] = player.Root.Find(names[i]);
                if (legParts[i] != null) legBase[i] = legParts[i].localPosition;
            }
        }

        void SwingLeg(int index, float angle)
        {
            var t = legParts[index];
            if (t == null) return;
            Vector3 hip = new Vector3(legBase[index].x, 0.8f, 0f);
            var q = Quaternion.Euler(angle, 0f, 0f);
            t.localRotation = q;
            t.localPosition = hip + q * (legBase[index] - hip);
        }

        // ================================================================== edit-mode UI (so you can lay it out yourself)

        /// <summary>
        /// If "Shop Canvas" is already in the scene (made with "Build Shop UI (Edit Mode)"), use it as you laid it out.
        /// Objects are found by name, so rename nothing listed here (moving, resizing, recolouring, new fonts are all fine).
        /// </summary>
        bool BindBakedUi()
        {
            var canvasGo = GameObject.Find("Shop Canvas");
            if (canvasGo == null) return false;
            var r = canvasGo.transform;

            stockText = FindUi<Text>(r, "StockValue");
            var hint = FindUi<Transform>(r, "SkipHint");
            var dlg = FindUi<Transform>(r, "DialogPanel");
            speakerText = FindUi<Text>(r, "Speaker");
            bodyText = FindUi<Text>(r, "DialogText");
            var row = FindUi<Transform>(r, "Buttons");
            var buy = FindUi<Button>(r, "BuyButton");
            var leave = FindUi<Button>(r, "LeaveButton");
            var pop = FindUi<Transform>(r, "KgPopup");
            kgField = FindUi<InputField>(r, "KgField");
            previewText = FindUi<Text>(r, "Preview");
            popupError = FindUi<Text>(r, "PopupError");
            var confirm = FindUi<Button>(r, "Confirm");
            var cancel = FindUi<Button>(r, "Cancel");
            fade = FindUi<Image>(r, "Fade");

            if (stockText == null || hint == null || dlg == null || speakerText == null || bodyText == null || row == null ||
                buy == null || leave == null || pop == null || kgField == null || previewText == null || popupError == null ||
                confirm == null || cancel == null || fade == null)
            {
                Debug.LogWarning("[Shop] 'Shop Canvas' is missing a named object (StockValue, SkipHint, DialogPanel, Speaker, DialogText, " +
                                 "Buttons, BuyButton, LeaveButton, KgPopup, KgField, Preview, PopupError, Confirm, Cancel, Fade). Using the built-in UI.");
                canvasGo.SetActive(false);
                return false;
            }

            skipHint = hint.gameObject;
            dialogRoot = dlg.gameObject;
            dialogButtons = row.gameObject;
            popup = pop.gameObject;

            buy.onClick.AddListener(OpenPopup);
            leave.onClick.AddListener(Leave);
            confirm.onClick.AddListener(ConfirmBuy);
            cancel.onClick.AddListener(ClosePopup);
            kgField.onValueChanged.AddListener(_ => RefreshPreview());

            skipHint.SetActive(true);
            dialogRoot.SetActive(false);
            dialogButtons.SetActive(false);
            popup.SetActive(false);
            bodyText.text = "";
            fade.color = new Color(0f, 0f, 0f, 0f);
            fade.raycastTarget = false;
            fade.transform.SetAsLastSibling();

            // the menu scene may already have brought an EventSystem along
            var systems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None);
            if (systems.Length > 1)
                foreach (var es in systems)
                    if (es.gameObject.scene == gameObject.scene) { Destroy(es.gameObject); break; }
            UIFactory.EnsureEventSystem();

            RefreshStock();
            return true;
        }

        static T FindUi<T>(Transform root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.GetComponent<T>();
            return null;
        }

#if UNITY_EDITOR
        /// <summary>Right-click the Shop component: builds the shop UI into the scene so you can move and style it.</summary>
        [ContextMenu("Build Shop UI (Edit Mode)")]
        void BakeUi()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Shop] Stop Play mode first."); return; }
            if (GameObject.Find("Shop Canvas") != null &&
                !EditorUtility.DisplayDialog("Build Shop UI", "This replaces 'Shop Canvas' (and your UI edits in it) with a fresh one. Continue?", "Build", "Cancel"))
                return;

            GameObject old;
            while ((old = GameObject.Find("Shop Canvas")) != null) Undo.DestroyObjectImmediate(old);

            bool hadEventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null;
            BuildUi();
            var canvasGo = GameObject.Find("Shop Canvas");
            Undo.RegisterCreatedObjectUndo(canvasGo, "Build Shop UI");
            if (!hadEventSystem)
            {
                var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
                if (es != null) Undo.RegisterCreatedObjectUndo(es.gameObject, "Build Shop UI");
            }
            SaveUiSprites(canvasGo.transform);

            // shown so you can see them while editing (the game hides/shows them itself)
            dialogRoot.SetActive(true);
            dialogButtons.SetActive(true);
            speakerText.text = "UNCLE FUMY";
            bodyText.text = WelcomeLine;
            popup.SetActive(false);

            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Shop] UI built under 'Shop Canvas'. Edit it freely (keep the object names). Tick 'KgPopup' on to edit the kilo box. Save with Ctrl+S.");
        }

        /// <summary>The UI sprites are generated in code; save copies as assets so they stay in the scene.</summary>
        static void SaveUiSprites(Transform root)
        {
            const string parent = "Assets/_TomatoSlam/Art/Textures";
            const string dir = parent + "/ShopUI";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(parent, "ShopUI");

            var map = new System.Collections.Generic.Dictionary<Sprite, Sprite>();
            int n = 0;
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                var sp = img.sprite;
                if (sp == null || EditorUtility.IsPersistent(sp)) continue;
                if (!map.TryGetValue(sp, out var saved))
                {
                    string name = "ShopUI_" + (string.IsNullOrEmpty(sp.name) ? "Sprite" + n : sp.name) + "_" + n;
                    n++;
                    string path = dir + "/" + name + ".asset";
                    if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);

                    var src = sp.texture;
                    var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
                    {
                        name = name, wrapMode = src.wrapMode, filterMode = src.filterMode
                    };
                    tex.SetPixels32(src.GetPixels32());
                    tex.Apply();
                    AssetDatabase.CreateAsset(tex, path);

                    saved = Sprite.Create(tex, sp.rect, new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height),
                        sp.pixelsPerUnit, 0, SpriteMeshType.FullRect, sp.border);
                    saved.name = name;
                    AssetDatabase.AddObjectToAsset(saved, path);
                    map[sp] = saved;
                }
                img.sprite = saved;
            }
            AssetDatabase.SaveAssets();
        }
#endif

        // ================================================================== ui

        void BuildUi()
        {
            var canvas = UIFactory.CreateCanvas("Shop Canvas", 20);
            Transform root = canvas.transform;

            // top right: your tomato stock
            var stockBg = UIFactory.CreatePanel("StockPanel", root, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(400f, 96f));
            UIFactory.CreateText("StockTitle", stockBg.transform, "YOUR SAVED TOMATOES", 22, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(380f, 28f));
            stockText = UIFactory.CreateHeading("StockValue", stockBg.transform, "0", 46, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(380f, 56f));

            skipHint = UIFactory.CreateText("SkipHint", root, "Click or press Space to skip the intro", 24, new Color(1f, 1f, 1f, 0.85f), TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(700f, 34f), true).gameObject;

            // dialog box (bottom)
            var dlg = UIFactory.CreatePanel("DialogPanel", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(1500f, 290f));
            dlg.gameObject.SetActive(false);
            dialogRoot = dlg.gameObject;
            speakerText = UIFactory.CreateHeading("Speaker", dlg.transform, "UNCLE FUMY", 40, UIFactory.Saffron, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -14f), new Vector2(700f, 54f));
            bodyText = UIFactory.CreateText("DialogText", dlg.transform, "", 32, UIFactory.Cream, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -74f), new Vector2(1430f, 110f));
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.fontStyle = FontStyle.Normal;

            var row = new GameObject("Buttons", typeof(RectTransform));
            row.transform.SetParent(dlg.transform, false);
            var rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = Vector2.zero;
            rowRt.anchorMax = Vector2.one;
            rowRt.offsetMin = rowRt.offsetMax = Vector2.zero;
            dialogButtons = row;
            UIFactory.CreateButton("BuyButton", row.transform, "BUY TOMATOES", new Vector2(0.5f, 0f), new Vector2(-230f, 48f),
                new Vector2(400f, 72f), UIFactory.TomatoRed, OpenPopup, 32);
            UIFactory.CreateButton("LeaveButton", row.transform, "LEAVE SHOP", new Vector2(0.5f, 0f), new Vector2(230f, 48f),
                new Vector2(400f, 72f), UIFactory.DarkButton, Leave, 30);
            dialogButtons.SetActive(false);

            BuildPopup(root);
            RefreshStock();

            // black fade used before the next scene loads
            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(root, false);
            var rt = (RectTransform)fadeGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            fade = fadeGo.GetComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 0f);
            fade.raycastTarget = false;
        }

        GameObject dialogRoot, skipHint;
        Text speakerText;
        Image fade;

        void BuildPopup(Transform root)
        {
            // on the right side, so Uncle Fumy stays visible in the over-the-shoulder shot
            var p = UIFactory.CreatePanel("KgPopup", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-40f, 90f), new Vector2(820f, 520f));
            popup = p.gameObject;
            p.raycastTarget = true;

            UIFactory.CreateHeading("PopupTitle", p.transform, "HOW MANY KG?", 58, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(760f, 76f));
            UIFactory.CreateText("PopupInfo", p.transform, "1 kg = 10 tomatoes = $1", 28, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(760f, 36f));

            // the input field: the player types the kilos here
            var bg = UIFactory.CreateImage("KgField", p.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -200f), new Vector2(240f, 92f), new Color(0.97f, 0.96f, 0.93f), RuntimeSprites.Rounded);
            bg.raycastTarget = true;
            var text = UIFactory.CreateText("Text", bg.transform, "", 56, new Color(0.15f, 0.1f, 0.08f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 84f));
            text.supportRichText = false;
            var ph = UIFactory.CreateText("Placeholder", bg.transform, "1", 56, new Color(0.55f, 0.5f, 0.45f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 84f));
            kgField = bg.gameObject.AddComponent<InputField>();
            kgField.textComponent = text;
            kgField.placeholder = ph;
            kgField.contentType = InputField.ContentType.IntegerNumber;
            kgField.characterLimit = 2;
            kgField.text = "1";
            kgField.onValueChanged.AddListener(_ => RefreshPreview());
            UIFactory.CreateText("Kg", p.transform, "kg", 44, UIFactory.Cream, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(145f, -200f), new Vector2(120f, 60f));

            previewText = UIFactory.CreateHeading("Preview", p.transform, "", 40, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -290f), new Vector2(780f, 56f));
            popupError = UIFactory.CreateText("PopupError", p.transform, "", 26, new Color(1f, 0.55f, 0.45f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -340f), new Vector2(780f, 34f));

            UIFactory.CreateButton("Confirm", p.transform, "BUY", new Vector2(0.5f, 0f), new Vector2(-200f, 56f),
                new Vector2(340f, 76f), UIFactory.Olive, ConfirmBuy, 36);
            UIFactory.CreateButton("Cancel", p.transform, "CANCEL", new Vector2(0.5f, 0f), new Vector2(200f, 56f),
                new Vector2(340f, 76f), UIFactory.DarkButton, ClosePopup, 32);
            popup.SetActive(false);
        }

        // ================================================================== dialog / buying

        const float CharDelay = 0.018f;
        static readonly WaitForSeconds CharWait = new WaitForSeconds(CharDelay);

        /// <summary>
        /// Shows a line with the typewriter. The camera cuts to the speaker's face (blend = 0) unless moveCamera is false
        /// (the over-the-shoulder shot stays while the kilo box is open).
        /// </summary>
        void Say(Speaker who, string line, float blend = 0f, bool moveCamera = true)
        {
            speakerText.text = who == Speaker.Uncle ? "UNCLE FUMY" : BoyName;
            if (moveCamera) shopCam.Show(who == Speaker.Uncle ? ShopShot.UncleFace : ShopShot.BoyFace, blend);

            if (reactionRoutine != null) { StopCoroutine(reactionRoutine); reactionRoutine = null; }
            if (typing != null) StopCoroutine(typing);
            typing = StartCoroutine(Typewriter(line));

            // long Uncle lines get a quick reaction cut to the boy listening halfway through
            if (moveCamera && who == Speaker.Uncle && line.Length > 90)
                reactionRoutine = StartCoroutine(ReactionCut(line.Length / 2));
        }

        IEnumerator SayAndWait(Speaker who, string line, float blend, float hold)
        {
            Say(who, line, blend);
            while (typing != null) yield return null;
            yield return new WaitForSeconds(hold);
        }

        IEnumerator ReactionCut(int atChar)
        {
            while (typing != null && bodyText.text.Length < atChar) yield return null;
            if (typing == null) { reactionRoutine = null; yield break; }
            shopCam.Show(ShopShot.BoyFace, 0f);
            if (cheerOnReactionCut) boyHappy = true; // in sync with the cut
            yield return new WaitForSeconds(0.9f);
            shopCam.Show(ShopShot.UncleFace, 0f);
            reactionRoutine = null;
        }

        IEnumerator Typewriter(string line)
        {
            bodyText.text = "";
            int spoken = 0;
            for (int i = 1; i <= line.Length; i++)
            {
                bodyText.text = line.Substring(0, i);
                // talking voice: every 2nd letter says a tiny vowel (spaces and punctuation are silent)
                char ch = line[i - 1];
                if (char.IsLetter(ch) && spoken++ % 2 == 0) UISfx.Voice(ch, Random.Range(0.92f, 1.12f));
                yield return CharWait;
            }
            typing = null;
        }

        void OpenPopup()
        {
            if (leaving) return;
            UISfx.Pop();
            popup.SetActive(true);
            dialogButtons.SetActive(false);
            kgField.text = "1";
            popupError.text = "";
            RefreshPreview();
            kgField.Select();
            kgField.ActivateInputField();
            Say(Speaker.Uncle, "How many kilos, my friend? Type a number.", 0f, false);
            shopCam.Show(ShopShot.OverShoulder, ShotBlend); // Shot 4: over the boy's shoulder while he chooses
        }

        void ClosePopup()
        {
            popup.SetActive(false);
            dialogButtons.SetActive(true);
            Say(Speaker.Uncle, "No problem, take your time! Fresh tomatoes are always here.", ShotBlend);
        }

        int ReadKg()
        {
            return int.TryParse(kgField.text, out int kg) ? kg : 0;
        }

        void RefreshPreview()
        {
            int kg = ReadKg();
            if (kg >= 1 && kg <= ShopSystem.MaxKg)
                previewText.text = $"{ShopSystem.TomatoesFor(kg)} tomatoes   =   ${ShopSystem.CostFor(kg)}";
            else
                previewText.text = "";
            popupError.text = "";
        }

        void ConfirmBuy()
        {
            if (leaving) return;
            int kg = ReadKg();
            var result = ShopSystem.TryBuy(kg);
            switch (result)
            {
                case ShopSystem.BuyResult.BadAmount:
                    popupError.text = $"Type a whole number from 1 to {ShopSystem.MaxKg}.";
                    UISfx.Pop();
                    break;

                case ShopSystem.BuyResult.NotEnoughCash:
                    popup.SetActive(false);
                    dialogButtons.SetActive(true);
                    mood = Mood.Sad;
                    moodUntil = Time.time + 2.4f;
                    UISfx.Pop();
                    Say(Speaker.Uncle, $"Oh no... {kg} kilos cost ${ShopSystem.CostFor(kg)}, but you only have {CashSystem.Money(CashSystem.Wallet)}. " +
                        "Win some matches, earn more cash and come back!", ShotBlend);
                    break;

                default:
                    popup.SetActive(false);
                    dialogButtons.SetActive(false);
                    leaving = true;
                    mood = Mood.Happy;     // Uncle cheers (arms up, hop)...
                    moodUntil = Time.time + 2.6f;
                    cheerOnReactionCut = true; // ...the boy starts cheering when the camera cuts to him
                    UISfx.Ding(1.2f);
                    RefreshStock();
                    StartCoroutine(AfterPurchase(kg));
                    break;
            }
        }

        IEnumerator AfterPurchase(int kg)
        {
            yield return SayAndWait(Speaker.Uncle, $"Perfetto! Here are your {ShopSystem.TomatoesFor(kg)} tomatoes for ${ShopSystem.CostFor(kg)}. " +
                "They will be waiting for you at the start of your next match. Go, make the street red!", ShotBlend, 0.8f);
            boyHappy = false;               // calm again for his thank-you
            cheerOnReactionCut = false;
            player.Root.position = boySpot;
            yield return SayAndWait(Speaker.Boy, BoyThanks, 0f, 0.7f);
            yield return Exit(true);
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            popup.SetActive(false);
            dialogButtons.SetActive(false);
            mood = Mood.Wave;
            moodUntil = Time.time + 1.5f;
            StartCoroutine(LeaveRoutine());
        }

        IEnumerator LeaveRoutine()
        {
            yield return SayAndWait(Speaker.Uncle, "Goodbye, my friend! Come back soon!", ShotBlend, 0.6f);
            yield return Exit(false);
        }

        void RefreshStock() => stockText.text = ShopSystem.Stock.ToString("N0");

        // ================================================================== update

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var touch = Touchscreen.current;
            bool tap = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                       || (kb != null && kb.spaceKey.wasPressedThisFrame)
                       || (touch != null && touch.primaryTouch.press.wasPressedThisFrame);

            if (tap && phase == Phase.Intro) SkipIntro();
            else if (tap && phase == Phase.Exit) LoadExitScene();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // testing aid: F1 gives you $10
            if (kb != null && kb.f1Key.wasPressedThisFrame)
            {
                CashSystem.Add(10);
                UISfx.Ding(1.5f);
            }
#endif
            if (kb != null && kb.escapeKey.wasPressedThisFrame && phase == Phase.Dialog && !leaving)
            {
                if (popup != null && popup.activeSelf) ClosePopup();
                else Leave();
            }

            Animate();
        }

        void LateUpdate()
        {
            if (shopCam != null) shopCam.Tick(Time.deltaTime);
        }

        void Animate()
        {
            float t = Time.time;
            if (mood != Mood.Idle && t > moodUntil) mood = Mood.Idle;

            if (player != null)
            {
                // you breathe, and swing arms and legs while walking
                if (!player.IsRigged) player.Torso.localScale = player.TorsoBaseScale * (1f + Mathf.Sin(t * 2f) * 0.012f);
                float swing = Mathf.Sin(walkPhase) * 32f * walkAmount;
                Quaternion boyArmL, boyArmR;
                if (boyHappy)
                {
                    // both arms up and little hops at the counter
                    if (player.IsRigged)
                    {
                        // game character: arm X rotation, 0 = down, -180 = up
                        boyArmR = Quaternion.Euler(-165f + Mathf.Sin(t * 8f) * 10f, 0f, 0f);
                        boyArmL = Quaternion.Euler(-165f - Mathf.Sin(t * 8f) * 10f, 0f, 0f);
                    }
                    else
                    {
                        boyArmR = Quaternion.Euler(0f, 0f, 160f + Mathf.Sin(t * 8f) * 10f);
                        boyArmL = Quaternion.Euler(0f, 0f, -160f - Mathf.Sin(t * 8f) * 10f);
                    }
                    player.Root.position = boySpot + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 7f)) * 0.15f);
                }
                else
                {
                    float arm = swing * (bag != null && bag.activeSelf ? 0.25f : 0.8f);
                    boyArmL = Quaternion.Euler(-arm, 0f, 0f);
                    boyArmR = Quaternion.Euler(arm, 0f, 0f);
                }
                player.ArmL.localRotation = Quaternion.Slerp(player.ArmL.localRotation, player.ArmLRest * boyArmL, Time.deltaTime * 16f);
                player.ArmR.localRotation = Quaternion.Slerp(player.ArmR.localRotation, player.ArmRRest * boyArmR, Time.deltaTime * 16f);
                if (player.IsRigged)
                {
                    if (player.LegL != null) player.LegL.localRotation = player.LegLRest * Quaternion.Euler(swing, 0f, 0f);
                    if (player.LegR != null) player.LegR.localRotation = player.LegRRest * Quaternion.Euler(-swing, 0f, 0f);
                }
                else if (legParts != null)
                {
                    SwingLeg(0, swing);
                    SwingLeg(1, swing);
                    SwingLeg(2, -swing);
                    SwingLeg(3, -swing);
                }
            }

            if (uncle == null) return;

            float breathe = 1f + Mathf.Sin(t * 1.7f) * 0.018f;
            uncle.Torso.localScale = new Vector3(uncle.TorsoBaseScale.x, uncle.TorsoBaseScale.y * breathe, uncle.TorsoBaseScale.z);

            // Uncle Fumy turns to face the boy once he is there (your scene rotation before that)
            Quaternion face = player != null && player.Root.gameObject.activeSelf
                ? Quaternion.LookRotation(Flat(player.Root.position - uncle.Root.position))
                : uncleBaseRot;
            uncle.Root.rotation = Quaternion.Slerp(uncle.Root.rotation, face, Time.deltaTime * 3f);

            Quaternion armR = Quaternion.identity, armL = Quaternion.identity, head = Quaternion.identity;
            Vector3 rootPos = uncleBasePos;

            switch (mood)
            {
                case Mood.Wave:
                    // right arm up, waving side to side
                    armR = Quaternion.Euler(0f, 0f, 150f + Mathf.Sin(t * 9f) * 22f);
                    head = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 4f);
                    break;
                case Mood.Happy:
                    // both arms up and a little hop
                    armR = Quaternion.Euler(0f, 0f, 160f + Mathf.Sin(t * 8f) * 10f);
                    armL = Quaternion.Euler(0f, 0f, -160f - Mathf.Sin(t * 8f) * 10f);
                    rootPos.y = uncleBasePos.y + Mathf.Abs(Mathf.Sin(t * 7f)) * 0.18f;
                    break;
                case Mood.Sad:
                    // shakes his head, arms hanging
                    head = Quaternion.Euler(8f, Mathf.Sin(t * 10f) * 22f, 0f);
                    break;
                default:
                    armR = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 3f);
                    armL = Quaternion.Euler(0f, 0f, -Mathf.Sin(t * 1.3f) * 3f);
                    head = Quaternion.Euler(0f, Mathf.Sin(t * 0.8f) * 6f, 0f);
                    break;
            }

            uncle.ArmR.localRotation = Quaternion.Slerp(uncle.ArmR.localRotation, armR, Time.deltaTime * 12f);
            uncle.ArmL.localRotation = Quaternion.Slerp(uncle.ArmL.localRotation, armL, Time.deltaTime * 12f);
            uncle.Head.localRotation = Quaternion.Slerp(uncle.Head.localRotation, head, Time.deltaTime * 10f);
            uncle.Root.localPosition = rootPos;
        }
    }
}
