using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Title screen built from code: Play against bots,
    /// difficulty and Quit, plus a splatted fighter on display.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] string arenaSceneName = "Arena";

        Text difficultyLabel, difficultyHint, statusText, controlsLabel;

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

            UIFactory.CreateButton("Play", p, "PLAY", new Vector2(0.5f, 1f), new Vector2(0f, -410f),
                new Vector2(520f, 84f), UIFactory.TomatoRed, Play, 36);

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
                "WASD move   Mouse aim   Left Click throw\nShift sprint   Space jump   Esc pause",
                19, UIFactory.Cream, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(600f, 56f));
            help.horizontalOverflow = HorizontalWrapMode.Wrap;
            help.fontStyle = FontStyle.Normal;

        }

        void Update()
        {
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
            if (difficultyHint != null) difficultyHint.text = GameSettings.Describe(d) + "";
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

        void Play()
        {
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
