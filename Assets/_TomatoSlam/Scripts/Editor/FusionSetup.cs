using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Turns the online code on/off automatically: when Photon Fusion is imported it adds the
    /// TOMATOSLAM_FUSION scripting define (so Assets/_TomatoSlam/Network compiles) and sets
    /// Asset Serialization to Force Text (required by Fusion). Without Fusion the define is removed,
    /// so the project always compiles.
    /// </summary>
    [InitializeOnLoad]
    static class FusionSetup
    {
        const string Symbol = "TOMATOSLAM_FUSION";

        static FusionSetup() => EditorApplication.delayCall += Check;

        static bool FusionPresent()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (asm.GetType("Fusion.NetworkRunner", false) != null) return true;
                }
                catch (Exception) { /* dynamic or unloadable assembly */ }
            }
            return false;
        }

        // (menu hidden) [MenuItem("Tomato Slam/Check Photon Fusion Setup", priority = 30)]
        static void Check()
        {
            bool fusion = FusionPresent();
            NamedBuildTarget[] targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS };
            bool changed = false;

            foreach (var target in targets)
            {
                PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
                var list = new List<string>(defines);
                bool has = list.Contains(Symbol);
                if (fusion && !has) { list.Add(Symbol); changed = true; }
                else if (!fusion && has) { list.Remove(Symbol); changed = true; }
                else continue;
                PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
            }

            if (fusion && EditorSettings.serializationMode != SerializationMode.ForceText)
            {
                EditorSettings.serializationMode = SerializationMode.ForceText;
                changed = true;
            }

            if (changed)
                Debug.Log(fusion
                    ? "[Tomato Slam] Photon Fusion found: online play enabled. Run Tomato Slam > Build Everything to make the network prefabs."
                    : "[Tomato Slam] Photon Fusion not found: online play disabled (offline still works).");
        }
    }
}
