using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// GameLobby scene: TOMATO SLAM sign, Play Offline 4v4, Host / Join online (Photon Fusion), difficulty and Quit,
    /// the cash badge, and your player standing in the plaza with a CUSTOMIZE button (opens CharacterCustomization).
    /// The UI is a normal object tree under "Lobby Canvas" (built once in edit mode: right-click this component,
    /// "Build Lobby UI (Edit Mode)"). Buttons are connected by name at runtime, so keep the names.
    /// </summary>
    public class LobbyMenu : MonoBehaviour
    {
        public const string CanvasName = "Lobby Canvas";

        [SerializeField] string arenaScene = "Arena";
        [SerializeField] string customizeScene = "CharacterCustomization";
        [SerializeField] string shopScene = "Shop";

        Text difficultyLabel, difficultyHint, statusText, playerName, playerRank;
        InputField roomField;
        Button hostButton, joinButton;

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
            CashSystem.WalletBadgeVisible = false; // the lobby has its own cash badge

            var canvas = GameObject.Find(CanvasName);
            if (canvas == null)
            {
                Build(); // not baked yet: build it now so the scene still works
                canvas = GameObject.Find(CanvasName);
            }
            Bind(canvas.transform);
        }

        void OnDestroy() => CashSystem.WalletBadgeVisible = true;

        // ------------------------------------------------------------------ behaviour

        void Bind(Transform root)
        {
            MenuKit.Wire(root, "PlayButton", Play);
            hostButton = MenuKit.Wire(root, "HostButton", Host);
            joinButton = MenuKit.Wire(root, "JoinButton", Join);
            MenuKit.Wire(root, "DifficultyPrev", () => StepDifficulty(-1));
            MenuKit.Wire(root, "DifficultyNext", () => StepDifficulty(1));
            MenuKit.Wire(root, "DifficultyButton", () => StepDifficulty(1));
            MenuKit.Wire(root, "QuitButton", Quit);
            MenuKit.Wire(root, "CustomizeButton", () => SceneFader.Go(customizeScene));
            MenuKit.Wire(root, "ShopButton", () => { ShopScene.ReturnTo = gameObject.scene.name; SceneFader.Go(shopScene); });

            difficultyLabel = MenuKit.Find<Text>(MenuKit.Find(root, "DifficultyButton"), "Label");
            difficultyHint = MenuKit.Find<Text>(root, "DifficultyHint");
            statusText = MenuKit.Find<Text>(root, "Status");
            playerName = MenuKit.Find<Text>(root, "PlayerName");
            playerRank = MenuKit.Find<Text>(root, "PlayerRank");

            roomField = MenuKit.Find<InputField>(root, "RoomCode");
            if (roomField != null)
            {
                roomField.characterLimit = 4;
                roomField.characterValidation = InputField.CharacterValidation.Alphanumeric;
                roomField.onValidateInput += (t, i, c) => char.ToUpperInvariant(c);
            }

            RefreshDifficulty();
            RefreshPlayer();
        }

        void Update()
        {
            bool online = NetBridge.Available;
            if (hostButton != null) hostButton.interactable = online;
            if (joinButton != null) joinButton.interactable = online;
            if (roomField != null) roomField.interactable = online;
            if (statusText != null)
                statusText.text = online ? NetBridge.Status : "Online play needs Photon Fusion 2 (see README)";
        }

        void Host()
        {
            if (!NetBridge.Available) return;
            NetBridge.Status = "Starting host...";
            NetBridge.Host(NetBridge.NewRoomCode());
        }

        void Join()
        {
            if (!NetBridge.Available) return;
            string code = roomField != null ? roomField.text.Trim().ToUpperInvariant() : "";
            if (code.Length != 4)
            {
                NetBridge.Status = "Type the 4-letter room code from the host";
                return;
            }
            NetBridge.Status = $"Joining room {code}...";
            NetBridge.Join(code);
        }

        void Play() => SceneFader.Go(arenaScene); // offline match: straight into the Arena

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
            if (difficultyHint != null) difficultyHint.text = GameSettings.Describe(d) + "  (host's choice online)";
        }

        void RefreshPlayer()
        {
            if (playerName != null)
            {
                string n = PlayerProfile.SavedName;
                playerName.text = string.IsNullOrEmpty(n) ? "PLAYER" : n.ToUpperInvariant();
            }
            if (playerRank != null)
            {
                int xp = CareerStats.Current.xp;
                playerRank.text = $"{CareerStats.RankName(xp).ToUpperInvariant()}  ·  {xp:N0} XP";
            }
        }

        void Quit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ layout (built once in edit mode)

        /// <summary>Creates the lobby UI under "Lobby Canvas".</summary>
        public void Build()
        {
            var canvas = MenuKit.MakeCanvas(CanvasName, 0);
            Transform root = canvas.transform;

            // Main board with the buttons
            var board = MenuKit.Board("MenuBoard", root, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(540f, 34f), new Vector2(660f, 700f));
            var intro = board.gameObject.AddComponent<UIIntro>();
            intro.from = new Vector2(-700f, 0f);
            intro.delay = 0.1f;

            var top = new Vector2(0.5f, 1f);
            MenuKit.Gloss("PlayButton", board, top, new Vector2(0f, -100f), new Vector2(580f, 128f), MenuKit.Green,
                MenuArt.IconPlay, "PLAY OFFLINE", "4 v 4", 46);
            MenuKit.Gloss("HostButton", board, top, new Vector2(0f, -232f), new Vector2(580f, 96f), MenuKit.Blue,
                MenuArt.IconPad, "HOST ONLINE GAME", null, 36);
            MenuKit.Field("RoomCode", board, top, new Vector2(-172f, -342f), new Vector2(236f, 92f), "ROOM CODE", 36, 4);
            MenuKit.Gloss("JoinButton", board, top, new Vector2(124f, -342f), new Vector2(332f, 96f), MenuKit.Purple,
                MenuArt.IconTicket, "JOIN", null, 38);

            var diff = MenuKit.Gloss("DifficultyButton", board, top, new Vector2(0f, -452f), new Vector2(580f, 96f), MenuKit.Orange,
                null, "DIFFICULTY: NORMAL", null, 32);
            MenuKit.Square("DifficultyPrev", diff.transform, new Vector2(0f, 0.5f), new Vector2(50f, 3f), 66f, MenuArt.IconLeft);
            MenuKit.Square("DifficultyNext", diff.transform, new Vector2(1f, 0.5f), new Vector2(-50f, 3f), 66f, MenuArt.IconRight);
            MenuKit.Icon("Gear", diff.transform, MenuArt.IconGear, new Vector2(0f, 0.5f), new Vector2(118f, 3f), 54f);
            var diffLabel = MenuKit.Find<RectTransform>(diff.transform, "Label");
            diffLabel.anchoredPosition = new Vector2(30f, 3f);
            diffLabel.sizeDelta = new Vector2(380f, 60f);

            MenuKit.Body("DifficultyHint", board, "", 21, MenuKit.Cream, TextAnchor.MiddleCenter, top, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -522f), new Vector2(600f, 30f));
            MenuKit.Gloss("QuitButton", board, top, new Vector2(0f, -596f), new Vector2(580f, 88f), MenuKit.Red,
                MenuArt.IconDoor, "QUIT", null, 38);
            MenuKit.Body("Status", board, "", 20, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter, top, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -668f), new Vector2(620f, 28f));

            // Title sign (overlaps the top of the board)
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

            // Cash (top right) — the Account button sits below it
            var cash = MenuKit.CashBadge(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -36f));
            var cashIntro = cash.gameObject.AddComponent<UIIntro>();
            cashIntro.from = new Vector2(0f, 160f);
            cashIntro.delay = 0.35f;


            // Player card under the fighter
            var card = MenuKit.Board("PlayerCard", root, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-300f, 34f), new Vector2(520f, 330f));
            var cardIntro = card.gameObject.AddComponent<UIIntro>();
            cardIntro.from = new Vector2(600f, 0f);
            cardIntro.delay = 0.25f;
            MenuKit.Heading("PlayerName", card, "PLAYER", 44, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, -48f), new Vector2(460f, 56f),
                new Vector2(0.5f, 1f));
            MenuKit.Icon("RankStar", card, MenuArt.IconStar, new Vector2(0.5f, 1f), new Vector2(-175f, -98f), 44f);
            MenuKit.Body("PlayerRank", card, "BRONZE  ·  0 XP", 26, MenuKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(10f, -98f), new Vector2(380f, 36f));
            MenuKit.Gloss("CustomizeButton", card, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(440f, 86f), MenuKit.Orange,
                MenuArt.IconHanger, "CUSTOMIZE", null, 36);
            BuildShopButton(card);

        }

        /// <summary>TOMATO SHOP: orange glossy button in the PLAYER card, above CUSTOMIZE, with a little price tag.</summary>
        static void BuildShopButton(Transform card)
        {
            var shop = MenuKit.Gloss("ShopButton", card, new Vector2(0.5f, 0f), new Vector2(0f, 158f), new Vector2(440f, 86f), MenuKit.Orange,
                MenuArt.IconTomato, "TOMATO SHOP", null, 36);
            var tag = MenuKit.Icon("PriceTag", shop.transform, MenuArt.IconTicket, new Vector2(1f, 1f), new Vector2(-14f, -4f), 54f);
            tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Moves TOMATO SHOP into the saved PLAYER card (above CUSTOMIZE) and makes the card taller for it,
        /// keeping everything else in the Lobby Canvas as it is.
        /// </summary>
        public bool PutShopInPlayerCardInEditor()
        {
            Transform canvas = null;
            foreach (var r in gameObject.scene.GetRootGameObjects()) if (r.name == CanvasName) canvas = r.transform;
            if (canvas == null) return false;
            RectTransform card = null;
            foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PlayerCard") card = (RectTransform)t;
                if (t.name == "ShopButton" && t.parent != null && t.parent.name == "PlayerCard") return false; // already done
            }
            if (card == null) return false;
            foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "ShopButton") Undo.DestroyObjectImmediate(t.gameObject);
            Undo.RecordObject(card, "Tomato Shop in Player card");
            card.sizeDelta = new Vector2(card.sizeDelta.x, card.sizeDelta.y + 94f);
            BuildShopButton(card);
            Undo.RegisterCreatedObjectUndo(card.Find("ShopButton").gameObject, "Tomato Shop in Player card");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            return true;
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
