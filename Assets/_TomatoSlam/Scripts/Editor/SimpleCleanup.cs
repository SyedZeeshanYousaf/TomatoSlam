using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Single-player branch: removes the online / Google objects that were baked into the menu scenes
    /// (HostButton, JoinButton, RoomCode, Status, GoogleButton, OrText) and closes the gap in the lobby board.
    /// </summary>
    public static class SimpleCleanup
    {
        static readonly string[] Scenes =
        {
            "Assets/_TomatoSlam/Scenes/GameLobby.unity",
            "Assets/_TomatoSlam/Scenes/MainMenu.unity",
        };
        static readonly string[] Remove = { "HostButton", "JoinButton", "RoomCode", "Status", "GoogleButton", "OrText" };

        public static string Run(bool force = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            var sb = new StringBuilder();
            foreach (var path in Scenes)
            {
                var sc = SceneManager.GetSceneByPath(path);
                if (sc.isLoaded && sc.isDirty && !force) { sb.AppendLine(path + ": SKIPPED (open with unsaved changes)"); continue; }
                bool opened = false;
                if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened = true; }
                try
                {
                    int removed = 0;
                    foreach (var root in sc.GetRootGameObjects())
                        foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        {
                            if (t == null) continue;
                            if (System.Array.IndexOf(Remove, t.gameObject.name) < 0) continue;
                            // only the menu's own "Status" label (a Text/TMP under the lobby board), not e.g. the account StatusText
                            Object.DestroyImmediate(t.gameObject);
                            removed++;
                        }
                    // close the gap on the lobby board
                    foreach (var root in sc.GetRootGameObjects())
                    {
                        Move(root, "DifficultyButton", -232f);
                        Move(root, "DifficultyHint", -302f);
                        Move(root, "QuitButton", -376f);
                        var board = Find(root, "MenuBoard") as RectTransform;
                        if (board != null) board.sizeDelta = new Vector2(board.sizeDelta.x, 520f);
                    }
                    EditorSceneManager.MarkSceneDirty(sc);
                    EditorSceneManager.SaveScene(sc);
                    sb.AppendLine(path + ": removed " + removed + " objects, saved");
                }
                finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
            }
            return sb.ToString();
        }

        /// <summary>Lobby: removes the TOMATO SHOP and CUSTOMIZE buttons and shortens the player card.
        /// Then removes the Shop and CharacterCustomization scenes and the art only the shop used.</summary>
        public static string RemoveShopAndCustomize(bool force = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            const string lobby = "Assets/_TomatoSlam/Scenes/GameLobby.unity";
            string[] gone = { "Assets/_TomatoSlam/Scenes/Shop.unity", "Assets/_TomatoSlam/Scenes/CharacterCustomization.unity" };
            foreach (var g in gone)
                if (SceneManager.GetSceneByPath(g).isLoaded) return "SKIPPED: " + g + " is open in the editor (open another scene first)";
            var sc = SceneManager.GetSceneByPath(lobby);
            if (sc.isLoaded && sc.isDirty && !force) return "SKIPPED: GameLobby is open with unsaved changes (save it, then run again)";
            var sb = new StringBuilder();
            bool opened = false;
            if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(lobby, OpenSceneMode.Additive); opened = true; }
            try
            {
                int removed = 0;
                foreach (var root in sc.GetRootGameObjects())
                {
                    int here = 0;
                    foreach (var n in new[] { "ShopButton", "CustomizeButton" })
                    {
                        var t = Find(root, n);
                        if (t != null) { Object.DestroyImmediate(t.gameObject); here++; }
                    }
                    var card = Find(root, "PlayerCard");
                    if (card != null && here > 0)
                    {
                        Shorten(card, 176f);
                        Shorten(card.Find("Wood"), 176f);
                        Shorten(card.Find("Shadow"), 176f);
                    }
                    removed += here;
                }
                sb.AppendLine("lobby buttons removed: " + removed);
                if (removed > 0) { EditorSceneManager.MarkSceneDirty(sc); sb.AppendLine("GameLobby saved = " + EditorSceneManager.SaveScene(sc)); }
            }
            finally { if (opened) EditorSceneManager.CloseScene(sc, true); }

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => System.Array.IndexOf(gone, s.path) >= 0);
            EditorBuildSettings.scenes = list.ToArray();
            foreach (var a in new[] { gone[0], gone[1], "Assets/_TomatoSlam/Art/Materials/Shop", "Assets/_TomatoSlam/Art/Meshes/Shop_Environment.asset", "Assets/_TomatoSlam/Art/Textures/ShopUI" })
                sb.AppendLine("deleted " + a + " = " + AssetDatabase.DeleteAsset(a));
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        /// <summary>Removes the account objects from GameLobby and MainMenu, then asks the Package Manager to re-read manifest.json.</summary>
        public static string RemoveFirebase(bool force = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            var sb = new StringBuilder();
            foreach (var path in Scenes)
            {
                var sc = SceneManager.GetSceneByPath(path);
                if (sc.isLoaded && sc.isDirty && !force) return path + ": SKIPPED (open with unsaved changes)";
                bool opened = false;
                if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened = true; }
                try
                {
                    foreach (var root in sc.GetRootGameObjects())
                        if (root.name == "Account" || root.name.StartsWith("Account Canvas")) { sb.Append("removed '" + root.name + "' "); Object.DestroyImmediate(root); }
                    EditorSceneManager.MarkSceneDirty(sc);
                    sb.AppendLine(path + " saved = " + EditorSceneManager.SaveScene(sc));
                }
                finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
            }
            sb.AppendLine("AccountUI art deleted = " + AssetDatabase.DeleteAsset("Assets/_TomatoSlam/Art/Textures/AccountUI"));
            UnityEditor.PackageManager.Client.Resolve();
            sb.AppendLine("packages: resolving");
            return sb.ToString();
        }

        static void Shorten(Transform t, float by)
        {
            var rt = t as RectTransform;
            if (rt != null) rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y - by);
        }

        static Transform Find(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static void Move(GameObject root, string name, float y)
        {
            var rt = Find(root, name) as RectTransform;
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }
    }
}
