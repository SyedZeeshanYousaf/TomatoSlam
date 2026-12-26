using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// GameLobby scene, kept simple: the TOMATO SLAM sign, PLAY (opens TeamSelect), CONTROLS and OPTIONS,
    /// and your player standing in the plaza.
    /// The UI is a normal object tree under "Lobby Canvas" (built once in edit mode: right-click this component,
    /// "Build Lobby UI (Edit Mode)"). Buttons are connected by name at runtime, so keep the names.
    /// </summary>
    public class LobbyMenu : MonoBehaviour
    {
        public const string CanvasName = "Lobby Canvas";

        Text difficultyLabel;

        void Start()
        {
            // The game starts with the loading screen; the lobby only wakes up once the bar reaches 100%.
            if (!SplashScreen.FirstLoadDone) SplashScreen.ShowOverCurrentScene(Init);
            else Init();
        }

        void Init()
        {
            if (this == null) return;
            PlayerController.SetCursorLocked(false);

            var canvas = GameObject.Find(CanvasName);
            if (canvas == null)
            {
                Build(); // not baked yet: build it now so the scene still works
                canvas = GameObject.Find(CanvasName);
            }
            Bind(canvas.transform);
        }

        // ------------------------------------------------------------------ behaviour

        void Bind(Transform root)
        {
            MenuKit.Wire(root, "DifficultyPrev", () => StepDifficulty(-1));
            MenuKit.Wire(root, "DifficultyNext", () => StepDifficulty(1));
            MenuKit.Wire(root, "DifficultyButton", () => StepDifficulty(1));

            difficultyLabel = MenuKit.Find<Text>(MenuKit.Find(root, "DifficultyButton"), "Label");

            RefreshDifficulty();
        }

        void StepDifficulty(int step)
        {
            int count = System.Enum.GetValues(typeof(Difficulty)).Length;
            GameSettings.Difficulty = (Difficulty)(((int)GameSettings.Difficulty + step + count) % count);
            RefreshDifficulty();
        }

        void RefreshDifficulty()
        {
            var d = GameSettings.Difficulty;
            if (difficultyLabel != null) difficultyLabel.text = $"DIFFICULTY: {GameSettings.Name(d)}";
        }

        // ------------------------------------------------------------------ layout (built once in edit mode)

        /// <summary>Creates the lobby UI under "Lobby Canvas".</summary>
        public void Build()
        {
            var canvas = MenuKit.MakeCanvas(CanvasName, 0);
            Transform root = canvas.transform;

            // Title sign
            var sign = MenuKit.Board("TitleSign", root, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(540f, -34f), new Vector2(740f, 300f));
            var signIntro = sign.gameObject.AddComponent<UIIntro>();
            signIntro.from = new Vector2(0f, 420f);
            signIntro.duration = 0.7f;
            var sway = sign.gameObject.AddComponent<UISway>();
            sway.angle = 1.2f;
            sway.speed = 1.1f;
            MenuKit.Heading("Title1", sign, "TOMATO", 104, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, 64f), new Vector2(700f, 120f));
            MenuKit.Heading("Title2", sign, "SLAM", 150, MenuKit.Red, TextAnchor.MiddleCenter, new Vector2(0f, -54f), new Vector2(700f, 160f));
            MenuKit.Icon("TomatoLeft", sign, MenuArt.IconTomato, new Vector2(0f, 0.5f), new Vector2(-6f, -40f), 120f);
            MenuKit.Icon("TomatoRight", sign, MenuArt.IconTomato, new Vector2(1f, 0.5f), new Vector2(6f, -40f), 120f);
            MenuKit.Icon("TomatoTop", sign, MenuArt.IconTomato, new Vector2(0.5f, 1f), new Vector2(0f, 14f), 130f);

            BuildButtons(root);
        }

        /// <summary>PLAY, CONTROLS and OPTIONS under the title sign, plus the two hidden panels.</summary>
        public static void BuildButtons(Transform root)
        {
            var corner = new Vector2(0f, 1f);
            var play = MenuKit.Gloss("PlayButton", root, corner, new Vector2(540f, -480f), new Vector2(520f, 140f), MenuKit.Green,
                MenuArt.IconPlay, "PLAY", null, 60);
            var controls = MenuKit.Pill("ControlsButton", root, corner, new Vector2(0.5f, 0.5f), new Vector2(540f, -630f), new Vector2(520f, 110f),
                MenuArt.IconPad, "CONTROLS", 42);
            var options = MenuKit.Pill("OptionsButton", root, corner, new Vector2(0.5f, 0.5f), new Vector2(540f, -760f), new Vector2(520f, 110f),
                MenuArt.IconGear, "OPTIONS", 42);
            float delay = 0.1f;
            foreach (var b in new[] { play, controls, options })
            {
                var intro = b.gameObject.AddComponent<UIIntro>();
                intro.from = new Vector2(-700f, 0f);
                intro.delay = delay;
                delay += 0.08f;
            }
            BuildControlsPanel(root, controls);
            SettingsPanel.Build(root, options);
            TeamSelect.Build(root, play);
        }

        static void BuildControlsPanel(Transform root, Button open)
        {
            var holder = UIFactory.Stretch("Controls", root);
            var popup = holder.gameObject.AddComponent<MenuPopup>();
            popup.openButton = open;
            popup.panel = SettingsPanel.Dim("ControlsPanel", holder);

            var mid = new Vector2(0.5f, 0.5f);
            var board = MenuKit.Board("ControlsBoard", popup.panel.transform, mid, mid, Vector2.zero, new Vector2(1240f, 780f));
            MenuKit.Heading("Title", board, "CONTROLS", 64, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, 310f), new Vector2(700f, 90f));
            Column(board, -300f, "COMPUTER",
                "W A S D  -  Move", "Mouse  -  Look around", "Left Click  -  Throw", "Hold Left Click  -  Keep throwing", "Esc  -  Pause",
                "Shift  -  Run", "Space  -  Jump", "Tab  -  Leaderboard");
            Column(board, 300f, "PHONE",
                "Joystick  -  Move", "Drag right side  -  Look around", "THROW button  -  Throw", "Hold THROW  -  Keep throwing", "Tap left side  -  Quick throw");
            popup.closeButton = MenuKit.Gloss("ControlsDone", board, mid, new Vector2(0f, -304f), new Vector2(360f, 92f), MenuKit.Green, null, "DONE", null, 42);
            popup.panel.SetActive(false);
        }

        static void Column(Transform board, float x, string title, params string[] lines)
        {
            var mid = new Vector2(0.5f, 0.5f);
            MenuKit.Heading(title + "Title", board, title, 42, MenuKit.Gold, TextAnchor.MiddleCenter, new Vector2(x, 215f), new Vector2(520f, 60f));
            for (int i = 0; i < lines.Length; i++)
                MenuKit.Body(title + "Line" + (i + 1), board, lines[i], 30, MenuKit.Cream, TextAnchor.MiddleCenter, mid, mid,
                    new Vector2(x, 155f - i * 50f), new Vector2(560f, 44f));
        }

