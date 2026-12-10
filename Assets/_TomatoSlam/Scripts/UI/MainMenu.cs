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
        InputField roomField;
        Button hostButton, joinButton;

        void Start()
        {
            PlayerController.SetCursorLocked(false);
            BuildUI();
            DressDisplayFighter();
        }

        void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("Menu Canvas", 0);
            Transform root = canvas.transform;

            // Fiesta dressing: papel picado on top, azulejo tiles along the bottom.
            UIFactory.CreateBunting("Bunting", root, 0f, 2300f, 70f);
            UIFactory.CreateTileStrip("Tiles", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2300f, 56f), 56f);

            // On-screen controls: Auto (phones/touch screens) / On (also on PC, for testing) / Off
            var controls = UIFactory.CreateButton("Controls", root, "", new Vector2(1f, 1f), new Vector2(-230f, -125f),
                new Vector2(400f, 62f), UIFactory.DarkButton, CycleControls, 24);
            controlsLabel = controls.GetComponentInChildren<Text>();
            RefreshControls();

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

        void Play() => SceneManager.LoadScene(arenaSceneName);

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
