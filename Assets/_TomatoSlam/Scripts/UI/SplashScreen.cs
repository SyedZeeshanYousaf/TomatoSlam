using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Animated "Tomato Slam" splash: warm Spanish sunset, azulejo tile borders, swaying papel picado,
    /// tomatoes raining down and splatting, the title letters popping in one by one, and a
    /// "¡LA TOMATINA!" ribbon. Goes to the main menu after a few seconds (any key / click / tap skips).
    /// </summary>
    public class SplashScreen : MonoBehaviour
    {
        [SerializeField] string nextScene = "MainMenu";
        [SerializeField] float duration = 4.2f;
        [SerializeField] float skipAfter = 0.8f;

        class Letter { public RectTransform Rt; public float Delay; public float T; public float BaseY; }
        class Falling { public RectTransform Rt; public float Vy; public float GroundY; public bool Splatted; public float Life; public Image Img; }

        RectTransform canvasRect, glow, ribbon;
        CanvasGroup fade;
        Image blackout;
        Text prompt;
        readonly List<Letter> letters = new List<Letter>();
        readonly List<Falling> tomatoes = new List<Falling>();
        float time, nextTomato, ribbonT;
        bool leaving;
        AsyncOperation loading;

        void Start()
        {
            Time.timeScale = 1f;
            var canvas = UIFactory.CreateCanvas("Splash Canvas", 100);
            canvasRect = (RectTransform)canvas.transform;
            fade = canvas.gameObject.AddComponent<CanvasGroup>();
            Build(canvas.transform);
        }

        void Build(Transform root)
        {
            // Sunset background
            var bg = UIFactory.Stretch("Background", root).gameObject.AddComponent<Image>();
            bg.color = new Color(0.80f, 0.33f, 0.14f);
            var sky = UIFactory.Stretch("Sky", root).gameObject.AddComponent<Image>();
            sky.sprite = RuntimeSprites.Gradient;
            sky.color = new Color(0.99f, 0.78f, 0.25f, 0.85f);

            glow = UIFactory.CreateImage("SunGlow", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f),
                new Vector2(1100f, 1100f), new Color(1f, 0.93f, 0.6f, 0.55f), RuntimeSprites.SoftGlow).rectTransform;

            // Tile borders + bunting
            UIFactory.CreateTileStrip("TilesTop", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(2200f, 46f), 46f);
            UIFactory.CreateTileStrip("TilesBottom", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2200f, 84f), 84f);
            UIFactory.CreateImage("Street", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f),
                new Vector2(2200f, 160f), new Color(0.86f, 0.62f, 0.42f), null);
            UIFactory.CreateBunting("Bunting", root, -46f, 2000f, 74f);

            // Title letters
            BuildWord(root, "TOMATO", new Vector2(0f, 190f), 190, UIFactory.Cream, 0.35f);
            BuildWord(root, "SLAM", new Vector2(0f, 10f), 230, UIFactory.TomatoRed, 0.35f + 6 * 0.08f);

            // Ribbon
            var rib = UIFactory.CreateRibbon("Ribbon", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f),
                new Vector2(720f, 96f), new Color(0.12f, 0.3f, 0.62f));
            UIFactory.AddTrim(rib.transform, UIFactory.Gold, 8f).color = new Color(1f, 0.84f, 0.35f, 0.7f);
            UIFactory.CreateHeading("Tagline", rib.transform, "¡LA TOMATINA!", 50, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(700f, 90f));
            ribbon = rib.rectTransform;
            ribbon.localScale = Vector3.zero;

            prompt = UIFactory.CreateText("Prompt", root, "Tap or press any key", 26, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(800f, 40f));
            prompt.color = new Color(1f, 1f, 1f, 0f);

            blackout = UIFactory.Stretch("Blackout", root).gameObject.AddComponent<Image>();
            blackout.color = new Color(0.08f, 0.02f, 0.01f, 1f);
            blackout.raycastTarget = false;
        }

        void BuildWord(Transform root, string word, Vector2 centre, int size, Color color, float startDelay)
        {
            float spacing = size * 0.68f;
            float x0 = centre.x - spacing * (word.Length - 1) * 0.5f;
            for (int i = 0; i < word.Length; i++)
            {
                var t = UIFactory.CreateHeading("L_" + word[i], root, word[i].ToString(), size, color, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x0 + i * spacing, centre.y), new Vector2(spacing * 1.4f, size * 1.3f));
                var o = t.GetComponent<Outline>();
                if (o != null) o.effectDistance = new Vector2(6f, -6f);
                t.rectTransform.localScale = Vector3.zero;
                letters.Add(new Letter { Rt = t.rectTransform, Delay = startDelay + i * 0.08f, BaseY = centre.y });
            }
        }

        void SpawnTomato()
        {
            float x = Random.Range(-880f, 880f);
            if (Mathf.Abs(x) < 300f) x += Mathf.Sign(x == 0 ? 1 : x) * 300f; // keep the title readable
            var img = UIFactory.CreateImage("Tomato", canvasRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 620f), new Vector2(64f, 60f), UIFactory.TomatoRed, RuntimeSprites.Circle);
            UIFactory.CreateImage("Stem", img.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f),
                new Vector2(24f, 12f), UIFactory.Olive, RuntimeSprites.Rounded);
            UIFactory.CreateImage("Shine", img.transform, new Vector2(0.3f, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(16f, 12f), new Color(1f, 1f, 1f, 0.45f), RuntimeSprites.Circle);
            img.transform.SetSiblingIndex(7); // in front of the street and bunting, behind the title
            tomatoes.Add(new Falling { Rt = img.rectTransform, Img = img, Vy = Random.Range(-200f, 0f), GroundY = Random.Range(-470f, -390f) });
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            time += dt;

            // fade from black
            if (!leaving) blackout.color = new Color(0.08f, 0.02f, 0.01f, Mathf.Clamp01(1f - time * 2.5f));

            // glow pulse
            float pulse = 1f + 0.04f * Mathf.Sin(time * 2.2f);
            glow.localScale = new Vector3(pulse, pulse, 1f);

            // letters: pop with overshoot, then a gentle wave
            for (int i = 0; i < letters.Count; i++)
            {
                var l = letters[i];
                if (time < l.Delay) continue;
                l.T = Mathf.Min(1f, l.T + dt / 0.45f);
                float s = Overshoot(l.T);
                l.Rt.localScale = new Vector3(s, s, 1f);
                float wave = l.T >= 1f ? Mathf.Sin(time * 3f + i * 0.5f) * 6f : 0f;
                var p = l.Rt.anchoredPosition;
                l.Rt.anchoredPosition = new Vector2(p.x, l.BaseY + wave);
                l.Rt.localRotation = Quaternion.Euler(0f, 0f, (1f - l.T) * 25f * (i % 2 == 0 ? 1f : -1f));
            }

            // ribbon after the title
            if (time > 1.6f)
            {
                ribbonT = Mathf.Min(1f, ribbonT + dt / 0.5f);
                float rs = Overshoot(ribbonT);
                ribbon.localScale = new Vector3(rs, rs, 1f);
            }

            // raining tomatoes
            if (time > 0.3f && time < duration && time >= nextTomato)
            {
                nextTomato = time + Random.Range(0.12f, 0.3f);
                SpawnTomato();
            }
            for (int i = tomatoes.Count - 1; i >= 0; i--)
            {
                var t = tomatoes[i];
                if (!t.Splatted)
                {
                    t.Vy -= 2400f * dt;
                    var p = t.Rt.anchoredPosition + new Vector2(0f, t.Vy * dt);
                    t.Rt.anchoredPosition = p;
                    t.Rt.Rotate(0f, 0f, 200f * dt);
                    if (p.y <= t.GroundY)
                    {
                        // SPLAT
                        t.Splatted = true;
                        foreach (Transform c in t.Rt) Destroy(c.gameObject);
                        t.Img.sprite = RuntimeSprites.Splat;
                        t.Img.color = new Color(0.78f, 0.1f, 0.06f, 0.95f);
                        t.Rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                        t.Rt.sizeDelta = new Vector2(150f, 70f);
                        t.Rt.localScale = new Vector3(0.3f, 0.3f, 1f);
                    }
                }
                else
                {
                    t.Life += dt;
                    float s = Mathf.Min(1f, 0.3f + t.Life * 6f);
                    t.Rt.localScale = new Vector3(s, s, 1f);
                }
            }

            // prompt blink
            if (time > 1.8f) prompt.color = new Color(UIFactory.Cream.r, UIFactory.Cream.g, UIFactory.Cream.b, 0.55f + 0.45f * Mathf.Sin(time * 4f));

            bool skip = time > skipAfter && (
                (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame));

            if (!leaving && (time >= duration || skip)) Leave();

            if (leaving)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, 0f, dt * 3f);
                if (fade.alpha <= 0f && loading != null && !loading.allowSceneActivation) loading.allowSceneActivation = true;
            }
        }

        void Leave()
        {
            leaving = true;
            loading = SceneManager.LoadSceneAsync(nextScene);
            if (loading != null) loading.allowSceneActivation = false;
            else SceneManager.LoadScene(nextScene);
        }

        static float Overshoot(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.9f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
