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
