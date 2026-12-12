#if TOMATOSLAM_FUSION
using Fusion;
using UnityEditor;
using UnityEngine;

namespace TomatoSlam.Net
{
    /// <summary>
    /// Builds the two network prefabs into Network/Resources (loaded at runtime by NetSession / NetMatch):
    /// NetFighter = the Fighter prefab + NetworkObject + NetworkTransform + NetFighter, and NetMatch.
    /// Runs automatically at the end of Tomato Slam > Build Everything.
    /// </summary>
    public static class NetPrefabBuilder
    {
        const string FighterPath = "Assets/_TomatoSlam/Prefabs/Fighter.prefab";
        const string NetworkDir = "Assets/_TomatoSlam/Network";
        const string ResourcesDir = NetworkDir + "/Resources";

        // (menu hidden) [MenuItem("Tomato Slam/Build Network Prefabs", priority = 20)]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(NetworkDir)) AssetDatabase.CreateFolder("Assets/_TomatoSlam", "Network");
            if (!AssetDatabase.IsValidFolder(ResourcesDir)) AssetDatabase.CreateFolder(NetworkDir, "Resources");

            var fighter = AssetDatabase.LoadAssetAtPath<GameObject>(FighterPath);
            if (fighter == null)
            {
                Debug.LogError("[Tomato Slam] Fighter prefab not found. Run Tomato Slam > Build Everything first.");
                return;
            }

            var go = Object.Instantiate(fighter);
            go.name = "NetFighter";
            if (go.GetComponent<NetworkObject>() == null) go.AddComponent<NetworkObject>();
            if (go.GetComponent<NetworkTransform>() == null) go.AddComponent<NetworkTransform>();
            if (go.GetComponent<NetFighter>() == null) go.AddComponent<NetFighter>();
            PrefabUtility.SaveAsPrefabAsset(go, ResourcesDir + "/NetFighter.prefab");
            Object.DestroyImmediate(go);

            var match = new GameObject("NetMatch");
            match.AddComponent<NetworkObject>();
            match.AddComponent<NetMatch>();
            PrefabUtility.SaveAsPrefabAsset(match, ResourcesDir + "/NetMatch.prefab");
            Object.DestroyImmediate(match);

            AssetDatabase.SaveAssets();
            Debug.Log("[Tomato Slam] Network prefabs built: NetFighter, NetMatch (Network/Resources).");
        }
    }
}
#endif
