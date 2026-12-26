using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam.EditorTools
{
    /// <summary>GameLobby: the simple menu (PLAY / CONTROLS / OPTIONS), and a picture of it without entering Play mode.</summary>
    public static class LobbySimplifier
    {
        const string Path = "Assets/_TomatoSlam/Scenes/GameLobby.unity";

        public static string Run(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            var sc = SceneManager.GetSceneByPath(Path);
            if (sc.isLoaded && sc.isDirty && !force) return "SKIPPED: GameLobby is open with unsaved changes (save it, then run again)";
            bool opened = false;
            if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(Path, OpenSceneMode.Additive); opened = true; }
            string result = "";
            try
            {
                foreach (var root in sc.GetRootGameObjects())
                {
                    if (root.name == LobbyMenu.CanvasName) result += LobbyMenu.SimplifyInEditor(root.transform);
                    if (root.name == "Arena Street") result += " | ground added: " + MenuScenesBuilder.AddGround(root.transform);
                }
                EditorSceneManager.MarkSceneDirty(sc);
                result += " | saved = " + EditorSceneManager.SaveScene(sc);
            }
            finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
            return result;
        }

        /// <summary>Click-to-throw: new lines in the saved CONTROLS panel, and the Arena camera may look higher up.</summary>
        public static string EasyThrow(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            return Edit(Path, force, root =>
            {
                int n = 0;
                foreach (var pair in new[] { ("COMPUTERLine3", "Left Click  -  Throw"), ("COMPUTERLine4", "Hold Left Click  -  Keep throwing"), ("COMPUTERLine5", "Esc  -  Pause"),
                                             ("PHONELine3", "THROW button  -  Throw"), ("PHONELine4", "Hold THROW  -  Keep throwing") })
                {
                    var t = MenuKit.Find<Text>(root.transform, pair.Item1);
                    if (t != null) { t.text = pair.Item2; n++; }
                }
                return n;
            }) + "\n" + Edit("Assets/_TomatoSlam/Scenes/Arena.unity", force, root =>
            {
                var cam = root.GetComponentInChildren<OverShoulderCamera>(true);
                if (cam == null) return 0;
                var so = new SerializedObject(cam);
                so.FindProperty("minPitch").floatValue = -50f;
                so.ApplyModifiedPropertiesWithoutUndo();
                return 1;
            });
        }

        /// <summary>Saved lobby: rebuilds only the OPTIONS panel (sliders instead of ON/OFF).</summary>
        public static string OptionsSliders(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            return Edit(Path, force, root =>
            {
                if (root.name != LobbyMenu.CanvasName) return 0;
                var open = MenuKit.Find<Button>(root.transform, "OptionsButton");
                if (open == null) return 0;
                SettingsPanel.Build(root.transform, open);
                return 1;
            });
        }

        /// <summary>Arena HUD: only the two team panels, YOUR SHIRT and TOMATOES stay. The rest is switched off (tick the objects to bring them back). No time limit.</summary>
        public static string SimpleHud(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            return Edit("Assets/_TomatoSlam/Scenes/Arena.unity", force, root =>
            {
                int n = 0;
                var mm = root.GetComponentInChildren<MatchManager>(true);
                if (mm != null) { var so = new SerializedObject(mm); so.FindProperty("roundDuration").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo(); n++; }
                var hud = MenuKit.Find(root.transform, "HUD Canvas");
                // the white panel's golden frame had ended up under a bunting flag: put it back
                var bunting = hud != null ? hud.Find("Bunting") : null;
                var white = hud != null ? hud.Find("TeamWhite") : null;
                var lost = bunting != null ? MenuKit.Find(bunting, "Trim") as RectTransform : null;
                if (lost != null && white != null)
                {
                    lost.SetParent(white, false);
                    lost.SetAsFirstSibling();
                    lost.anchorMin = Vector2.zero; lost.anchorMax = Vector2.one;
                    lost.anchoredPosition = Vector2.zero; lost.sizeDelta = Vector2.zero;
                    lost.localRotation = Quaternion.identity; lost.localScale = Vector3.one;
                    n++;
                }
                if (hud != null)
                    foreach (var name in new[] { "TeamBlue", "TeamWhite", "TimerPanel", "MissPanel" })
                    {
                        var t = hud.Find(name);
                        if (t != null) { t.gameObject.SetActive(name.StartsWith("Team")); n++; }   // team panels (players left) stay on
                    }
                return n;
            });
        }

        /// <summary>Picture of the Arena HUD as saved, without Play mode.</summary>
        public static string HudPreview()
        {
            var sc = EditorSceneManager.OpenPreviewScene("Assets/_TomatoSlam/Scenes/Arena.unity");
            try
            {
                Camera cam = null; Transform hud = null;
                foreach (var root in sc.GetRootGameObjects())
                {
                    if (cam == null) cam = root.GetComponentInChildren<Camera>();
                    if (hud == null) hud = MenuKit.Find(root.transform, "HUD Canvas");
                }
                foreach (var n in new[] { "TouchControls", "PausePanel", "MatchOverPanel" }) { var t = hud.Find(n); if (t != null) t.gameObject.SetActive(false); }
                var rt = new RenderTexture(1920, 1080, 24);
                cam.scene = sc; cam.targetTexture = rt;
                cam.transform.SetPositionAndRotation(new Vector3(0.7f, 1.9f, -26f), Quaternion.Euler(8f, 0f, 0f));
                var canvas = hud.GetComponent<Canvas>();
                hud.GetComponent<CanvasScaler>().enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.5f; canvas.scaleFactor = 1f;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                RenderTexture.active = null; cam.targetTexture = null;
                File.WriteAllBytes("Builds/hud_preview.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }
            return "Builds/hud_preview.png";
        }

        /// <summary>Saved lobby: removes the small line under DIFFICULTY.</summary>
        public static string NoDifficultyHint(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            return Edit(Path, force, root =>
            {
                var t = MenuKit.Find(root.transform, "DifficultyHint");
                if (t == null) return 0;
                Object.DestroyImmediate(t.gameObject);
                return 1;
            });
        }

        static string Edit(string path, bool force, System.Func<GameObject, int> change)
        {
            var sc = SceneManager.GetSceneByPath(path);
            if (sc.isLoaded && sc.isDirty && !force) return path + ": SKIPPED (open with unsaved changes)";
            bool opened = false;
            if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened = true; }
            try
            {
                int n = 0;
                foreach (var root in sc.GetRootGameObjects()) n += change(root);
                EditorSceneManager.MarkSceneDirty(sc);
                return path + ": " + n + " changes, saved = " + EditorSceneManager.SaveScene(sc);
            }
            finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
        }

        /// <summary>Arena: Team Yellow becomes Team White (HUD label, object names) and the blue bots get a real first name.</summary>
        public static string ArenaTeams(bool force)
        {
            const string arena = "Assets/_TomatoSlam/Scenes/Arena.unity";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            var sc = SceneManager.GetSceneByPath(arena);
            if (sc.isLoaded && sc.isDirty && !force) return "SKIPPED: Arena is open with unsaved changes (save it, then run again)";
            bool opened = false;
            if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(arena, OpenSceneMode.Additive); opened = true; }
            string result = "";
            try
            {
                foreach (var root in sc.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "TeamYellow" || t.name.StartsWith("YellowSpawn")) { t.name = t.name.Replace("Yellow", "White"); result += t.name + " "; }
                        var text = t.GetComponent<Text>();
                        if (text != null && text.text == "TEAM YELLOW") { text.text = "TEAM WHITE"; text.color = TeamInfo.GetLabelColor(Team.White); result += "[label] "; }
                    }
                    foreach (var img in root.GetComponentsInChildren<Image>(true))
                        if (img.name.StartsWith("Pip") && img.transform.parent.name == "TeamWhite") img.color = TeamInfo.WhiteColor;
                    var mm = root.GetComponentInChildren<MatchManager>(true);
                    if (mm != null)
                    {
                        var so = new SerializedObject(mm);
                        var first = so.FindProperty("blueNames").GetArrayElementAtIndex(0);
                        if (first.stringValue == "You") { first.stringValue = "Carlos"; so.ApplyModifiedPropertiesWithoutUndo(); result += "[bot name] "; }
                        EditorUtility.SetDirty(mm);
                    }
                }
                foreach (var root in sc.GetRootGameObjects())
                    foreach (var pal in root.GetComponentsInChildren<PaletteRenderer>(true))
                        if (pal.name == "Environment_Merged") result += WhitePads(pal);
                EditorSceneManager.MarkSceneDirty(sc);
                result += "| saved = " + EditorSceneManager.SaveScene(sc);
            }
            finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
            return result;
        }

        /// <summary>The round start pads of the white team (z = 25, on the ground) use the white palette colour instead of yellow.</summary>
        static string WhitePads(PaletteRenderer pal)
        {
            int yellow = Closest(pal, new Color(0.95f, 0.72f, 0.02f)), white = Closest(pal, new Color(0.97f, 0.96f, 0.93f));
            var mesh = pal.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices; var uv = mesh.uv;
            Vector2 from = PaletteRenderer.SlotUV(yellow), to = PaletteRenderer.SlotUV(white);
            int n = 0;
            for (int i = 0; i < v.Length; i++)
            {
                var w = pal.transform.TransformPoint(v[i]);
                if (w.y > 0.3f || w.z < 23.5f || w.z > 26.5f || (uv[i] - from).sqrMagnitude > 0.0004f) continue;
                uv[i] = to; n++;
            }
            if (n > 0) { mesh.uv = uv; EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets(); }
            return "[pads: slot " + yellow + " " + pal.GetColor(yellow) + " -> " + white + " " + pal.GetColor(white) + ", " + n + " verts] ";
        }

        static int Closest(PaletteRenderer pal, Color c)
        {
            int best = 0; float bd = 99f;
            for (int i = 0; i < PaletteRenderer.Size * PaletteRenderer.Size; i++)
            {
                var p = pal.GetColor(i);
                if (p == Color.white) continue;   // unused slot
                float d = Mathf.Abs(p.r - c.r) + Mathf.Abs(p.g - c.g) + Mathf.Abs(p.b - c.b);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Picture of both teams in the Arena (clean, half red, almost out), without Play mode.</summary>
        public static string TeamPreview()
        {
            var sc = EditorSceneManager.OpenPreviewScene("Assets/_TomatoSlam/Scenes/Arena.unity");
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_TomatoSlam/Prefabs/Fighter.prefab");
                Camera cam = null;
                foreach (var root in sc.GetRootGameObjects())
                {
                    if (cam == null) cam = root.GetComponentInChildren<Camera>();
                    foreach (var c in root.GetComponentsInChildren<Canvas>()) c.enabled = false;
                }
                cam.scene = sc;
                float[] red = { 0f, 0.45f, 0.8f };
                var apply = typeof(PaletteRenderer).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                for (int i = 0; i < 6; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sc);
                    go.transform.SetPositionAndRotation(new Vector3(-3.25f + i * 1.3f, 0f, 22f), Quaternion.Euler(0f, 180f, 0f));
                    MenuFighter.MakeDisplayOnly(go);
                    go.GetComponent<TeamMember>().Setup(i < 3 ? Team.White : Team.Blue, "P", false);
                    if (red[i % 3] > 0f) go.GetComponent<RednessHealth>().ApplyRemote(red[i % 3], false);
                    apply.Invoke(go.GetComponent<PaletteRenderer>(), null);
                }
                cam.transform.SetPositionAndRotation(new Vector3(0f, 3.2f, 17f), Quaternion.Euler(16f, 0f, 0f));
                cam.fieldOfView = 55f;
                var rt = new RenderTexture(1600, 900, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes("Builds/teams_preview.png", tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }
            return "Builds/teams_preview.png";
        }

        public static string Preview()
        {
            var sc = EditorSceneManager.OpenPreviewScene(Path);
            string done = "";
            try
            {
                Camera cam = null; Transform canvasT = null;
                foreach (var root in sc.GetRootGameObjects())
                {
                    if (cam == null) cam = root.GetComponentInChildren<Camera>();
                    if (root.name == LobbyMenu.CanvasName) canvasT = root.transform;
                }
                if (cam == null || canvasT == null) return "ERROR: camera or canvas not found";
                var rt = new RenderTexture(1920, 1080, 24);
                cam.scene = sc;
                cam.targetTexture = rt;
                var canvas = canvasT.GetComponent<Canvas>();
                canvasT.GetComponent<CanvasScaler>().enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 0.5f;
                canvas.scaleFactor = 1f;
                foreach (var shot in new[] { "menu", "ControlsPanel", "SettingsPanel", "TeamPanel" })
                {
                    foreach (var n in new[] { "ControlsPanel", "SettingsPanel", "TeamPanel" })
                    {
                        var t = MenuKit.Find(canvasT, n);
                        if (t != null) t.gameObject.SetActive(n == shot);
                    }
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes("Builds/lobby_preview_" + shot + ".png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    done += shot + " ";
                }
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }
            return "pictures: " + done;
        }
    }
}
