using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Creates the two menu scenes that replace the old MainMenu scene, as normal editable scenes:
    ///  - GameLobby: Arena plaza in 3D, drifting camera, your fighter, the lobby board, cash badge and account button.
    ///  - CharacterCustomization: your fighter in the street (drag to turn) next to the YOUR PLAYER board.
    /// Both are added to the Build Settings in place of MainMenu (the old MainMenu.unity file is left untouched).
    /// Move the camera, fighter and UI freely afterwards; re-running this would replace the scenes.
    /// </summary>
    public static class MenuScenesBuilder
    {
        public const string SceneDir = "Assets/_TomatoSlam/Scenes";
        public const string LobbyPath = SceneDir + "/GameLobby.unity";
        public const string CustomizePath = SceneDir + "/CharacterCustomization.unity";

        const string ArenaMeshPath = "Assets/_TomatoSlam/Art/Meshes/Arena_Environment.asset";
        const string EnvMaterialPath = "Assets/_TomatoSlam/Art/Materials/Environment_Palette.mat";
        const string FighterPath = "Assets/_TomatoSlam/Prefabs/Fighter.prefab";
        const string CratePath = "Assets/_TomatoSlam/Prefabs/TomatoCrate.prefab";

        static readonly Color SkyColor = new Color(0.56f, 0.77f, 0.91f);

        public static void BuildAll()
        {
            MenuArt.EnsureAll();
            BuildLobby();
            BuildCustomize();
            UpdateBuildSettings();
            Debug.Log("[Menus] GameLobby and CharacterCustomization scenes created and added to Build Settings.");
        }

        // ------------------------------------------------------------------ scenes

        public static void BuildLobby()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting();
            Street();

            // camera in the street looking into the plaza; the board covers the left, the fighter stands on the right
            // slightly above head height so the hair colour shows
            var camPos = new Vector3(0f, 2.2f, -10.5f);
            var cam = MakeCamera(camPos, new Vector3(0f, 1.5f, 0f), 50f);
            cam.gameObject.AddComponent<MenuCameraDrift>();

            var fighterPos = new Vector3(0.55f, 0f, -6f);
            var fighter = Fighter("LobbyFighter", fighterPos, camPos);
            var mf = fighter.AddComponent<MenuFighter>();
            mf.draggable = false;
            mf.idleSway = 8f;

            Crate(new Vector3(3.9f, 0f, -3.6f), 25f);
            Crate(new Vector3(-1.2f, 0f, -2.2f), -12f);

            var menu = new GameObject("Lobby").AddComponent<LobbyMenu>();
            menu.Build();
            AddAccountPanel();

            EditorSceneManager.SaveScene(scene, LobbyPath);
        }

        public static void BuildCustomize()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting();
            Street();

            var fighterPos = new Vector3(-2f, 0f, -6f);
            var camPos = fighterPos + new Vector3(1.1f, 1.6f, -3.6f);
            var cam = MakeCamera(camPos, fighterPos + new Vector3(1.1f, 1.15f, 0f), 50f);
            var drift = cam.gameObject.AddComponent<MenuCameraDrift>();
            drift.amount = new Vector3(0.08f, 0.04f, 0.05f);
            drift.lookAmount = 0.3f;

            var fighter = Fighter("PreviewFighter", fighterPos, camPos);
            var mf = fighter.AddComponent<MenuFighter>();
            mf.draggable = true;
            mf.idleSway = 6f;

            Crate(fighterPos + new Vector3(-1.6f, 0f, 1.4f), 20f);

            new GameObject("Customize").AddComponent<CustomizeMenu>().Build();

            EditorSceneManager.SaveScene(scene, CustomizePath);
        }

        // ------------------------------------------------------------------ pieces

        static void Lighting()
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
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 140f;
        }

        static void Street()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ArenaMeshPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(EnvMaterialPath);
            var street = new GameObject("Arena Street");
            if (mesh == null || mat == null)
            {
                Debug.LogWarning("[Menus] Arena mesh/material not found; the menu scene has no street.");
                return;
            }
            var go = new GameObject("Environment_Merged");
            go.transform.SetParent(street.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static UnityEngine.Camera MakeCamera(Vector3 pos, Vector3 lookAt, float fov)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos));
            return cam;
        }

        static GameObject Fighter(string name, Vector3 pos, Vector3 faceTowards)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FighterPath);
            GameObject go;
            if (prefab != null) go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Debug.LogWarning("[Menus] Fighter prefab not found; using a capsule.");
            }
            go.name = name;
            var flat = faceTowards - pos;
            flat.y = 0f;
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat : Vector3.back));
            MenuFighter.MakeDisplayOnly(go);
            return go;
        }

        static void Crate(Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CratePath);
            if (prefab == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        static void AddAccountPanel()
        {
            var panel = new GameObject("Account").AddComponent<AccountPanel>();
            var bake = typeof(AccountPanel).GetMethod("BakeInEditor", BindingFlags.Instance | BindingFlags.NonPublic);
            if (bake != null) bake.Invoke(panel, null);
        }

        static void UpdateBuildSettings()
        {
            const string oldMenu = SceneDir + "/MainMenu.unity";
            var list = EditorBuildSettings.scenes.Where(s => s.path != oldMenu && s.path != LobbyPath && s.path != CustomizePath).ToList();
            int at = list.FindIndex(s => s.path.EndsWith("/Loading.unity")) + 1; // right after the loading screen
            list.Insert(at, new EditorBuildSettingsScene(LobbyPath, true));
            list.Insert(at + 1, new EditorBuildSettingsScene(CustomizePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
