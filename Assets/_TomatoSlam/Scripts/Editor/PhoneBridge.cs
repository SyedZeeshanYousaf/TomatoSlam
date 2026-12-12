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
