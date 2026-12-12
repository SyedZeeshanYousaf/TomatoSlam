// One-shot helper: builds Builds/TomatoSlam.apk once when scripts load, then writes Builds/build_report.txt.
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    [InitializeOnLoad]
    static class BuildApkOnce
    {
        const string Marker = "Builds/build_request.txt";   // delete this file to stop further builds
        const string Apk = "Builds/TomatoSlam.apk";
        const string Report = "Builds/build_report.txt";

        static BuildApkOnce() { EditorApplication.delayCall += Run; }

        internal static void Run()
        {
            if (!File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Run; // wait until Play mode is stopped
                return;
            }
            File.Delete(Marker);

            // The URP settings were saved by a newer Unity (URP 17.3). This editor's URP (17.2) refuses to build with
            // them, so mark them as its own version for the build and put the original files back afterwards.
            var originals = new System.Collections.Generic.Dictionary<string, string>();
            PatchVersion(originals, "Assets/Settings/Mobile_RPAsset.asset", "k_AssetVersion", 12);
            PatchVersion(originals, "Assets/Settings/Mobile_RPAsset.asset", "k_AssetPreviousVersion", 12);
            PatchVersion(originals, "Assets/Settings/PC_RPAsset.asset", "k_AssetVersion", 12);
            PatchVersion(originals, "Assets/Settings/PC_RPAsset.asset", "k_AssetPreviousVersion", 12);
            PatchVersion(originals, "Assets/Settings/UniversalRenderPipelineGlobalSettings.asset", "m_AssetVersion", 8);
            foreach (var path in originals.Keys) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var log = new StringBuilder();
            Application.LogCallback cb = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning && msg.Contains("Gradle"))
                    log.AppendLine($"[{type}] {msg}");
            };
            Application.logMessageReceived += cb;
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                EditorUserBuildSettings.buildAppBundle = false;      // an .apk to install directly
                EditorUserBuildSettings.development = false;

                var scenes = System.Array.FindAll(EditorBuildSettings.scenes, sc => sc.enabled);
                var options = new BuildPlayerOptions
                {
                    scenes = System.Array.ConvertAll(scenes, sc => sc.path),
                    locationPathName = Apk,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };
                File.WriteAllText(Report, "BUILDING... started " + System.DateTime.Now + "\n");
                BuildReport r = BuildPipeline.BuildPlayer(options);
                var s = r.summary;
                var sb = new StringBuilder();
                sb.AppendLine($"RESULT: {s.result}");
                sb.AppendLine($"Output: {s.outputPath}");
                sb.AppendLine($"Size: {s.totalSize / (1024f * 1024f):F1} MB   Time: {s.totalTime}");
                sb.AppendLine($"Errors: {s.totalErrors}  Warnings: {s.totalWarnings}");
                sb.AppendLine("Scenes: " + string.Join(", ", options.scenes));
                foreach (var step in r.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception)
                            sb.AppendLine($"[{step.name}] {m.content}");
                sb.AppendLine("---- log errors ----");
                sb.Append(log);
                File.WriteAllText(Report, sb.ToString());
                Debug.Log("[Build] " + s.result + " -> " + s.outputPath);
                if (s.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Apk);
            }
            catch (System.Exception e)
            {
                File.WriteAllText(Report, "EXCEPTION: " + e + "\n" + log);
            }
            finally
            {
                Application.logMessageReceived -= cb;
                foreach (var kv in originals) File.WriteAllText(kv.Key, kv.Value);   // restore the 17.3 files
                foreach (var path in originals.Keys) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        static void PatchVersion(System.Collections.Generic.Dictionary<string, string> originals, string path, string field, int version)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            if (!originals.ContainsKey(path)) originals[path] = text;
            text = System.Text.RegularExpressions.Regex.Replace(text, "(\\n  " + field + ": )\\d+", "${1}" + version);
            File.WriteAllText(path, text);
        }
    }
}
// touch 1797102192
// retrigger 1797108555
// rearm 1797112892
