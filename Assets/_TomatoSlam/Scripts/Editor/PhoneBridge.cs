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
            using (var proc = Process.Start(psi))
            {
                string output = proc.StandardOutput.ReadToEnd() + proc.StandardError.ReadToEnd();
                if (!proc.WaitForExit(120000)) { proc.Kill(); output += "\n(timed out)"; }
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
