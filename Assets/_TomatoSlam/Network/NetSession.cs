#if TOMATOSLAM_FUSION
using System;
using System.Collections;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomatoSlam.Net
{
    /// <summary>
    /// Starts, joins and leaves Photon Fusion sessions (Host mode: one player's game is the server).
    /// Registers itself with NetBridge so the menu can call Host/Join without knowing about Fusion.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        const string ArenaScenePath = "Assets/_TomatoSlam/Scenes/Arena.unity";
        const string MenuSceneName = "MainMenu";
        const string SessionPrefix = "TomatoSlam-";
        public const int MaxPlayers = 8;

        public static NetSession Instance { get; private set; }
        public static NetworkRunner Runner => Instance != null ? Instance.runner : null;

        NetworkRunner runner;
        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            NetBridge.Host = code => Ensure().Begin(GameMode.Host, code);
            NetBridge.Join = code => Ensure().Begin(GameMode.Client, code);
            NetBridge.Leave = () => Ensure().LeaveSession(null);
            NetBridge.ArenaReady = () => { if (Instance != null) Instance.OnArenaReady(); };
        }

        static NetSession Ensure()
        {
            if (Instance == null)
            {
                var go = new GameObject("[NetSession]");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<NetSession>();
            }
            return Instance;
        }

        async void Begin(GameMode mode, string code)
        {
            if (runner != null) return;

            NetBridge.RoomCode = code;
            NetBridge.Status = mode == GameMode.Host ? $"Creating room {code}..." : $"Joining room {code}...";

            var go = new GameObject("NetworkRunner");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<NetworkRunner>();
            runner.ProvideInput = false; // controls are sent with RPCs (see NetFighter)
            var sceneManager = go.AddComponent<NetworkSceneManagerDefault>();

            NetBridge.IsOnline = true;
            NetBridge.IsServer = mode == GameMode.Host;

            var args = new StartGameArgs
            {
                GameMode = mode,
                SessionName = SessionPrefix + code,
                PlayerCount = MaxPlayers,
                SceneManager = sceneManager
            };

            if (mode == GameMode.Host)
            {
                int index = UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(ArenaScenePath);
                if (index < 0)
                {
                    Fail("Arena scene is not in Build Settings. Run Tomato Slam > Build Everything.");
                    return;
                }
                var scene = new NetworkSceneInfo();
                scene.AddSceneRef(SceneRef.FromIndex(index), LoadSceneMode.Single);
                args.Scene = scene;
            }

            StartGameResult result;
            try
            {
                result = await runner.StartGame(args);
            }
            catch (Exception e)
            {
                Fail(e.Message);
                return;
            }

            if (!result.Ok)
            {
                string why = result.ShutdownReason.ToString();
                if (mode == GameMode.Client && why.Contains("GameDoesNotExist")) why = $"No room called {code}";
                Fail(why);
                return;
            }

            started = true;
            NetBridge.Status = "";
        }

        void Fail(string reason)
        {
            NetBridge.Status = "Could not connect: " + reason;
            ResetFlags();
            if (runner != null)
            {
                var r = runner;
                runner = null;
                _ = r.Shutdown();
            }
        }

        static void ResetFlags()
        {
            NetBridge.IsOnline = false;
            NetBridge.IsServer = true;
        }

        async void LeaveSession(string message)
        {
            var r = runner;
            runner = null;
            started = false;
            ResetFlags();
            NetBridge.RoomCode = "";
            NetBridge.Status = message ?? "";
            if (r != null)
            {
                try { await r.Shutdown(); } catch (Exception) { /* already gone */ }
            }
            if (SceneManager.GetActiveScene().name != MenuSceneName) SceneManager.LoadScene(MenuSceneName);
        }

        void Update()
        {
            // Host closed the room or the connection dropped.
            if (started && (runner == null || !runner.IsRunning))
            {
                started = false;
                LeaveSession("Disconnected from the room");
            }
        }

        void OnArenaReady()
        {
            if (runner != null && NetBridge.IsServer) StartCoroutine(SpawnMatchWhenReady());
        }

        IEnumerator SpawnMatchWhenReady()
        {
            while (runner != null && !runner.IsRunning) yield return null;
            yield return null;
            yield return null;
            if (runner == null || !runner.IsServer) yield break;

            var prefab = Resources.Load<NetworkObject>("NetMatch");
            if (prefab == null)
            {
                Debug.LogError("[Tomato Slam] NetMatch prefab missing. Run Tomato Slam > Build Everything (with Fusion imported).");
                yield break;
            }
            runner.Spawn(prefab, Vector3.zero, Quaternion.identity);
        }
    }
}
#endif
