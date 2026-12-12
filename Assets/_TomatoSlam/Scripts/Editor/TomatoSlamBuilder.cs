using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Generates the whole playable project: folders, materials, prefabs, the Arena and Main Menu scenes,
    /// build settings and landscape player settings. Safe to run again: it overwrites generated assets.
    /// Menu: Tomato Slam > Build Everything.
    /// </summary>
    public static class TomatoSlamBuilder
    {
        public const string Root = "Assets/_TomatoSlam";
        const string MaterialDir = Root + "/Art/Materials";
        const string MeshDir = Root + "/Art/Meshes";
        const string TextureDir = Root + "/Art/Textures";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        public const string ArenaScenePath = SceneDir + "/Arena.unity";
        public const string MenuScenePath = SceneDir + "/MainMenu.unity";
        /// <summary>The loading screen: first scene of the build, before the main menu.</summary>
        public const string SplashScenePath = SceneDir + "/Loading.unity";

        static readonly Color SkyColor = new Color(0.56f, 0.77f, 0.91f);

        static Shader litShader;
        static Shader unlitShader;

        // Shared palette for all static scenery: the whole environment of a scene becomes 1 mesh + 1 material.
        static MeshBaker.Palette envPalette;
        static Material envPaletteMaterial;

        class Mats
        {
            public Material Cloth, Pants, Skin, Hair, Eyes, Shoes, TeamBand;
            public Material Tomato, Stem, Splat;
            public Material Cobble, Curb, WallA, WallB, WallC, Roof, Window, Shutter, Door;
            public Material Wood, WoodDark, Stone, Water, Leaves;
            public Material FlagRed, FlagYellow, FlagBlue, FlagWhite, Rope;
            public Material Trajectory, Marker;
        }

        // ------------------------------------------------------------------ menu

        // (menu hidden) [MenuItem("Tomato Slam/Build Everything", priority = 0)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            litShader = Shader.Find("Universal Render Pipeline/Lit");
            unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (litShader == null || unlitShader == null)
            {
                EditorUtility.DisplayDialog("Tomato Slam", "URP shaders not found. This project needs the Universal Render Pipeline.", "OK");
                return;
            }

            try
            {
                Progress("Creating folders", 0.05f);
                CreateFolders();

                Progress("Creating materials", 0.15f);
                var m = CreateMaterials();
                CreateEnvironmentPalette(m);

                Progress("Building prefabs", 0.3f);
                var tomato = BuildTomatoPrefab(m);
                var crate = BuildCratePrefab(m);
                var fighter = BuildFighterPrefab(m, tomato);

                Progress("Building Arena scene", 0.5f);
                BuildArenaScene(m, fighter, crate);

                Progress("Building Splash scene", 0.75f);
                BuildSplashScene();

                Progress("Building Main Menu scene", 0.8f);
                BuildMenuScene(m, fighter, crate);

                Progress("Project settings", 0.95f);
                ConfigureBuildSettings();

                // Online: build NetFighter / NetMatch prefabs when Photon Fusion is imported (lives in Network/Editor).
                var netBuilder = System.Type.GetType("TomatoSlam.Net.NetPrefabBuilder, Assembly-CSharp-Editor");
                if (netBuilder != null)
                {
                    Progress("Building network prefabs", 0.95f);
                    netBuilder.GetMethod("Build")?.Invoke(null, null);
                }
                ConfigurePlayerSettings();
                SplashSetup.Apply(); // static launch splash (Tomato Slam logo on the Spanish street)

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.OpenScene(MenuScenePath);
            Debug.Log("[Tomato Slam] Build complete. Press Play in the MainMenu scene, or open Arena to jump straight into a match.");
        }

        // (menu hidden) [MenuItem("Tomato Slam/Open Main Menu Scene", priority = 20)]
        static void OpenMenu() => OpenScene(MenuScenePath);

        // (menu hidden) [MenuItem("Tomato Slam/Open Arena Scene", priority = 21)]
        static void OpenArena() => OpenScene(ArenaScenePath);

        static void OpenScene(string path)
        {
            if (!File.Exists(path))
            {
                EditorUtility.DisplayDialog("Tomato Slam", "Scene not built yet. Run Tomato Slam > Build Everything first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path);
        }

        static void Progress(string info, float t) => EditorUtility.DisplayProgressBar("Tomato Slam", info, t);

        // ------------------------------------------------------------------ folders

        static void CreateFolders()
        {
            string[] folders =
            {
                Root,
                Root + "/Art", Root + "/Art/Materials", Root + "/Art/Meshes", Root + "/Art/Models", Root + "/Art/Textures",
                Root + "/Audio", Root + "/Audio/Music", Root + "/Audio/SFX", Root + "/Audio/SFX/Splash",
                Root + "/Prefabs", Root + "/Scenes", Root + "/Settings"
            };
            foreach (var f in folders) EnsureFolder(f);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        // ------------------------------------------------------------------ materials

        static Mats CreateMaterials()
        {
            return new Mats
            {
                Cloth = Mat("Cloth_White", new Color(0.97f, 0.96f, 0.93f), 0.1f),
                Pants = Mat("Pants_Navy", new Color(0.17f, 0.23f, 0.33f), 0.15f),
                Skin = Mat("Skin", new Color(0.88f, 0.67f, 0.51f), 0.3f),
                Hair = Mat("Hair", new Color(0.16f, 0.11f, 0.08f), 0.25f),
                Eyes = Mat("Eyes", new Color(0.1f, 0.07f, 0.05f), 0.6f),
                Shoes = Mat("Shoes", new Color(0.92f, 0.9f, 0.86f), 0.2f),
                TeamBand = Mat("TeamBand", Color.white, 0.2f),

                Tomato = Mat("Tomato", new Color(0.84f, 0.18f, 0.12f), 0.65f),
                Stem = Mat("Tomato_Stem", new Color(0.24f, 0.54f, 0.23f), 0.3f),
                Splat = Mat("Tomato_Splat", new Color(0.72f, 0.12f, 0.07f), 0.55f),

                Cobble = Mat("Ground_Cobble", new Color(0.8f, 0.7f, 0.54f), 0.15f),
                Curb = Mat("Curb", new Color(0.68f, 0.6f, 0.48f), 0.1f),
                WallA = Mat("Wall_White", new Color(0.95f, 0.92f, 0.86f), 0.05f),
                WallB = Mat("Wall_Cream", new Color(0.92f, 0.81f, 0.62f), 0.05f),
                WallC = Mat("Wall_Sand", new Color(0.89f, 0.74f, 0.58f), 0.05f),
                Roof = Mat("Roof_Terracotta", new Color(0.77f, 0.4f, 0.25f), 0.15f),
                Window = Mat("Window", new Color(0.18f, 0.23f, 0.29f), 0.75f),
                Shutter = Mat("Shutter_Green", new Color(0.25f, 0.49f, 0.29f), 0.25f),
                Door = Mat("Door_Wood", new Color(0.35f, 0.23f, 0.15f), 0.2f),

                Wood = Mat("Wood", new Color(0.6f, 0.42f, 0.23f), 0.15f),
                WoodDark = Mat("Wood_Dark", new Color(0.43f, 0.29f, 0.15f), 0.15f),
                Stone = Mat("Stone", new Color(0.75f, 0.73f, 0.68f), 0.1f),
                Water = Mat("Water", new Color(0.4f, 0.67f, 0.82f), 0.92f),
                Leaves = Mat("Leaves", new Color(0.3f, 0.55f, 0.27f), 0.2f),

                FlagRed = Mat("Flag_Red", new Color(0.84f, 0.18f, 0.12f), 0.2f),
                FlagYellow = Mat("Flag_Yellow", new Color(0.95f, 0.72f, 0.02f), 0.2f),
                FlagBlue = Mat("Flag_Blue", new Color(0.18f, 0.44f, 0.86f), 0.2f),
                FlagWhite = Mat("Flag_White", new Color(0.97f, 0.96f, 0.93f), 0.2f),
                Rope = Mat("Rope", new Color(0.35f, 0.23f, 0.15f), 0.1f),

                Trajectory = Mat("Trajectory_Line", Color.white, 0f, unlitShader),
                Marker = Mat("Landing_Marker", new Color(1f, 0.82f, 0.25f), 0f, unlitShader),
            };
        }

        /// <summary>Every opaque coloured material gets a slot in one shared palette texture.</summary>
        static void CreateEnvironmentPalette(Mats m)
        {
            envPalette = new MeshBaker.Palette();
            foreach (var field in typeof(Mats).GetFields())
            {
                if (field.GetValue(m) is Material mat && MeshBaker.CanBake(mat)) envPalette.SlotFor(mat);
            }
            envPaletteMaterial = MeshBaker.CreatePaletteMaterial(envPalette,
                TextureDir + "/Environment_Palette.asset", MaterialDir + "/Environment_Palette.mat", litShader);
        }

        static Material Mat(string name, Color color, float smoothness, Shader shader = null)
        {
            shader = shader != null ? shader : litShader;
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GroundPaintMaterial()
        {
            var mat = Mat("Ground_TomatoPaint", new Color(0.74f, 0.08f, 0.03f), 0.88f);
            GroundPaint.MakeTransparent(mat);
            // Keep the normal-map + instancing shader variants in builds: the bubbly tomato pools use them.
            mat.EnableKeyword("_NORMALMAP");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material FloodMaterial()
        {
            var mat = Mat("Flood_TomatoJuice", Color.white, 0.95f);
            GroundPaint.MakeTransparent(mat);
            mat.EnableKeyword("_NORMALMAP");
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ primitives

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale,
            Material mat, bool keepCollider, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var col = go.GetComponent<Collider>();
            if (!keepCollider)
            {
                Object.DestroyImmediate(col);
            }
            else if (type == PrimitiveType.Cylinder)
            {
                // The default capsule collider is wrong for flat/wide cylinders.
                Object.DestroyImmediate(col);
                go.AddComponent<MeshCollider>();
            }
            return go;
        }

        static GameObject Group(string name, Transform parent, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        /// <summary>Every AudioClip in a folder (sorted by name).</summary>
        static AudioClip[] LoadClips(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new AudioClip[0];
            var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
            var paths = new System.Collections.Generic.List<string>();
            foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
            paths.Sort();
            var clips = new System.Collections.Generic.List<AudioClip>();
            foreach (var p in paths)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c != null) clips.Add(c);
            }
            if (clips.Count == 0)
                Debug.Log("[Tomato Slam] No splash sounds found. Put .wav/.mp3/.ogg files in " + folder + " and run Build Everything.");
            return clips.ToArray();
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ prefabs

        static Tomato BuildTomatoPrefab(Mats m)
        {
            var go = Prim(PrimitiveType.Sphere, "Tomato", null, Vector3.zero, Vector3.one * 0.22f, m.Tomato, true);
            Prim(PrimitiveType.Cylinder, "Stem", go.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.3f, 0.08f, 0.3f), m.Stem, false);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Tomato + stem -> one mesh, drawn GPU-instanced (all flying tomatoes = 1 draw call).
            var tomatoPalette = new MeshBaker.Palette();
            var tomatoMesh = MeshBaker.BakeStatic(go.transform, tomatoPalette, MeshDir + "/Tomato.asset");
            var tomatoMat = MeshBaker.CreatePaletteMaterial(tomatoPalette,
                TextureDir + "/Tomato_Palette.asset", MaterialDir + "/Tomato_Palette.mat", litShader);
            MeshBaker.PruneEmpty(go.transform);
            go.AddComponent<InstancedMember>().Set(tomatoMesh, tomatoMat, true);

            var tomatoComp = go.AddComponent<Tomato>();
            tomatoComp.Configure(m.Splat);
            tomatoComp.ConfigureSounds(LoadClips(Root + "/Audio/SFX/Splash"));
            return SavePrefab(go, "Tomato").GetComponent<Tomato>();
        }

        static GameObject BuildCratePrefab(Mats m)
        {
            var root = new GameObject("TomatoCrate");
            Prim(PrimitiveType.Cube, "Box", root.transform, new Vector3(0f, 0.35f, 0f), new Vector3(1.3f, 0.7f, 0.9f), m.Wood, false);
            for (int side = -1; side <= 1; side += 2)
            {
                Prim(PrimitiveType.Cube, "SlatTop", root.transform, new Vector3(0f, 0.55f, 0.455f * side), new Vector3(1.32f, 0.08f, 0.02f), m.WoodDark, false);
                Prim(PrimitiveType.Cube, "SlatLow", root.transform, new Vector3(0f, 0.18f, 0.455f * side), new Vector3(1.32f, 0.08f, 0.02f), m.WoodDark, false);
            }
            for (int i = 0; i < 10; i++)
            {
                float x = -0.48f + (i % 5) * 0.24f;
                float z = i < 5 ? -0.17f : 0.17f;
                Prim(PrimitiveType.Sphere, "Tomato", root.transform, new Vector3(x, 0.78f, z), Vector3.one * 0.24f, m.Tomato, false);
            }

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(1.3f, 0.9f, 0.9f);
            root.AddComponent<TomatoCrate>();
            return SavePrefab(root, "TomatoCrate");
        }

        /// <summary>
        /// The blocky dummy, built from primitives on simple pivots (torso, head, shoulders, hips)
        /// so BlockyAnimator can swing the limbs Roblox-style. No skeleton or animation clips.
        /// </summary>
        static GameObject BuildFighterPrefab(Mats m, Tomato tomatoPrefab)
        {
            var root = new GameObject("Fighter");

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.04f;
            cc.slopeLimit = 45f;

            // Visual > Torso (pivot at the hips) > Head (neck), ArmL/ArmR (shoulders); Visual > LegL/LegR (hips)
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Transform torso = Pivot("Torso", visual, new Vector3(0f, 0.84f, 0f));
            Transform head = Pivot("Head", torso, new Vector3(0f, 1.58f, 0f));
            Transform armL = Pivot("ArmL", torso, new Vector3(-0.34f, 1.5f, 0f));
            Transform armR = Pivot("ArmR", torso, new Vector3(0.34f, 1.5f, 0f));
            Transform legL = Pivot("LegL", visual, new Vector3(-0.11f, 0.84f, 0f));
            Transform legR = Pivot("LegR", visual, new Vector3(0.11f, 0.84f, 0f));

            Renderer wristL = null, wristR = null, sleeveL = null, sleeveR = null;
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Transform arm = s < 0 ? armL : armR;
                Transform leg = s < 0 ? legL : legR;

                Prim(PrimitiveType.Cube, "Leg" + side, leg, Local(leg, new Vector3(0.11f * s, 0.44f, 0f)), new Vector3(0.16f, 0.8f, 0.18f), m.Pants, false);
                Prim(PrimitiveType.Cube, "Shoe" + side, leg, Local(leg, new Vector3(0.11f * s, 0.05f, 0.04f)), new Vector3(0.18f, 0.1f, 0.28f), m.Shoes, false);

                var sleeve = Prim(PrimitiveType.Capsule, "Sleeve" + side, arm, Local(arm, new Vector3(0.36f * s, 1.2f, 0f)), new Vector3(0.15f, 0.32f, 0.15f), m.Cloth, false, new Vector3(0f, 0f, 8f * s));
                Prim(PrimitiveType.Sphere, "Hand" + side, arm, Local(arm, new Vector3(0.4f * s, 0.86f, 0f)), Vector3.one * 0.14f, m.Skin, false);
                var wrist = Prim(PrimitiveType.Cylinder, "Wristband" + side, arm, Local(arm, new Vector3(0.395f * s, 0.95f, 0f)), new Vector3(0.15f, 0.03f, 0.15f), m.TeamBand, false);

                Prim(PrimitiveType.Sphere, "Eye" + side, head, Local(head, new Vector3(0.07f * s, 1.8f, 0.16f)), Vector3.one * 0.05f, m.Eyes, false);

                if (s < 0) { sleeveL = sleeve.GetComponent<Renderer>(); wristL = wrist.GetComponent<Renderer>(); }
                else { sleeveR = sleeve.GetComponent<Renderer>(); wristR = wrist.GetComponent<Renderer>(); }
            }

            var shirt = Prim(PrimitiveType.Capsule, "Shirt", torso, Local(torso, new Vector3(0f, 1.17f, 0f)), new Vector3(0.56f, 0.4f, 0.36f), m.Cloth, false);
            Prim(PrimitiveType.Sphere, "HeadBall", head, Local(head, new Vector3(0f, 1.78f, 0f)), Vector3.one * 0.34f, m.Skin, false);
            Prim(PrimitiveType.Sphere, "Hair", head, Local(head, new Vector3(0f, 1.86f, -0.025f)), new Vector3(0.36f, 0.22f, 0.36f), m.Hair, false);
            var headband = Prim(PrimitiveType.Cylinder, "Headband", head, Local(head, new Vector3(0f, 1.85f, 0f)), new Vector3(0.355f, 0.035f, 0.355f), m.TeamBand, false);

            // The tomato leaves from the right hand, so it follows the throwing arm.
            Transform throwPoint = new GameObject("ThrowPoint").transform;
            throwPoint.SetParent(armR, false);
            throwPoint.localPosition = Local(armR, new Vector3(0.4f, 0.86f, 0f));

            var marker = Prim(PrimitiveType.Cylinder, "LandingMarker", root.transform, Vector3.zero, new Vector3(0.55f, 0.01f, 0.55f), m.Marker, false);
            marker.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            marker.SetActive(false);

            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.045f;
            line.sharedMaterial = m.Trajectory;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            line.positionCount = 0;
            line.enabled = false;

            // All body parts -> ONE skinned mesh bound to the pivots, ONE palette material (1 draw call per fighter).
            var fighterPalette = new MeshBaker.Palette();
            int clothSlot = fighterPalette.SlotFor(m.Cloth);
            int teamSlot = fighterPalette.SlotFor(m.TeamBand);
            Transform[] bones = { visual, torso, head, armL, armR, legL, legR };
            var body = MeshBaker.BakeSkinned(root.transform, visual, bones, visual.GetComponentsInChildren<MeshRenderer>(true),
                fighterPalette, null, MeshDir + "/Fighter_Body.asset");
            var fighterMat = MeshBaker.CreatePaletteMaterial(fighterPalette,
                TextureDir + "/Fighter_Palette.asset", MaterialDir + "/Fighter_Palette.mat", litShader);
            body.sharedMaterial = fighterMat;
            var palette = root.AddComponent<PaletteRenderer>();
            palette.Configure(body, fighterMat, fighterPalette.Colors.ToArray());

            var member = root.AddComponent<TeamMember>();
            member.SetTeamRenderers(new Renderer[0]);
            member.ConfigurePalette(palette, teamSlot);
            root.AddComponent<CharacterMotor>();

            var health = root.AddComponent<RednessHealth>();
            health.Configure(new Renderer[0], visual, m.Splat);
            health.ConfigurePalette(palette, clothSlot);
            // Splats stick to the torso so they move with it; the whole body tips over when out.
            health.ConfigureRig(torso, new Vector2(0.85f, 1.55f), new Vector2(0.27f, 0.18f), true);

            root.AddComponent<TomatoThrower>().Configure(tomatoPrefab, throwPoint);
            root.AddComponent<TrajectoryPreview>().Configure(marker.transform);
            root.AddComponent<BlockyAnimator>().Configure(torso, head, armL, armR, legL, legR);

            root.AddComponent<PlayerController>().enabled = false;
            root.AddComponent<BotBrain>().enabled = false;

            return SavePrefab(root, "Fighter");
        }

        /// <summary>An empty pivot at a fighter-space position.</summary>
        static Transform Pivot(string name, Transform parent, Vector3 fighterSpacePosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = parent.root.TransformPoint(fighterSpacePosition);
            return t;
        }

        /// <summary>Converts a fighter-space position to the pivot's local space (all pivots are unrotated and unscaled).</summary>
        static Vector3 Local(Transform pivot, Vector3 fighterSpacePosition) =>
            pivot.InverseTransformPoint(pivot.root.TransformPoint(fighterSpacePosition));

        // ------------------------------------------------------------------ scenes

        static void SetupLighting()
        {
            var sun = new GameObject("Sun");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.4f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            RenderSettings.sun = light;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.75f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.7f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.38f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyColor;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 170f;
        }

        static Camera CreateCamera(Vector3 position, Vector3 euler)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250f;
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
            return cam;
        }

        static void BuildArenaScene(Mats m, GameObject fighterPrefab, GameObject cratePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();

            Transform env = new GameObject("Environment").transform;
            Prim(PrimitiveType.Cube, "Ground", env, new Vector3(0f, -0.5f, 0f), new Vector3(64f, 1f, 90f), m.Cobble, true);
            BuildBuildings(env, m);
            BuildProps(env, m);
            BuildBunting(env, m);
            MarkStatic(env);

            // Spawns with coloured pads
            Transform spawnRoot = new GameObject("SpawnPoints").transform;
            var blue = MakeSpawns(spawnRoot, "Blue", -25f, 0f, m.FlagBlue);
            var yellow = MakeSpawns(spawnRoot, "Yellow", 25f, 180f, m.FlagYellow);

            // Tomato crates
            Transform crates = new GameObject("TomatoCrates").transform;
            PlaceCrate(cratePrefab, crates, new Vector3(0f, 0f, -28.5f), 0f);
            PlaceCrate(cratePrefab, crates, new Vector3(0f, 0f, 28.5f), 0f);
            PlaceCrate(cratePrefab, crates, new Vector3(5.2f, 0f, -14f), 90f);
            PlaceCrate(cratePrefab, crates, new Vector3(-5.2f, 0f, 14f), 90f);
            PlaceCrate(cratePrefab, crates, new Vector3(-14.5f, 0f, 0f), 90f);
            PlaceCrate(cratePrefab, crates, new Vector3(14.5f, 0f, 0f), 90f);

            // Batching: all scenery, spawn pads and crates -> 1 mesh, 1 material.
            var merged = MeshBaker.MergeStatic("Environment_Merged", new[] { env, spawnRoot, crates }, envPalette, envPaletteMaterial,
                MeshDir + "/Arena_Environment.asset");
            // Runtime palette copy so the street can turn red during a round without touching the asset.
            var streetPalette = merged.AddComponent<PaletteRenderer>();
            streetPalette.Configure(merged.GetComponent<MeshRenderer>(), envPaletteMaterial, envPalette.Colors.ToArray());
            MeshBaker.PruneEmpty(env);
            MeshBaker.PruneEmpty(crates);

            var cam = CreateCamera(new Vector3(1f, 3f, -30f), new Vector3(8f, 0f, 0f));
            cam.gameObject.AddComponent<OverShoulderCamera>();

            var systems = new GameObject("GameSystems");
            systems.AddComponent<MatchManager>().Configure(fighterPrefab.GetComponent<TeamMember>(), blue, yellow);
            new GameObject("HUD").AddComponent<HUD>();

            // Street paint layer: missed tomatoes stain the ground and it fills up over the match.
            var paint = new GameObject("GroundPaint");
            paint.transform.position = Vector3.zero;
            paint.AddComponent<GroundPaint>().Configure(new Vector2(64f, 90f), GroundPaintMaterial());

            // Rising tomato-juice flood between the walls: slows fighters, depth = difficulty level.
            var flood = new GameObject("TomatoFlood");
            flood.transform.position = Vector3.zero;
            var floodComp = flood.AddComponent<TomatoFlood>();
            floodComp.Configure(new Vector2(64f, 90f), FloodMaterial());
            floodComp.ConfigureStreet(streetPalette, new[] { envPalette.SlotFor(m.Cobble), envPalette.SlotFor(m.Curb) });

            EditorSceneManager.SaveScene(scene, ArenaScenePath);
        }

        /// <summary>Animated "Tomato Slam" splash (first scene of the build), then the main menu.</summary>
        static void BuildSplashScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = CreateCamera(new Vector3(0f, 1f, -10f), Vector3.zero);
            cam.backgroundColor = new Color(0.08f, 0.02f, 0.01f);
            new GameObject("Loading").AddComponent<SplashScreen>();
            EditorSceneManager.SaveScene(scene, SplashScenePath);
        }

        static void BuildMenuScene(Mats m, GameObject fighterPrefab, GameObject cratePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();

            Transform env = new GameObject("Environment").transform;
            Prim(PrimitiveType.Cube, "Ground", env, new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), m.Cobble, true);
            Building(env, "Backdrop", new Vector3(-14f, 0f, 4f), new Vector3(14f, 0f, 10f), 9f, m.WallB, m, Vector3.back);
            Bunting(env, m, new Vector3(-10f, 6.5f, 3.8f), new Vector3(10f, 6.5f, 3.8f), 1f);
            Cart(env, m, new Vector3(-4.6f, 0f, 2.2f), 20f);

            // Splatted cobbles for flavour
            Vector3[] splats = { new Vector3(0.8f, 0f, -0.6f), new Vector3(2.6f, 0f, 0.8f), new Vector3(-0.4f, 0f, 1.4f), new Vector3(3.4f, 0f, -1.2f) };
            foreach (var s in splats)
            {
                var g = Prim(PrimitiveType.Cylinder, "GroundSplat", env, s + Vector3.up * 0.01f, new Vector3(0.9f, 0.004f, 0.7f), m.Splat, false);
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            MarkStatic(env);

            var crate = (GameObject)PrefabUtility.InstantiatePrefab(cratePrefab);
            crate.transform.SetPositionAndRotation(new Vector3(0.2f, 0f, 0.8f), Quaternion.Euler(0f, 18f, 0f));

            var fighter = (GameObject)PrefabUtility.InstantiatePrefab(fighterPrefab);
            fighter.name = "DisplayFighter";
            fighter.transform.SetPositionAndRotation(new Vector3(2.1f, 0f, 0f), Quaternion.Euler(0f, 205f, 0f));

            MeshBaker.MergeStatic("Environment_Merged", new[] { env, crate.transform }, envPalette, envPaletteMaterial,
                MeshDir + "/Menu_Environment.asset");
            MeshBaker.PruneEmpty(env);
            MeshBaker.PruneEmpty(crate.transform);

            CreateCamera(new Vector3(0f, 1.7f, -5.2f), new Vector3(6f, 0f, 0f));
            new GameObject("MainMenu").AddComponent<MainMenu>();

            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        static Transform[] MakeSpawns(Transform parent, string team, float z, float yaw, Material padMaterial)
        {
            float[] xs = { -4.5f, -1.5f, 1.5f, 4.5f };
            var result = new Transform[xs.Length];
            for (int i = 0; i < xs.Length; i++)
            {
                var spawn = new GameObject($"{team}Spawn_{i + 1}").transform;
                spawn.SetParent(parent, false);
                spawn.SetPositionAndRotation(new Vector3(xs[i], 0.05f, z), Quaternion.Euler(0f, yaw, 0f));
                var pad = Prim(PrimitiveType.Cylinder, "Pad", spawn, new Vector3(0f, -0.04f, 0f), new Vector3(1.2f, 0.01f, 1.2f), padMaterial, false);
                pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                result[i] = spawn;
            }
            return result;
        }

        static void PlaceCrate(GameObject prefab, Transform parent, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        static void MarkStatic(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        // ------------------------------------------------------------------ arena layout
        // Street runs along Z (Blue spawns at -Z, Yellow at +Z). Street is x -7..7, the central plaza x -18..18 for z -9..9.

        static void BuildBuildings(Transform env, Mats m)
        {
            Transform root = new GameObject("Buildings").transform;
            root.SetParent(env, false);
            Material[] walls = { m.WallA, m.WallB, m.WallC };
            float[] heights = { 9f, 7.5f, 10f, 8f, 9.5f, 7f };
            float[,] segments = { { -42f, -27f }, { -27f, -17f }, { -17f, -9f }, { 9f, 17f }, { 17f, 27f }, { 27f, 42f } };

            for (int i = 0; i < segments.GetLength(0); i++)
            {
                float z0 = segments[i, 0], z1 = segments[i, 1];
                bool touchesPlaza = Mathf.Approximately(z1, -9f) || Mathf.Approximately(z0, 9f);
                Vector3 plazaFacing = z1 <= -9f ? Vector3.forward : Vector3.back;

                if (touchesPlaza)
                {
                    Building(root, $"West_{i}", new Vector3(-22f, 0f, z0), new Vector3(-7f, 0f, z1), heights[i], walls[i % 3], m, Vector3.right, plazaFacing);
                    Building(root, $"East_{i}", new Vector3(7f, 0f, z0), new Vector3(22f, 0f, z1), heights[(i + 3) % 6], walls[(i + 1) % 3], m, Vector3.left, plazaFacing);
                }
                else
                {
                    Building(root, $"West_{i}", new Vector3(-22f, 0f, z0), new Vector3(-7f, 0f, z1), heights[i], walls[i % 3], m, Vector3.right);
                    Building(root, $"East_{i}", new Vector3(7f, 0f, z0), new Vector3(22f, 0f, z1), heights[(i + 3) % 6], walls[(i + 1) % 3], m, Vector3.left);
                }
            }

            Building(root, "Plaza_West", new Vector3(-30f, 0f, -9f), new Vector3(-18f, 0f, 9f), 11f, m.WallA, m, Vector3.right);
            Building(root, "Plaza_East", new Vector3(18f, 0f, -9f), new Vector3(30f, 0f, 9f), 11f, m.WallC, m, Vector3.left);
            Building(root, "South_End", new Vector3(-7f, 0f, -44f), new Vector3(7f, 0f, -32f), 10f, m.WallB, m, Vector3.forward);
            Building(root, "North_End", new Vector3(-7f, 0f, 32f), new Vector3(7f, 0f, 44f), 10f, m.WallB, m, Vector3.back);
        }

        static void Building(Transform parent, string name, Vector3 min, Vector3 max, float height, Material wall, Mats m,
            params Vector3[] facades)
        {
            Transform b = new GameObject(name).transform;
            b.SetParent(parent, false);

            Vector3 size = new Vector3(max.x - min.x, height, max.z - min.z);
            Vector3 center = new Vector3((min.x + max.x) * 0.5f, height * 0.5f, (min.z + max.z) * 0.5f);
            Prim(PrimitiveType.Cube, "Mass", b, center, size, wall, true);
            Prim(PrimitiveType.Cube, "Plinth", b, new Vector3(center.x, 0.3f, center.z), new Vector3(size.x + 0.12f, 0.6f, size.z + 0.12f), m.Curb, false);
            Prim(PrimitiveType.Cube, "Roof", b, new Vector3(center.x, height + 0.2f, center.z), new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f), m.Roof, false);

            foreach (var normal in facades) Facade(b, min, max, height, normal, m);
        }

        static void Facade(Transform b, Vector3 min, Vector3 max, float height, Vector3 n, Mats m)
        {
            bool alongZ = Mathf.Abs(n.x) > 0.5f;
            float uMin = alongZ ? min.z : min.x;
            float uMax = alongZ ? max.z : max.x;
            float plane = n.x > 0.5f ? max.x : n.x < -0.5f ? min.x : n.z > 0.5f ? max.z : min.z;
            Vector3 side = alongZ ? Vector3.forward : Vector3.right;

            int floors = Mathf.Max(1, Mathf.FloorToInt((height - 0.5f) / 2.8f));
            const float spacing = 3f;
            int cols = Mathf.Max(1, Mathf.FloorToInt((uMax - uMin - 1f) / spacing));
            float start = (uMin + uMax) * 0.5f - (cols - 1) * spacing * 0.5f;

            for (int f = 0; f < floors; f++)
            {
                float y = 1.5f + f * 2.8f;
                for (int c = 0; c < cols; c++)
                {
                    float u = start + c * spacing;
                    Vector3 p = alongZ ? new Vector3(plane, y, u) : new Vector3(u, y, plane);

                    if (f == 0 && c % 3 == 1)
                    {
                        Panel(b, "Door", new Vector3(p.x, 1.1f, p.z), 1.2f, 2.2f, n, m.Door);
                        continue;
                    }

                    Panel(b, "Window", p, 1f, 1.4f, n, m.Window);
                    Panel(b, "ShutterL", p - side * 0.78f, 0.5f, 1.4f, n, m.Shutter);
                    Panel(b, "ShutterR", p + side * 0.78f, 0.5f, 1.4f, n, m.Shutter);

                    if (f > 0 && (c + f) % 2 == 0)
                    {
                        Vector3 slabScale = alongZ ? new Vector3(0.7f, 0.12f, 1.9f) : new Vector3(1.9f, 0.12f, 0.7f);
                        Prim(PrimitiveType.Cube, "Balcony", b, p + n * 0.35f + Vector3.down * 0.8f, slabScale, m.Stone, false);
                        Vector3 railScale = alongZ ? new Vector3(0.05f, 0.05f, 1.9f) : new Vector3(1.9f, 0.05f, 0.05f);
                        Prim(PrimitiveType.Cube, "Rail", b, p + n * 0.68f + Vector3.down * 0.25f, railScale, m.Door, false);
                        for (int k = -1; k <= 1; k += 2)
                            Prim(PrimitiveType.Cube, "Post", b, p + n * 0.68f + side * (0.9f * k) + Vector3.down * 0.5f, new Vector3(0.05f, 0.55f, 0.05f), m.Door, false);
                    }
                }
            }
        }

        static void Panel(Transform b, string name, Vector3 center, float width, float height, Vector3 n, Material mat)
        {
            bool alongZ = Mathf.Abs(n.x) > 0.5f;
            Vector3 scale = alongZ ? new Vector3(0.08f, height, width) : new Vector3(width, height, 0.08f);
            Prim(PrimitiveType.Cube, name, b, center + n * 0.04f, scale, mat, false);
        }

        static void BuildProps(Transform env, Mats m)
        {
            Transform p = new GameObject("Props").transform;
            p.SetParent(env, false);

            Fountain(p, m, Vector3.zero);

            Cart(p, m, new Vector3(-3.5f, 0f, -12f), 15f);
            Cart(p, m, new Vector3(3.5f, 0f, 12f), 195f);
            Cart(p, m, new Vector3(-11f, 0f, 4f), 80f);
            Cart(p, m, new Vector3(11f, 0f, -4f), 260f);

            Barrels(p, m, new Vector3(5f, 0f, -20.5f));
            Barrels(p, m, new Vector3(-5f, 0f, 20.5f));
            Barrels(p, m, new Vector3(-13f, 0f, -6f));
            Barrels(p, m, new Vector3(13f, 0f, 6f));

            Planter(p, m, new Vector3(-1f, 0f, -19.5f));
            Planter(p, m, new Vector3(1f, 0f, 19.5f));

            Bench(p, m, new Vector3(-6.2f, 0f, -3f), 90f);
            Bench(p, m, new Vector3(6.2f, 0f, 3f), 90f);
        }

        static void Fountain(Transform parent, Mats m, Vector3 pos)
        {
            Transform f = Group("Fountain", parent, pos).transform;
            Prim(PrimitiveType.Cylinder, "Basin", f, new Vector3(0f, 0.35f, 0f), new Vector3(5f, 0.35f, 5f), m.Stone, true);
            Prim(PrimitiveType.Cylinder, "Water", f, new Vector3(0f, 0.62f, 0f), new Vector3(4.4f, 0.02f, 4.4f), m.Water, false);
            Prim(PrimitiveType.Cylinder, "Pillar", f, new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 1.2f, 0.6f), m.Stone, true);
            Prim(PrimitiveType.Cylinder, "Bowl", f, new Vector3(0f, 2.3f, 0f), new Vector3(1.8f, 0.15f, 1.8f), m.Stone, true);
            Prim(PrimitiveType.Sphere, "Top", f, new Vector3(0f, 2.7f, 0f), Vector3.one * 0.5f, m.Stone, false);
        }

        static void Cart(Transform parent, Mats m, Vector3 pos, float yaw)
        {
            Transform c = Group("MarketCart", parent, pos, yaw).transform;
            Prim(PrimitiveType.Cube, "Bed", c, new Vector3(0f, 0.65f, 0f), new Vector3(2.4f, 0.8f, 1.3f), m.Wood, true);
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Prim(PrimitiveType.Cylinder, "Wheel", c, new Vector3(0.75f * x, 0.4f, 0.7f * z), new Vector3(0.8f, 0.05f, 0.8f), m.WoodDark, false, new Vector3(90f, 0f, 0f));
                Prim(PrimitiveType.Cube, "Post", c, new Vector3(1.1f * x, 1.7f, 0.6f * z), new Vector3(0.07f, 1.3f, 0.07f), m.WoodDark, false);
            }
            Prim(PrimitiveType.Cube, "Canopy", c, new Vector3(0f, 2.38f, 0f), new Vector3(2.6f, 0.08f, 1.5f), m.FlagRed, false);
            Prim(PrimitiveType.Cube, "CanopyStripe", c, new Vector3(0f, 2.43f, 0f), new Vector3(2.62f, 0.03f, 0.5f), m.FlagWhite, false);
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Sphere, "Tomato", c, new Vector3(-0.8f + i * 0.32f, 1.16f, (i % 2 == 0 ? -0.2f : 0.2f)), Vector3.one * 0.26f, m.Tomato, false);
        }

        static void Barrels(Transform parent, Mats m, Vector3 pos)
        {
            Transform g = Group("Barrels", parent, pos).transform;
            Vector3[] offsets = { new Vector3(0f, 0f, 0f), new Vector3(0.75f, 0f, 0.35f), new Vector3(0.2f, 0f, 0.85f) };
            foreach (var o in offsets)
            {
                Prim(PrimitiveType.Cylinder, "Barrel", g, o + Vector3.up * 0.55f, new Vector3(0.7f, 0.55f, 0.7f), m.Wood, true);
                Prim(PrimitiveType.Cylinder, "Hoop", g, o + Vector3.up * 0.8f, new Vector3(0.72f, 0.03f, 0.72f), m.WoodDark, false);
            }
        }

        static void Planter(Transform parent, Mats m, Vector3 pos)
        {
            Transform g = Group("Planter", parent, pos).transform;
            Prim(PrimitiveType.Cube, "Box", g, new Vector3(0f, 0.45f, 0f), new Vector3(3.4f, 0.9f, 0.8f), m.Stone, true);
            Prim(PrimitiveType.Cube, "Plants", g, new Vector3(0f, 1.0f, 0f), new Vector3(3.2f, 0.3f, 0.6f), m.Leaves, false);
        }

        static void Bench(Transform parent, Mats m, Vector3 pos, float yaw)
        {
            Transform g = Group("Bench", parent, pos, yaw).transform;
            Prim(PrimitiveType.Cube, "Seat", g, new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.12f, 0.55f), m.Wood, true);
            Prim(PrimitiveType.Cube, "Back", g, new Vector3(0f, 0.8f, -0.25f), new Vector3(2.2f, 0.5f, 0.08f), m.Wood, false);
            for (int k = -1; k <= 1; k += 2)
                Prim(PrimitiveType.Cube, "Leg", g, new Vector3(0.95f * k, 0.2f, 0f), new Vector3(0.1f, 0.4f, 0.5f), m.Stone, false);
        }

        static void BuildBunting(Transform env, Mats m)
        {
            Transform root = new GameObject("Bunting").transform;
            root.SetParent(env, false);
            float[] streetZ = { -24f, -14f, 14f, 24f };
            foreach (float z in streetZ)
                Bunting(root, m, new Vector3(-7f, 6.5f, z), new Vector3(7f, 6.5f, z), 0.8f);
            Bunting(root, m, new Vector3(-18f, 7.5f, 0f), new Vector3(18f, 7.5f, 0f), 1.4f);
            Bunting(root, m, new Vector3(-7f, 7f, -9f), new Vector3(7f, 7f, 9f), 1.2f);
        }

        static void Bunting(Transform parent, Mats m, Vector3 a, Vector3 b, float sag)
        {
            Transform line = new GameObject("BuntingLine").transform;
            line.SetParent(parent, false);
            Material[] colors = { m.FlagRed, m.FlagYellow, m.FlagBlue, m.FlagWhite };

            int n = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.7f));
            Vector3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                Vector3 seg = p - prev;

                var rope = Prim(PrimitiveType.Cube, "Rope", line, (prev + p) * 0.5f, new Vector3(0.03f, 0.03f, seg.magnitude), m.Rope, false);
                rope.transform.rotation = Quaternion.LookRotation(seg.normalized);

                if (i < n)
                {
                    var flag = Prim(PrimitiveType.Cube, "Flag", line, p + Vector3.down * 0.24f, new Vector3(0.02f, 0.42f, 0.36f), colors[i % colors.Length], false);
                    flag.transform.rotation = Quaternion.LookRotation(seg.normalized);
                    flag.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                prev = p;
            }
        }

        // ------------------------------------------------------------------ settings

        static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SplashScenePath, true),
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(ArenaScenePath, true)
            };
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "Tomato Slam";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }
    }

    /// <summary>Offers to build the project the first time the scripts load.</summary>
    [InitializeOnLoad]
    static class TomatoSlamFirstRun
    {
        const string AskedKey = "TomatoSlam.FirstRunAsked";

        static TomatoSlamFirstRun() => EditorApplication.delayCall += TryOffer;

        static void TryOffer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryOffer;
                return;
            }
            if (File.Exists(TomatoSlamBuilder.ArenaScenePath)) return;
            if (SessionState.GetBool(AskedKey, false)) return;
            SessionState.SetBool(AskedKey, true);

            if (EditorUtility.DisplayDialog("Tomato Slam",
                    "Build the Tomato Slam scenes, prefabs and materials now?\n\nYou can run it any time from the menu: Tomato Slam > Build Everything.",
                    "Build now", "Later"))
            {
                TomatoSlamBuilder.BuildAll();
            }
        }
    }
}
