using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Title screen built from code: Play and Quit, plus a splatted fighter on display.</summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] string arenaSceneName = "Arena";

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

            var panel = UIFactory.CreatePanel("Panel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(90f, 0f), new Vector2(660f, 800f));
            Transform p = panel.transform;

            UIFactory.CreateText("Title", p, "TOMATO\nSLAM", 128, UIFactory.TomatoRed, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(620f, 300f), true);
            UIFactory.CreateText("Tagline", p, "The La Tomatina team battle", 32, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -350f), new Vector2(620f, 40f));

            UIFactory.CreateButton("Play", p, "PLAY  4 v 4", new Vector2(0.5f, 1f), new Vector2(0f, -470f),
                new Vector2(500f, 100f), UIFactory.TomatoRed, Play, 40);
            UIFactory.CreateButton("Quit", p, "QUIT", new Vector2(0.5f, 1f), new Vector2(0f, -590f),
                new Vector2(500f, 80f), UIFactory.DarkButton, Quit);

            var help = UIFactory.CreateText("Controls", p,
                "WASD move   Mouse aim   Hold Left Click to throw\nRight Click cancel   Shift sprint   Space jump   Esc pause",
                21, UIFactory.Cream, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 36f), new Vector2(600f, 70f));
            help.horizontalOverflow = HorizontalWrapMode.Wrap;
            help.fontStyle = FontStyle.Normal;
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