#if UNITY_EDITOR
        /// <summary>Saved lobby: replaces the old board, cash badge, player card and gear by PLAY / CONTROLS / OPTIONS. The title sign stays as it is.</summary>
        public static string SimplifyInEditor(Transform canvas)
        {
            foreach (var n in new[] { "MenuBoard", "PlayerCard", "CashBadge", "Settings", "Controls", "TeamSelect", "PlayButton", "ControlsButton", "OptionsButton" })
            {
                var t = canvas.Find(n);
                if (t != null) DestroyImmediate(t.gameObject);
            }
            BuildButtons(canvas);
            return "PLAY / CONTROLS / OPTIONS built";
        }

        /// <summary>Right-click this component: puts the lobby UI into the scene as editable objects.</summary>
        [ContextMenu("Build Lobby UI (Edit Mode)")]
        void BakeInEditor()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Lobby] Stop Play mode first."); return; }
            var old = GameObject.Find(CanvasName);
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Build Lobby UI", "This replaces 'Lobby Canvas' (and your edits in it). Continue?", "Build", "Cancel")) return;
                Undo.DestroyObjectImmediate(old);
            }
            MenuArt.EnsureAll();
            Build();
            Undo.RegisterCreatedObjectUndo(GameObject.Find(CanvasName), "Build Lobby UI");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Lobby] Lobby UI built under 'Lobby Canvas'. Move/restyle it (keep the names). Save with Ctrl+S.");
        }
#endif
    }
}
