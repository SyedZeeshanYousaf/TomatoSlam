using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Title screen built from code: Play offline, Host / Join an online room (Photon Fusion),
    /// difficulty and Quit, plus a splatted fighter on display.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] string arenaSceneName = "Arena";

        Text difficultyLabel, difficultyHint, statusText, controlsLabel;
        InputField roomField, nameField;
        Button hostButton, joinButton;
        readonly Image[] swatches = new Image[PlayerProfile.PartCount];
        TeamMember displayFighter;
        Transform menuRoot;

        void Start()
        {
            // The game always starts with the loading screen: the menu is only built once the bar reaches 100%.
            if (!SplashScreen.FirstLoadDone) SplashScreen.ShowOverCurrentScene(BuildMenu);
            else BuildMenu();
        }

        void BuildMenu()
        {
            if (this == null) return;
            PlayerController.SetCursorLocked(false);
            BuildUI();
            BuildProfilePanel();
            DressDisplayFighter();
        }

        void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("Menu Canvas", 0);
            Transform root = canvas.transform;
            menuRoot = root;

            // Fiesta dressing: papel picado on top, azulejo tiles along the bottom.
            UIFactory.CreateBunting("Bunting", root, 0f, 2300f, 70f);
            UIFactory.CreateTileStrip("Tiles", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2300f, 56f), 56f);

            // On-screen controls: Auto (phones/touch screens) / On (also on PC, for testing) / Off
            var controls = UIFactory.CreateButton("Controls", root, "", new Vector2(1f, 1f), new Vector2(-230f, -125f),
                new Vector2(400f, 62f), UIFactory.DarkButton, CycleControls, 24);
            controlsLabel = controls.GetComponentInChildren<Text>();
            RefreshControls();

            // Uncle Fumy's tomato shop (separate scene)
            UIFactory.CreateButton("Shop", root, "TOMATO SHOP", new Vector2(1f, 1f), new Vector2(-230f, -205f),
                new Vector2(400f, 62f), UIFactory.Terracotta, OpenShop, 26);

            var panel = UIFactory.CreatePanel("Panel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(90f, 0f), new Vector2(660f, 960f));
            Transform p = panel.transform;

            UIFactory.CreateHeading("Title1", p, "TOMATO", 118, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(620f, 130f));
            UIFactory.CreateHeading("Title2", p, "SLAM", 140, UIFactory.TomatoRed, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(620f, 150f));
            var ribbon = UIFactory.CreateRibbon("Ribbon", p, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -330f),
                new Vector2(560f, 62f), UIFactory.Azul);
            UIFactory.CreateHeading("Tagline", ribbon.transform, "¡LA TOMATINA!  ·  TEAM BATTLE", 26, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(540f, 56f));

            UIFactory.CreateButton("Play", p, "PLAY OFFLINE  4 v 4", new Vector2(0.5f, 1f), new Vector2(0f, -410f),
                new Vector2(520f, 84f), UIFactory.TomatoRed, Play, 36);

            // Online (Photon Fusion)
            hostButton = UIFactory.CreateButton("Host", p, "HOST ONLINE GAME", new Vector2(0.5f, 1f), new Vector2(0f, -505f),
                new Vector2(520f, 72f), UIFactory.Azul, Host, 30);
            roomField = CreateRoomField(p, new Vector2(-135f, -590f), new Vector2(250f, 64f));
            joinButton = UIFactory.CreateButton("Join", p, "JOIN", new Vector2(0.5f, 1f), new Vector2(135f, -590f),
                new Vector2(250f, 64f), UIFactory.Azul, Join, 30);

            var difficultyButton = UIFactory.CreateButton("Difficulty", p, "", new Vector2(0.5f, 1f), new Vector2(0f, -680f),
                new Vector2(520f, 66f), UIFactory.DarkButton, CycleDifficulty, 28);
            difficultyLabel = difficultyButton.GetComponentInChildren<Text>();
            difficultyHint = UIFactory.CreateText("DifficultyHint", p, "", 20, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -730f), new Vector2(600f, 26f));
            RefreshDifficulty();

            UIFactory.CreateButton("Quit", p, "QUIT", new Vector2(0.5f, 1f), new Vector2(0f, -790f),
                new Vector2(520f, 58f), UIFactory.DarkButton, Quit);

            statusText = UIFactory.CreateText("Status", p, "", 22, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -845f), new Vector2(620f, 30f));

            var help = UIFactory.CreateText("Controls", p,
                "WASD move   Mouse aim   Hold Left Click to throw\nRight Click cancel   Shift sprint   Space jump   Esc pause",
                19, UIFactory.Cream, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(600f, 56f));
            help.horizontalOverflow = HorizontalWrapMode.Wrap;
            help.fontStyle = FontStyle.Normal;

            bool online = NetBridge.Available;
            hostButton.interactable = online;
            joinButton.interactable = online;
            roomField.interactable = online;
            if (!online) NetBridge.Status = "Online play: import Photon Fusion 2 (see README)";
        }

        static InputField CreateRoomField(Transform parent, Vector2 position, Vector2 size)
        {
            var bg = UIFactory.CreateImage("RoomCode", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                position, size, new Color(0.97f, 0.96f, 0.93f), RuntimeSprites.Rounded);
            bg.raycastTarget = true;
            var text = UIFactory.CreateText("Text", bg.transform, "", 32, new Color(0.15f, 0.1f, 0.08f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16f, 8f));
            text.supportRichText = false;
            var placeholder = UIFactory.CreateText("Placeholder", bg.transform, "ROOM CODE", 24, new Color(0.45f, 0.4f, 0.36f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16f, 8f));

            var field = bg.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = 4;
            field.characterValidation = InputField.CharacterValidation.Alphanumeric;
            field.onValidateInput += (t, i, c) => char.ToUpperInvariant(c);
            return field;
        }

        void Update()
        {
            if (statusText != null) statusText.text = NetBridge.Status;
        }

        void Host()
        {
            SaveName();
            if (!NetBridge.Available) return;
            NetBridge.Status = "Starting host...";
            NetBridge.Host(NetBridge.NewRoomCode());
        }

        void Join()
        {
            SaveName();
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

        void OpenShop() => UnityEngine.SceneManagement.SceneManager.LoadScene("Shop");

        void CycleControls()
        {
            GameSettings.TouchControls = GameSettings.Next(GameSettings.TouchControls);
            RefreshControls();
        }

        void RefreshControls()
        {
            string mode = GameSettings.TouchControls switch
            {
                TouchControlsMode.On => "ON",
                TouchControlsMode.Off => "OFF",
                _ => "AUTO"
            };
            if (controlsLabel != null) controlsLabel.text = $"TOUCH CONTROLS: {mode}";
        }

        void CycleDifficulty()
        {
            GameSettings.Difficulty = GameSettings.Next(GameSettings.Difficulty);
            RefreshDifficulty();
        }

        void RefreshDifficulty()
        {
            var d = GameSettings.Difficulty;
            if (difficultyLabel != null) difficultyLabel.text = $"DIFFICULTY: {GameSettings.Name(d)}";
            if (difficultyHint != null) difficultyHint.text = GameSettings.Describe(d) + "  (host's choice online)";
        }

        // ------------------------------------------------------------------ player profile (name + avatar)

        void BuildProfilePanel()
        {
            Transform root = menuRoot;

            var panel = UIFactory.CreatePanel("Profile", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-50f, -50f), new Vector2(460f, 640f));
            Transform p = panel.transform;

            UIFactory.CreateHeading("ProfileTitle", p, "YOUR PLAYER", 44, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(420f, 60f));

            UIFactory.CreateText("NameLabel", p, "NAME", 22, UIFactory.Cream, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -105f), new Vector2(400f, 28f));
            nameField = CreateNameField(p, new Vector2(0f, -150f), new Vector2(400f, 64f));

            for (int i = 0; i < PlayerProfile.PartCount; i++)
                CreatePartRow(p, (PlayerProfile.Part)i, -235f - i * 80f);

            UIFactory.CreateButton("Random", p, "RANDOM LOOK", new Vector2(0.5f, 1f), new Vector2(0f, -570f),
                new Vector2(320f, 62f), UIFactory.Terracotta, RandomLook, 26);

            displayFighter = FindFirstObjectByType<TeamMember>();
            RefreshLook();
        }

        InputField CreateNameField(Transform parent, Vector2 position, Vector2 size)
        {
            var bg = UIFactory.CreateImage("Name", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                position, size, new Color(0.97f, 0.96f, 0.93f), RuntimeSprites.Rounded);
            bg.raycastTarget = true;
            var text = UIFactory.CreateText("Text", bg.transform, "", 30, new Color(0.15f, 0.1f, 0.08f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 8f));
            text.supportRichText = false;
            var placeholder = UIFactory.CreateText("Placeholder", bg.transform, "TYPE YOUR NAME", 24, new Color(0.45f, 0.4f, 0.36f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20f, 8f));

            var field = bg.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = PlayerProfile.MaxNameLength;
            field.onValidateInput += (t, i, c) => PlayerProfile.IsAllowed(c) ? c : '\0';
            field.text = PlayerProfile.SavedName;
            field.onEndEdit.AddListener(v =>
            {
                PlayerProfile.Name = v;
                field.text = PlayerProfile.SavedName;
            });
            return field;
        }

        void CreatePartRow(Transform parent, PlayerProfile.Part part, float y)
        {
            UIFactory.CreateText(part + "Label", parent, PlayerProfile.Label(part), 24, UIFactory.Cream, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-200f, y), new Vector2(160f, 40f));

            UIFactory.CreateButton(part + "Prev", parent, "<", new Vector2(0.5f, 1f), new Vector2(10f, y),
                new Vector2(62f, 58f), UIFactory.DarkButton, () => ChangePart(part, -1), 32);

            var frame = UIFactory.CreateImage(part + "Swatch", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(100f, y), new Vector2(96f, 54f), UIFactory.Gold, RuntimeSprites.Rounded);
            swatches[(int)part] = UIFactory.CreateImage("Color", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(84f, 42f), Color.white, RuntimeSprites.Rounded);

            UIFactory.CreateButton(part + "Next", parent, ">", new Vector2(0.5f, 1f), new Vector2(190f, y),
                new Vector2(62f, 58f), UIFactory.DarkButton, () => ChangePart(part, 1), 32);
        }

        void ChangePart(PlayerProfile.Part part, int step)
        {
            PlayerProfile.Cycle(part, step);
            UISfx.Pop();
            RefreshLook();
        }

        void RandomLook()
        {
            PlayerProfile.Randomize();
            UISfx.Ding(1.1f);
            RefreshLook();
        }

        void RefreshLook()
        {
            int look = PlayerProfile.Look;
            for (int i = 0; i < swatches.Length; i++)
                if (swatches[i] != null) swatches[i].color = PlayerProfile.ColorOf(look, (PlayerProfile.Part)i);
            if (displayFighter != null) displayFighter.SetLook(look);
        }

        void DressDisplayFighter()
        {
            var health = FindFirstObjectByType<RednessHealth>();
            if (health == null) return;

            for (int i = 0; i < 4; i++)
            {
                Vector3 local = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.95f, 1.45f), 0.4f);
                health.ApplyHit(0.09f, health.transform.TransformPoint(local), null);
            }
        }

        void SaveName()
        {
            if (nameField != null) PlayerProfile.Name = nameField.text;
        }

        void Play()
        {
            SaveName();
            UnityEngine.SceneManagement.SceneManager.LoadScene(arenaSceneName);
        } // offline match: straight into the Arena (loading screen only at game start)

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
