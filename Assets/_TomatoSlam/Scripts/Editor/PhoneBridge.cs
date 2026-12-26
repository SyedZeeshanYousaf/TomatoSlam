// Editor helper: runs Android "adb" commands (install / launch / logs) for a phone on the USB cable.
// Write a request into Builds/adb_request.txt and the answer appears in Builds/adb_result.txt.
//   one adb command per line, e.g.  devices -l   |   install -r Builds/TomatoSlam.apk
//   special lines: launch  (start the game)   logcat-start  (record the game's log to Builds/phone_log.txt)
//                  logcat-stop
// Does nothing unless that request file exists. Safe to delete this script when you don't need it.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TomatoSlam.EditorTools
{
    [InitializeOnLoad]
    static class PhoneBridge
    {
        const string Request = "Builds/adb_request.txt";
        const string Result = "Builds/adb_result.txt";
        const string PhoneLog = "Builds/phone_log.txt";
        const string Package = "com.gamebuzzz.tomatoslam";

        static double next;
        static Process logcat;

        static PhoneBridge() => EditorApplication.update += Poll;

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 2.0;
            if (!File.Exists(Request)) return;

            string[] lines = File.ReadAllLines(Request);
            File.Delete(Request);
            var sb = new StringBuilder();
            string adb = AdbPath();
            sb.AppendLine("adb: " + adb + "   (" + DateTime.Now + ")");

            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                sb.AppendLine("> " + line);
                try
                {
                    if (line == "launch") sb.AppendLine(Run(adb, $"shell monkey -p {Package} -c android.intent.category.LAUNCHER 1"));
                    else if (line == "logcat-start") sb.AppendLine(StartLogcat(adb));
                    else if (line == "logcat-stop") sb.AppendLine(StopLogcat());
                    else if (line == "unity-remote")  // Editor Settings > Unity Remote for an Android phone
                    {
                        EditorSettings.unityRemoteDevice = "Any Android Device";
                        EditorSettings.unityRemoteCompression = "JPEG";
                        EditorSettings.unityRemoteResolution = "Downsize";
                        EditorSettings.unityRemoteJoystickSource = "Remote";
                        AssetDatabase.SaveAssets();
                        sb.AppendLine("Unity Remote: device=" + EditorSettings.unityRemoteDevice + ", compression=" +
                            EditorSettings.unityRemoteCompression + ", resolution=" + EditorSettings.unityRemoteResolution);
                    }
                    else if (line == "usb-list")   // what Windows sees on USB (phones, portable devices, ADB interfaces)
                        sb.AppendLine(Run("powershell.exe", "-NoProfile -Command \"Get-PnpDevice -PresentOnly | Where-Object { $_.Class -match 'USB|AndroidUsbDeviceClass|WPD|Portable|Modem' -or $_.FriendlyName -match 'Android|ADB|MTP|Phone' } | Format-Table -AutoSize Status,Class,FriendlyName | Out-String -Width 200\""));
                    else if (line == "driver-status")   // detailed driver/problem-code info for the phone's USB device(s)
                        sb.AppendLine(Run("powershell.exe", "-NoProfile -Command \"Get-PnpDevice -PresentOnly | Where-Object { $_.FriendlyName -match 'Android|ADB|MTP|Phone|Y21' -or $_.Class -match 'WPD|AndroidUsbDeviceClass' } | Select-Object FriendlyName,Class,Status,ConfigManagerErrorCode,InstanceId | Format-List | Out-String -Width 300\""));
                    else if (line == "disk-check")   // checks for cloud-sync interference (OneDrive etc.) on the project folder
                        sb.AppendLine(Run("powershell.exe", "-NoProfile -Command \"Get-Process OneDrive,Dropbox,GoogleDriveFS -ErrorAction SilentlyContinue | Select-Object Name,Id | Format-Table | Out-String; (Get-Item 'D:\\UnityProjects\\BackUpTomatoSmash\\Assets\\_TomatoSlam\\Scenes\\GameLobby.unity').Attributes; fsutil file queryEa 'D:\\UnityProjects\\BackUpTomatoSmash\\Builds\\TomatoSlam.apk' 2>&1 | Out-String\""));
                    else if (line.StartsWith("touch-controls "))   // "touch-controls on|off|auto": the Editor's Touch Controls setting (so the joystick shows in Play Mode on a laptop)
                    {
                        string v = line.Substring("touch-controls ".Length).Trim().ToLowerInvariant();
                        var mode = v == "on" ? global::TomatoSlam.TouchControlsMode.On : v == "off" ? global::TomatoSlam.TouchControlsMode.Off : global::TomatoSlam.TouchControlsMode.Auto;
                        global::TomatoSlam.GameSettings.TouchControls = mode;
                        PlayerPrefs.Save();
                        sb.AppendLine("Touch Controls = " + global::TomatoSlam.GameSettings.TouchControls);
                    }
                    else if (line == "simple-cleanup" || line == "simple-cleanup force")   // single-player branch: removes Host/Join/RoomCode/Google/OR objects from the menu scenes
                    {
                        sb.AppendLine(global::TomatoSlam.EditorTools.SimpleCleanup.Run(line.EndsWith("force")));
                    }
                    else if (line == "ground-split" || line == "ground-split force")   // Arena: the street ground becomes its own object with its own material (Ground_Street.mat)
                        sb.AppendLine(GroundSplit.Run(line.EndsWith("force")));
                    else if (line == "recompile")   // asks Unity to compile changed scripts right now (even when the editor is in the background)
                    {
                        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                        UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                        EditorApplication.QueuePlayerLoopUpdate();
                        sb.AppendLine("script compilation requested; compiling = " + EditorApplication.isCompiling);
                    }
                    else if (line == "menuart-ensure")   // writes any missing baked MenuUI PNGs (never overwrites existing ones)
                    {
                        global::TomatoSlam.MenuArt.EnsureAll();
                        AssetDatabase.SaveAssets();
                        AssetDatabase.Refresh();
                        sb.AppendLine("MenuArt.EnsureAll() done");
                    }
                    else if (line == "missing-scripts")   // lists objects with missing scripts in every build scene + every prefab
                    {
                        int total = 0;
                        System.Func<Transform, string> pathOf = x => { var n = x.name; while (x.parent != null) { x = x.parent; n = x.name + "/" + n; } return n; };
                        System.Action<string, GameObject> scan = (where, root) =>
                        {
                            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                            {
                                int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                                if (n > 0) { total += n; sb.AppendLine(where + " :: " + pathOf(t) + "  (" + n + " missing)"); }
                            }
                        };
                        foreach (var bs in EditorBuildSettings.scenes)
                        {
                            var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(bs.path);
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(bs.path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            foreach (var root in sc.GetRootGameObjects()) scan("scene " + bs.path, root);
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_TomatoSlam" }))
                        {
                            var path = AssetDatabase.GUIDToAssetPath(guid);
                            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                            if (pf != null) scan("prefab " + path, pf);
                        }
                        sb.AppendLine("total missing scripts: " + total);
                    }
                    else if (line == "bake-ui")   // saves the code-made UI as real assets/scene objects
                    {
                        global::TomatoSlam.RuntimeSprites.EnsureAll();
                        sb.AppendLine("UI shape PNGs: " + global::TomatoSlam.RuntimeSprites.Folder);
                        global::TomatoSlam.CashSystem.SaveAsPrefab();
                        sb.AppendLine("prefab: " + global::TomatoSlam.CashSystem.PrefabPath);
                        global::TomatoSlam.SceneFader.SaveAsPrefab();
                        sb.AppendLine("prefab: " + global::TomatoSlam.SceneFader.PrefabPath);

                        const string arena = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(arena);
                        bool opened = false;
                        if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED Arena: it is open with unsaved changes (save it, then run bake-ui again)");
                        else
                        {
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(arena, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.HUD hud = null;
                            foreach (var root in sc.GetRootGameObjects()) { hud = root.GetComponentInChildren<global::TomatoSlam.HUD>(true); if (hud != null) break; }
                            if (hud == null) sb.AppendLine("Arena: no HUD component found");
                            else
                            {
                                hud.BuildInEditor(false); // also gives the Arena its own EventSystem if it has none
                                bool saved = UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                                sb.AppendLine("Arena: HUD Canvas built, scene saved = " + saved);
                            }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                        AssetDatabase.SaveAssets();
                        sb.AppendLine("bake-ui done");
                    }
                    else if (line == "build")   // starts an APK build (BuildApkOnce) without needing a script reload
                    {
                        File.WriteAllText("Builds/build_request.txt", "build");
                        EditorApplication.delayCall += BuildApkOnce.Run;
                        sb.AppendLine("build started (see Builds/build_report.txt)");
                    }
                    else if (line == "lobby-layout")   // TOMATO SHOP into the PLAYER card + new LOG IN / SIGN UP button, in the saved GameLobby
                    {
                        const string lobby = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(lobby);
                        if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: GameLobby is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(lobby, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.LobbyMenu menu = null; global::TomatoSlam.AccountPanel account = null;
                            foreach (var r in sc.GetRootGameObjects())
                            {
                                if (menu == null) menu = r.GetComponentInChildren<global::TomatoSlam.LobbyMenu>(true);
                                if (account == null) account = r.GetComponentInChildren<global::TomatoSlam.AccountPanel>(true);
                            }
                            bool shop = menu != null && menu.PutShopInPlayerCardInEditor();
                            bool acc = account != null && account.RestyleAccountButtonInEditor();
                            sb.AppendLine("shop in player card: " + shop + " | account button restyled: " + acc);
                            if (shop || acc) sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "account-email")   // saved GameLobby: Email field + FORGOT PASSWORD? link
                    {
                        const string lobby = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(lobby);
                        if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: GameLobby is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(lobby, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.AccountPanel account = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (account == null) account = r.GetComponentInChildren<global::TomatoSlam.AccountPanel>(true); }
                            bool changed = account != null && account.UpdateForEmailInEditor();
                            sb.AppendLine("account panel updated: " + changed);
                            if (changed) sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "lobby-crate" || line == "lobby-crate force")   // GameLobby: lobby-only copy of the right tomato crate, raised to y 0.4 ("force" also saves your unsaved scene edits)
                    {
                        const string lobby = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(lobby);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "lobby-crate force") sb.AppendLine("SKIPPED: GameLobby is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(lobby, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            GameObject crate = null;
                            foreach (var r in sc.GetRootGameObjects())
                            {
                                var p = r.transform.position;
                                if ((r.name == "TomatoCrate" || r.name == "LobbyTomatoCrate") && Mathf.Abs(p.x - 3.9f) < 0.05f && Mathf.Abs(p.z + 3.6f) < 0.05f) crate = r;
                            }
                            if (crate == null) sb.AppendLine("crate at (3.9, z -3.6) not found");
                            else
                            {
                                if (PrefabUtility.IsPartOfPrefabInstance(crate))
                                    PrefabUtility.UnpackPrefabInstance(crate, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                                crate.name = "LobbyTomatoCrate";
                                var pos = crate.transform.position;
                                crate.transform.position = new Vector3(pos.x, 0.4f, pos.z);
                                sb.AppendLine("LobbyTomatoCrate: unpacked = " + !PrefabUtility.IsPartOfPrefabInstance(crate) + ", position = " + crate.transform.position.ToString("F2"));
                                sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                            }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "account-message" || line == "account-message force")   // saved GameLobby: wrap + outline the account message
                    {
                        const string lobby = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(lobby);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "account-message force") sb.AppendLine("SKIPPED: GameLobby is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(lobby, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.AccountPanel account = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (account == null) account = r.GetComponentInChildren<global::TomatoSlam.AccountPanel>(true); }
                            bool done = account != null && account.StyleMessageInEditor();
                            sb.AppendLine("message styled: " + done);
                            if (done) sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "fresnel-mat")   // creates Resources/Materials/EnemyFresnel.mat from the TomatoSlam/Enemy Fresnel shader
                    {
                        const string path = "Assets/_TomatoSlam/Resources/Materials/EnemyFresnel.mat";
                        var sh = Shader.Find("TomatoSlam/Enemy Fresnel");
                        if (sh == null) sb.AppendLine("shader TomatoSlam/Enemy Fresnel not found (not imported yet?)");
                        else if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) sb.AppendLine("already exists: " + path + " | shader errors: " + ShaderUtil.ShaderHasError(sh));
                        else
                        {
                            Directory.CreateDirectory("Assets/_TomatoSlam/Resources/Materials");
                            AssetDatabase.CreateAsset(new Material(sh) { name = "EnemyFresnel" }, path);
                            AssetDatabase.SaveAssets();
                            sb.AppendLine("created " + path + " | shader errors: " + ShaderUtil.ShaderHasError(sh));
                        }
                    }
                    else if (line == "loading-sound" || line == "loading-sound force")   // Loading scene: "Loading Sound" object with the Thick Sauce loop
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Loading.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "loading-sound force") sb.AppendLine("SKIPPED: Loading is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.SplashScreen splash = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (splash == null) splash = r.GetComponentInChildren<global::TomatoSlam.SplashScreen>(true); }
                            bool done = splash != null && splash.AddLoadingSoundInEditor();
                            sb.AppendLine("loading sound added: " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "throw-sound")   // Fighter prefab: "Throw Sound" AudioSource with the Juicy Swish clip
                    {
                        const string clipPath = "Assets/_TomatoSlam/Audio/SFX/Throw/JuicySwish.wav";
                        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                        if (clip == null) sb.AppendLine("clip not found: " + clipPath);
                        else if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else foreach (var pp in new[] { "Assets/_TomatoSlam/Prefabs/Fighter.prefab" })
                        {
                            var rootGo = PrefabUtility.LoadPrefabContents(pp);
                            var thr = rootGo.GetComponentInChildren<global::TomatoSlam.TomatoThrower>(true);
                            if (thr == null) sb.AppendLine(pp + ": no TomatoThrower");
                            else { thr.SetupThrowSoundInEditor(clip); PrefabUtility.SaveAsPrefabAsset(rootGo, pp); sb.AppendLine(pp + ": throw sound added"); }
                            PrefabUtility.UnloadPrefabContents(rootGo);
                        }
                    }
                    else if (line == "uisfx-export")   // saves the code-made UI sounds as .wav files in Resources/Audio/UI
                    {
                        sb.AppendLine("wav files written: " + global::TomatoSlam.UISfx.ExportWavsInEditor());
                    }
                    else if (line == "throw-button on" || line == "throw-button off" || line == "throw-button on force" || line == "throw-button off force")   // Arena HUD: show/hide the THROW button only
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        bool force = line.EndsWith("force");
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && !force) sb.AppendLine("SKIPPED: Arena is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.MobileControls mc = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (mc == null) mc = r.GetComponentInChildren<global::TomatoSlam.MobileControls>(true); }
                            bool done = mc != null && mc.ThrowButtonInEditor(line.StartsWith("throw-button on"));
                            sb.AppendLine("throw button " + (line.StartsWith("throw-button on") ? "shown" : "hidden") + ": " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "touch-zones" || line == "touch-zones force")   // Arena HUD: joystick left half, camera right half, THROW button
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "touch-zones force") sb.AppendLine("SKIPPED: Arena is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.MobileControls mc = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (mc == null) mc = r.GetComponentInChildren<global::TomatoSlam.MobileControls>(true); }
                            bool done = mc != null && mc.TouchZonesInEditor();
                            sb.AppendLine("touch zones set: " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "tap-throw" || line == "tap-throw force")   // Arena HUD: tap the left side to throw, THROW button hidden
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "tap-throw force") sb.AppendLine("SKIPPED: Arena is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.MobileControls mc = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (mc == null) mc = r.GetComponentInChildren<global::TomatoSlam.MobileControls>(true); }
                            bool done = mc != null && mc.TapThrowInEditor();
                            sb.AppendLine("tap to throw added: " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "difficulty-tuning")   // Arena TomatoFlood levels: walk/run speed + crosshair hit chance per difficulty
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: Arena is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.TomatoFlood flood = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (flood == null) flood = r.GetComponentInChildren<global::TomatoSlam.TomatoFlood>(true); }
                            bool done = flood != null && flood.FillFighterTuningInEditor();
                            sb.AppendLine("difficulty tuning filled: " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "cap-model-info")   // imports Art/Models/cap.fbx (no camera/lights/materials) and reports its shape
                    {
                        const string mp = "Assets/_TomatoSlam/Art/Models/cap.fbx";
                        AssetDatabase.ImportAsset(mp, ImportAssetOptions.ForceSynchronousImport);
                        var mi = AssetImporter.GetAtPath(mp) as ModelImporter;
                        if (mi == null) sb.AppendLine("cap.fbx not imported yet");
                        else
                        {
                            if (mi.importCameras || mi.importLights || mi.materialImportMode != ModelImporterMaterialImportMode.None)
                            { mi.importCameras = false; mi.importLights = false; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport(); }
                            var model = AssetDatabase.LoadAssetAtPath<GameObject>(mp);
                            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                                sb.AppendLine($"node {t.name}: pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale} comps {string.Join(",", System.Array.ConvertAll(t.GetComponents<Component>(), c => c.GetType().Name))}");
                            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                            {
                                var m = mf.sharedMesh; var v = m.vertices;
                                Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
                                foreach (var p in v) { var w = inst.transform.InverseTransformPoint(mf.transform.TransformPoint(p)); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); }
                                sb.AppendLine($"mesh {m.name}: verts {v.Length}, bounds in model space min {mn} max {mx}");
                                // where is the mass: split into 3 slabs along each axis and count vertices
                                for (int ax = 0; ax < 3; ax++)
                                {
                                    int[] c = new int[6];
                                    foreach (var p in v) { var w = inst.transform.InverseTransformPoint(mf.transform.TransformPoint(p)); float f = Mathf.InverseLerp(mn[ax], mx[ax], w[ax]); c[Mathf.Min(5, (int)(f * 6))]++; }
                                    sb.AppendLine($"  axis {"xyz"[ax]} slabs: {string.Join(" ", c)}");
                                }
                            }
                            UnityEngine.Object.DestroyImmediate(inst);
                        }
                    }
                    else if (line == "cap-low")   // the cap mesh transform the user tuned in Play mode
                    {
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else sb.Append(global::TomatoSlam.RedCap.SetModelTransformInEditor(new Vector3(-0.14966f, -4.208f, -0.14138f), new Vector3(-77.633f, 0f, 0f), 87.7642f));
                    }
                    else if (line == "settings-panel")   // GameLobby: gear button + SETTINGS panel (music / sound / vibration)
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: GameLobby is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            Transform card = null;
                            foreach (var r in sc.GetRootGameObjects()) if (card == null) card = global::TomatoSlam.MenuKit.Find(r.transform, "PlayerCard");
                            var canvas = card != null ? card.GetComponentInParent<Canvas>().rootCanvas.transform : null;
                            var sp = canvas != null ? global::TomatoSlam.SettingsPanel.BuildInEditor(canvas, new Vector2(-82f, -282f)) : null;
                            sb.AppendLine("settings panel built: " + (sp != null) + (canvas != null ? " in " + canvas.name : ""));
                            if (sp != null) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "cap-popup")   // Arena HUD Canvas: RED CAP WINNER popup (PNG art, hidden until match over)
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Arena.unity";
                        AssetDatabase.Refresh();
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: Arena is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            Transform hud = null;
                            foreach (var r in sc.GetRootGameObjects()) if (r.name == "HUD Canvas" || hud == null && r.GetComponentInChildren<global::TomatoSlam.HUD>(true) != null) hud = r.name == "HUD Canvas" ? r.transform : global::TomatoSlam.MenuKit.Find(r.transform, "HUD Canvas");
                            var popup = hud != null ? global::TomatoSlam.CapWinnerPopup.BuildInEditor(hud) : null;
                            sb.AppendLine("cap popup built: " + (popup != null) + (hud != null ? " in " + hud.name : " (no HUD Canvas found)"));
                            if (popup != null) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "loading-truck")   // Loading scene: tomato truck on the bar + little horn
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Loading.unity";
                        AssetDatabase.Refresh();
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty) sb.AppendLine("SKIPPED: Loading is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.SplashScreen splash = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (splash == null) splash = r.GetComponentInChildren<global::TomatoSlam.SplashScreen>(true); }
                            bool done = splash != null && splash.TruckInEditor();
                            sb.AppendLine("loading truck: " + done);
                            if (done) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc)); }
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "red-cap")   // builds the Red Cap prefab + material and puts it on the Head of Fighter
                    {
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else { sb.Append(global::TomatoSlam.RedCap.BuildAndAttachInEditor()); AssetDatabase.SaveAssets(); }
                    }
                    else if (line == "splash-split" || line == "splash-split force")   // Loading scene: bar/text/tips into a fit-to-screen UI layer
                    {
                        const string path = "Assets/_TomatoSlam/Scenes/Loading.unity";
                        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                        if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else if (sc.isLoaded && sc.isDirty && line != "splash-split force") sb.AppendLine("SKIPPED: Loading is open with unsaved changes (save it, then run again)");
                        else
                        {
                            bool opened = false;
                            if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                            global::TomatoSlam.SplashScreen splash = null;
                            foreach (var r in sc.GetRootGameObjects()) { if (splash == null) splash = r.GetComponentInChildren<global::TomatoSlam.SplashScreen>(true); }
                            bool done = splash != null && splash.SplitUiInEditor();
                            sb.AppendLine("splash UI layer added: " + done);
                            if (done) sb.AppendLine("scene saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                            if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        }
                    }
                    else if (line == "music-player" || line == "music-player force")   // adds a "Music Player" object (Tomato Tango) to every game scene
                    {
                        const string clipPath = "Assets/_TomatoSlam/Audio/Music/TomatoTango.wav";
                        var imp = AssetImporter.GetAtPath(clipPath) as AudioImporter;
                        if (imp != null)
                        {
                            var ss = imp.defaultSampleSettings;
                            ss.loadType = AudioClipLoadType.CompressedInMemory; ss.compressionFormat = AudioCompressionFormat.Vorbis; ss.quality = 0.6f;
                            imp.defaultSampleSettings = ss; imp.forceToMono = true; imp.loadInBackground = true;
                            imp.SaveAndReimport();
                        }
                        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                        if (clip == null) sb.AppendLine("clip not found: " + clipPath);
                        else if (EditorApplication.isPlayingOrWillChangePlaymode) sb.AppendLine("SKIPPED: Unity is in Play mode");
                        else
                        {
                            foreach (var path in new[] { "Loading", "GameLobby", "CharacterCustomization", "Arena", "Shop" })
                            {
                                string sp = "Assets/_TomatoSlam/Scenes/" + path + ".unity";
                                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(sp);
                                if (sc.isLoaded && sc.isDirty && line != "music-player force") { sb.AppendLine(path + ": SKIPPED (unsaved changes)"); continue; }
                                bool opened = false;
                                if (!sc.isLoaded) { sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(sp, UnityEditor.SceneManagement.OpenSceneMode.Additive); opened = true; }
                                global::TomatoSlam.MusicPlayer mp = null;
                                foreach (var r in sc.GetRootGameObjects()) if (mp == null) mp = r.GetComponentInChildren<global::TomatoSlam.MusicPlayer>(true);
                                if (mp == null)
                                {
                                    var go = new GameObject("Music Player");
                                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, sc);
                                    var src = go.AddComponent<AudioSource>(); src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.priority = 0;
                                    mp = go.AddComponent<global::TomatoSlam.MusicPlayer>();
                                }
                                var so = new SerializedObject(mp);
                                so.FindProperty("music").objectReferenceValue = clip;
                                so.FindProperty("source").objectReferenceValue = mp.GetComponent<AudioSource>();
                                so.ApplyModifiedPropertiesWithoutUndo();
                                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
                                sb.AppendLine(path + ": music player ok, saved = " + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc));
                                if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                            }
                        }
                    }
                    else sb.AppendLine(Run(adb, line));
                }
                catch (Exception e) { sb.AppendLine("ERROR: " + e.Message); }
            }
            File.WriteAllText(Result, sb.ToString());
            Debug.Log("[Phone] adb finished, see " + Result);
        }

        static string AdbPath()
        {
            string sdk = null;
            var t = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
            var p = t?.GetProperty("sdkRootPath", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (p != null) sdk = p.GetValue(null) as string;
            if (string.IsNullOrEmpty(sdk)) sdk = EditorPrefs.GetString("AndroidSdkRoot");
            if (string.IsNullOrEmpty(sdk)) sdk = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/SDK");
            return Path.Combine(sdk, "platform-tools", Application.platform == RuntimePlatform.WindowsEditor ? "adb.exe" : "adb");
        }

        static string Run(string adb, string args)
        {
            var psi = new ProcessStartInfo(adb, args)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            // Never freeze Unity: read output in the background and give up after a time limit.
            // (adb can start its server, which keeps the output pipe open forever, so ReadToEnd alone could hang.)
            int limitMs = args.StartsWith("install") ? 240000 : 45000;
            using (var proc = Process.Start(psi))
            {
                var outTask = proc.StandardOutput.ReadToEndAsync();
                var errTask = proc.StandardError.ReadToEndAsync();
                bool exited = proc.WaitForExit(limitMs);
                if (!exited) { try { proc.Kill(); } catch { } }
                string output = (outTask.Wait(3000) ? outTask.Result : "") + (errTask.Wait(1000) ? errTask.Result : "");
                if (!exited) output += "\n(timed out after " + (limitMs / 1000) + " s)";
                return output.Trim();
            }
        }

        static string StartLogcat(string adb)
        {
            StopLogcat();
            Run(adb, "logcat -c"); // clear old lines
            var psi = new ProcessStartInfo(adb, "logcat -v time Unity:V CRASH:V AndroidRuntime:E DEBUG:V libc:F *:S")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            logcat = new Process { StartInfo = psi, EnableRaisingEvents = true };
            var writer = new StreamWriter(PhoneLog, false) { AutoFlush = true };
            logcat.OutputDataReceived += (s, e) => { if (e.Data != null) lock (writer) writer.WriteLine(e.Data); };
            logcat.Exited += (s, e) => { lock (writer) writer.Dispose(); };
            logcat.Start();
            logcat.BeginOutputReadLine();
            return "recording phone log to " + PhoneLog;
        }

        static string StopLogcat()
        {
            if (logcat == null || logcat.HasExited) { logcat = null; return "log not running"; }
            logcat.Kill();
            logcat = null;
            return "log stopped";
        }
    }
}
