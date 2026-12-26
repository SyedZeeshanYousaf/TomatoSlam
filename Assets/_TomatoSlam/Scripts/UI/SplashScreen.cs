using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Splash + loading screen (opens the GameLobby). Shows the Tomato Slam artwork full-screen and turns its loading bar into a real one:
    /// the red fill grows with the actual loading progress of the main menu, the tomato rolls along the end of the
    /// fill with its sparks pulsing, "LOADING 45%" counts up and gameplay tips rotate underneath.
    /// Art lives in Assets/_TomatoSlam/Resources/Splash (background, bar frame, fill, tomato, sparks).
    /// </summary>
    public class SplashScreen : MonoBehaviour
    {
        public const string LoadingSceneName = "Loading";

        /// <summary>True once the start-up loading screen has been shown (so the menu doesn't show it again).</summary>
        public static bool FirstLoadDone { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => FirstLoadDone = false;

        /// <summary>
        /// Game start: the loading screen covers the main menu while it gets ready, then fades away.
        /// Works whichever scene you press Play in (no dependency on the Build Settings scene list).
        /// </summary>
        public static void ShowOverCurrentScene(System.Action whenComplete = null)
        {
            FirstLoadDone = true;
            Spawn(null).onComplete = whenComplete;
        }

        /// <summary>Go to a scene through the loading screen (it stays on top until the new scene is ready).</summary>
        public static void LoadVia(string scene) => Spawn(scene);

        static SplashScreen Spawn(string scene)
        {
            var go = new GameObject("[Loading Screen]");
            var s = go.AddComponent<SplashScreen>();
            s.nextScene = scene;
            return s;
        }

        /// <summary>Runs once the bar has reached 100% (e.g. builds the main menu), just before the overlay fades.</summary>
        System.Action onComplete;

        [SerializeField] string nextScene = "GameLobby";
        [Tooltip("The bar never fills faster than this (seconds), so the splash is always seen.")]
        [SerializeField] float minimumDuration = 3f;

        // Layout in the artwork's own pixels (1672 x 941, origin top-left).
        const float ArtW = 1672f, ArtH = 941f;
        static readonly Vector2 FramePos = new Vector2(370f, 638f);
        static readonly Vector2 FillPos = new Vector2(401f, 687f);
        const float FillMin = 66f, FillMax = 767f, FillHeight = 66f;
        const float TomatoY = 728f, TomatoRadius = 70f;
        static readonly Vector2 SparkOffset = new Vector2(22f, -128f); // from the tomato centre to the sparks' top-left

        static readonly string[] Tips =
        {
            "Hold to charge a stronger throw, release to slam!",
            "A shirt that's 100% red is out of the round.",
            "Stand next to a crate to refill your tomatoes.",
            "Missed tomatoes paint the street red... then the flood comes!",
            "Wading through tomato juice slows everyone down.",
            "Hold TAB (or the crown) to see the leaderboard.",
            "Change your colours in CUSTOMIZE, from the lobby.",
            "Out of tomatoes? Uncle Fumy's TOMATO SHOP has fresh ones.",
            "Win matches to earn XP and climb from Bronze to Tomato Legend.",
            "Make an account (or use Google) to keep your progress on any phone."
        };

        // The loading screen UI lives in the scene as normal objects under "Loading Canvas".
        // Build it with: right-click this component > Build Loading Screen UI (Edit Mode), then save the scene.
        [Header("Loading screen UI in the scene (filled by 'Build Loading Screen UI')")]
        [SerializeField] RectTransform canvasRect;
        [SerializeField] RectTransform art, bar, fill, tomato, sparks, tipBoard;
        [Tooltip("Holds the bar, LOADING text and tips. Scaled to FIT the screen (never cut off), while 'Art' (the background) FILLS it.")]
        [SerializeField] RectTransform ui;
        [SerializeField] Image blackout, sparksImg;
        [SerializeField] Text loadingText, tipText;
        [SerializeField] CanvasGroup barGroup, rootGroup;
        AsyncOperation loading;

        // Tomato SFX: thick tomato sauce bubbling for the whole bar (pitch rises a little as it fills), a big splat at 100%.
        // Both live on the "Loading Sound" object in the scene (edit the clips there).
        [Header("Sound")]
        [SerializeField] AudioSource stretch;
        [SerializeField] AudioClip splatClip;
        [Tooltip("Little truck horn: 'beep-beep' when the truck sets off and when it arrives at 100% (replaces the splat).")]
        [SerializeField] AudioClip hornClip;

        [Header("Tomato truck (drives on top of the bar)")]
        [Tooltip("The truck's wheels (they spin with the distance driven). Empty = the old rolling tomato.")]
        [SerializeField] RectTransform[] wheels;
        const float TruckY = 722f, WheelRadius = 20f;   // truck bottom (art px from the top): wheels sit on the red fill
        bool hornedStart;
        void OnDestroy() { MusicPlayer.Master = 1f; }   // music back to full volume after loading
        static AudioClip Sfx(string name) => Resources.Load<AudioClip>("Splash/Sfx/" + name);
        float time, shown, lastFillWidth, tomatoAngle, tipTimer, doneTimer = -1f;
        int tipIndex;
        bool activated, fadingOut;

        void Start()
        {
            FirstLoadDone = true;
            DontDestroyOnLoad(gameObject); // stay on top while the next scene loads underneath

            // Use the UI saved in the scene. Only when there is none (e.g. Play pressed straight in GameLobby,
            // which spawns this overlay from code) is it built here as a fallback.
            if (canvasRect == null) CreateUI();

            // start state (the edit-mode preview shows the bar half full; Play always starts from 0)
            time = 0f; shown = 0f; lastFillWidth = 0f; tomatoAngle = 0f;
            blackout.color = new Color(0.08f, 0.02f, 0.01f, 1f);
            barGroup.alpha = 0f;
            rootGroup.alpha = 1f;
            rootGroup.blocksRaycasts = true;
            loadingText.text = "LOADING 0%";
            tipIndex = Random.Range(0, Tips.Length);
            tipText.text = Tips[tipIndex];
            SetProgress(0f);

            if (splatClip == null) splatClip = Sfx("squishsplat_impact");   // fallback if not set in the scene
            if (stretch == null)                                                // fallback if the scene object is missing
            {
                var clip = Sfx("loading_stretch");
                if (clip != null) { stretch = gameObject.AddComponent<AudioSource>(); stretch.clip = clip; }
            }
            if (stretch != null && stretch.clip != null)
            {
                stretch.loop = true;          // the clip loops seamlessly if loading takes longer
                stretch.playOnAwake = false;
                stretch.spatialBlend = 0f;
                stretch.volume = 0f;
                stretch.ignoreListenerPause = true;
                stretch.Play();
            }

            if (!string.IsNullOrEmpty(nextScene))
            {
                loading = SceneManager.LoadSceneAsync(nextScene);
                if (loading != null) loading.allowSceneActivation = false;
            }
        }

        /// <summary>Creates the loading screen UI under this object and links it to the fields above.</summary>
        void CreateUI()
        {
            var canvas = UIFactory.CreateCanvas("Loading Canvas", 1000);
            canvas.transform.SetParent(transform, false);
            canvasRect = (RectTransform)canvas.transform;
            rootGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            Build(canvas.transform);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Builds the loading screen UI as real objects in the scene (Canvas, artwork, bar, tomato, tip board, texts),
        /// using the PNGs in Resources/Splash and Art/Textures/MenuUI, so you can see and edit it without Play mode.
        /// </summary>
        [ContextMenu("Build Loading Screen UI (Edit Mode)")]
        void BakeInEditor()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Loading] Stop Play mode first."); return; }
            var old = transform.Find("Loading Canvas");
            if (old != null)
            {
                if (!UnityEditor.EditorUtility.DisplayDialog("Build Loading Screen UI",
                        "This replaces 'Loading Canvas' (and your edits in it). Continue?", "Build", "Cancel")) return;
                UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);
            }

            bool hadEventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null;
            UnityEditor.Undo.RecordObject(this, "Build Loading Screen UI");
            CreateUI();
            UnityEditor.Undo.RegisterCreatedObjectUndo(canvasRect.gameObject, "Build Loading Screen UI");
            if (!hadEventSystem)
            {
                var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
                if (es != null) UnityEditor.Undo.RegisterCreatedObjectUndo(es.gameObject, "Build Loading Screen UI");
            }

            // Edit-mode preview: the screen as it looks mid-load. Play mode resets all of this on its first frame.
            blackout.color = new Color(0.08f, 0.02f, 0.01f, 0f);
            barGroup.alpha = 1f;
            float s = Mathf.Max(1920f / ArtW, 1080f / ArtH); // fill the 1920x1080 reference screen
            art.localScale = new Vector3(s, s, 1f);
            float f = Mathf.Min(1920f / ArtW, 1080f / ArtH); // the UI layer fits it
            if (ui != null) ui.localScale = new Vector3(f, f, 1f);
            shown = 1f; lastFillWidth = 0f; tomatoAngle = 0f;
            SetProgress(0.45f);
            shown = 0f;
            loadingText.text = "LOADING 45%";

            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Loading] Loading screen UI built under 'Loading Canvas'. Move/restyle it freely (keep the names). Save the scene with Ctrl+S.");
        }
#endif

#if UNITY_EDITOR
        /// <summary>
        /// Saved scene: moves Bar, LOADING text and TipBoard out of "Art" into a new "UI" layer (fits the screen),
        /// keeping their positions and your edits. Does nothing if the UI layer already exists.
        /// </summary>
        /// <summary>Adds a "Loading Sound" object (AudioSource with the Thick Sauce loop) under this object and links it and the splat clip.</summary>
        public bool AddLoadingSoundInEditor()
        {
            var t = transform.Find("Loading Sound");
            var go = t != null ? t.gameObject : new GameObject("Loading Sound");
            go.transform.SetParent(transform, false);
            var src = go.GetComponent<AudioSource>(); if (src == null) src = go.AddComponent<AudioSource>();
            src.clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_TomatoSlam/Resources/Splash/Sfx/loading_stretch.wav");
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.volume = 0f; src.ignoreListenerPause = true;
            var so = new UnityEditor.SerializedObject(this);
            so.FindProperty("stretch").objectReferenceValue = src;
            so.FindProperty("splatClip").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_TomatoSlam/Resources/Splash/Sfx/squishsplat_impact.mp3");
            so.ApplyModifiedPropertiesWithoutUndo();
            return src.clip != null;
        }

        /// <summary>Turns the saved bar tomato into the tomato truck (body + 2 spinning wheels), hides the sparks,
        /// stops the bubbling loop and sets the little horn. Returns false if the art isn't there.</summary>
        public bool TruckInEditor()
        {
            const string dir = "Assets/_TomatoSlam/Resources/Splash/";
            foreach (var n in new[] { "Loading_Truck", "Loading_TruckWheel" })
            {
                var ti = UnityEditor.AssetImporter.GetAtPath(dir + n + ".png") as UnityEditor.TextureImporter;
                if (ti != null && (ti.textureType != UnityEditor.TextureImporterType.Sprite || ti.spriteImportMode != UnityEditor.SpriteImportMode.Single))
                { ti.textureType = UnityEditor.TextureImporterType.Sprite; ti.spriteImportMode = UnityEditor.SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            }
            var body = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "Loading_Truck.png");
            var wheel = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(dir + "Loading_TruckWheel.png");
            if (tomato == null || body == null || wheel == null) return false;

            tomato.name = "Truck";
            var img = tomato.GetComponent<Image>();
            img.sprite = body; img.color = Color.white; img.preserveAspect = true;
            tomato.pivot = new Vector2(0.93f, 0f);       // nose of the truck = head of the fill, bottom on top of the bar
            tomato.sizeDelta = new Vector2(210f, 131f);
            tomato.localRotation = Quaternion.identity;
            foreach (Transform c in tomato) Object.DestroyImmediate(c.gameObject);
            // wheel centres in the truck picture: rear 100 / front 372 of 480 px wide, 246 of 300 px from the top
            float sx = 210f / 480f;
            var list = new System.Collections.Generic.List<RectTransform>();
            foreach (var (n, x) in new[] { ("RearWheel", 100f), ("FrontWheel", 372f) })
            {
                var w = UIFactory.CreateImage(n, tomato, Vector2.zero, new Vector2(0.5f, 0.5f),
                    new Vector2(x * sx, (300f - 246f) * sx), new Vector2(40f, 40f), Color.white, wheel);
                w.raycastTarget = false;
                list.Add(w.rectTransform);
            }
            if (sparks != null) sparks.gameObject.SetActive(false);   // the truck has no sparks

            var so = new UnityEditor.SerializedObject(this);
            so.FindProperty("wheels").arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) so.FindProperty("wheels").GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            so.FindProperty("hornClip").objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "Sfx/Loading_TruckHorn.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
            if (stretch != null)   // the truck's engine putt-putt replaces the bubbling loop
            {
                stretch.clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(dir + "Sfx/Loading_TruckEngine.wav");
                UnityEditor.EditorUtility.SetDirty(stretch);
            }
            SetProgress(0.45f);
            UnityEditor.EditorUtility.SetDirty(this);
            return true;
        }

        public bool SplitUiInEditor()
        {
            if (art == null || ui != null) return false;
            var canvas = art.parent;
            UnityEditor.Undo.RecordObject(this, "Splash UI layer");
            var layer = UIFactory.CreateRect("UI", canvas, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ArtW, ArtH));
            layer.SetSiblingIndex(art.GetSiblingIndex() + 1);   // above the background, below the Blackout fade
            layer.localScale = art.localScale;
            UnityEditor.Undo.RegisterCreatedObjectUndo(layer.gameObject, "Splash UI layer");
            foreach (var t in new Transform[] { bar, loadingText != null ? loadingText.transform : null, tipBoard })
                if (t != null && t.parent == art) UnityEditor.Undo.SetTransformParent(t, layer, false, "Splash UI layer");
            ui = layer;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            return true;
        }
#endif

        static Sprite Load(string name) => Resources.Load<Sprite>("Splash/" + name);

        RectTransform Place(string name, Transform parent, Sprite sprite, Vector2 topLeft, Vector2 size, Vector2 pivot, Color fallback)
        {
            var img = UIFactory.CreateImage(name, parent, new Vector2(0f, 1f), pivot, Vector2.zero, size,
                sprite != null ? Color.white : fallback, sprite != null ? sprite : RuntimeSprites.Rounded);
            img.rectTransform.anchoredPosition = new Vector2(topLeft.x + size.x * pivot.x, -(topLeft.y + size.y * (1f - pivot.y)));
            return img.rectTransform;
        }

        void Build(Transform root)
        {
            var back = UIFactory.Stretch("Back", root).gameObject.AddComponent<Image>();
            back.color = new Color(0.98f, 0.72f, 0.38f);

            // Artwork container in art pixels, scaled to fill the screen (cropping the edges on other aspect ratios).
            art = UIFactory.CreateRect("Art", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ArtW, ArtH));
            var bgSprite = Load("TomatoSlam_LoadingBackground");
            var bg = UIFactory.CreateImage("Background", art, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(ArtW, ArtH), bgSprite != null ? Color.white : new Color(0.98f, 0.72f, 0.38f), bgSprite);
            bg.preserveAspect = false;

            // Bar, LOADING text and tips live in their own layer, sized like the artwork but scaled to FIT the screen,
            // so on wide phones (20:9) or tablets they are never cut off while the background still fills the screen.
            ui = UIFactory.CreateRect("UI", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ArtW, ArtH));

            // Loading bar
            bar = UIFactory.CreateRect("Bar", ui, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(ArtW, ArtH));
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            Place("Frame", bar, Load("LoadingBarFrame"), FramePos, new Vector2(822f, 152f), new Vector2(0.5f, 0.5f), UIFactory.Cream);

            var fillSprite = Load("LoadingBarFill");
            var fillImg = UIFactory.CreateImage("Fill", bar, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(FillPos.x, -(FillPos.y + FillHeight * 0.5f)), new Vector2(FillMin, FillHeight),
                fillSprite != null ? Color.white : UIFactory.TomatoRed, fillSprite != null ? fillSprite : RuntimeSprites.Rounded);
            fillImg.type = Image.Type.Sliced;
            fill = fillImg.rectTransform;

            var tomatoSprite = Load("LoadingTomato");
            var tomatoImg = UIFactory.CreateImage("Tomato", bar, new Vector2(0f, 1f), new Vector2(0.5f, 0.432f),
                Vector2.zero, new Vector2(152f, 176f), tomatoSprite != null ? Color.white : UIFactory.TomatoRed,
                tomatoSprite != null ? tomatoSprite : RuntimeSprites.Circle);
            tomato = tomatoImg.rectTransform;

            var sparkSprite = Load("LoadingSparks");
            sparksImg = UIFactory.CreateImage("Sparks", bar, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero,
                new Vector2(130f, 150f), sparkSprite != null ? Color.white : new Color(0, 0, 0, 0), sparkSprite);
            sparks = sparksImg.rectTransform;

            loadingText = UIFactory.CreateHeading("Loading", ui, "LOADING 0%", 46, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(ArtW * 0.5f - 40f, -818f), new Vector2(900f, 64f));
            // tip board: dark wooden pill with a tomato and a "TIP" plank, the tip text fades between tips
            tipBoard = UIFactory.CreateImage("TipBoard", ui, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(ArtW * 0.5f - 40f, -884f), new Vector2(1240f, 76f), Color.white, MenuArt.Get(MenuArt.Pill)).rectTransform;
            UIFactory.CreateImage("TipTomato", tipBoard, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 4f),
                new Vector2(78f, 78f), Color.white, MenuArt.Get(MenuArt.IconTomato));
            var tipTag = UIFactory.CreateImage("TipTag", tipBoard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, 2f),
                new Vector2(108f, 50f), MenuKit.Gold, MenuArt.Get(MenuArt.Plank));
            MenuKit.NoDropShadow(UIFactory.CreateHeading("TipTagLabel", tipTag.transform, "TIP", 30, MenuKit.Brown, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(108f, 50f)));
            tipText = UIFactory.CreateHeading("Tip", tipBoard, Tips[0], 28, MenuKit.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 2f), new Vector2(1000f, 60f));
            MenuKit.NoDropShadow(tipText);
            tipIndex = Random.Range(0, Tips.Length);
            tipText.text = Tips[tipIndex];

            blackout = UIFactory.Stretch("Blackout", root).gameObject.AddComponent<Image>();
            blackout.color = new Color(0.08f, 0.02f, 0.01f, 1f);
            blackout.raycastTarget = false;

            SetProgress(0f);
        }

        void SetProgress(float p)
        {
            float w = Mathf.Lerp(FillMin, FillMax, Mathf.Clamp01(p));
            fill.sizeDelta = new Vector2(w, FillHeight);

            float headX = FillPos.x + w;
            float hop = shown < 1f ? Mathf.Abs(Mathf.Sin(time * 9f)) * 5f : 0f;
            if (wheels != null && wheels.Length > 0)
            {
                // The tomato truck drives along the top of the fill, its nose at the head; wheels spin, body bounces.
                tomatoAngle -= (w - lastFillWidth) / WheelRadius * Mathf.Rad2Deg;
                lastFillWidth = w;
                bool driving = shown < 1f;
                tomato.anchoredPosition = new Vector2(headX + 6f, -TruckY + (driving ? Mathf.Abs(Mathf.Sin(time * 13f)) * 3f : 0f));
                tomato.localRotation = Quaternion.Euler(0f, 0f, driving ? Mathf.Sin(time * 11f) * 1.5f : 0f);
                foreach (var wh in wheels) if (wh != null) wh.localRotation = Quaternion.Euler(0f, 0f, tomatoAngle);
            }
            else
            {
                // The tomato rolls on the head of the fill: rotation follows distance travelled.
                tomatoAngle -= (w - lastFillWidth) / TomatoRadius * Mathf.Rad2Deg;
                lastFillWidth = w;
                tomato.anchoredPosition = new Vector2(headX, -TomatoY + hop);
                tomato.localRotation = Quaternion.Euler(0f, 0f, tomatoAngle);
            }

            sparks.anchoredPosition = new Vector2(headX + SparkOffset.x, -TomatoY - SparkOffset.y);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            time += dt;

            // Fit the artwork to the screen (fill, keep aspect).
            Vector2 c = canvasRect.rect.size;
            float zoom = Mathf.Lerp(1.06f, 1f, Mathf.SmoothStep(0f, 1f, time / 1.6f));
            float s = Mathf.Max(c.x / ArtW, c.y / ArtH) * zoom;   // background: fill the screen (edges may be cropped)
            art.localScale = new Vector3(s, s, 1f);
            if (ui != null)
            {
                float fit = Mathf.Min(c.x / ArtW, c.y / ArtH);    // bar, LOADING text, tips: always fully on screen
                ui.localScale = new Vector3(fit, fit, 1f);
            }

            // Fade in, bar rises in
            blackout.color = new Color(0.08f, 0.02f, 0.01f, Mathf.Clamp01(1f - time * 2.5f));
            float barIn = Mathf.SmoothStep(0f, 1f, (time - 0.3f) / 0.5f);
            barGroup.alpha = barIn;
            bar.anchoredPosition = new Vector2(0f, (1f - barIn) * -40f);

            // Progress = real loading, but never faster than the minimum duration.
            float real = loading != null ? Mathf.Clamp01(loading.progress / 0.9f) : 1f;
            float target = Mathf.Min(real, Mathf.Clamp01((time - 0.4f) / Mathf.Max(0.5f, minimumDuration - 0.8f)));
            shown = Mathf.MoveTowards(shown, target, dt * 0.8f);
            SetProgress(shown);
            if (!hornedStart && time > 0.55f && hornClip != null) { hornedStart = true; UISfx.PlayClip(hornClip, 0.55f); }   // beep-beep, off we go

            // Loop on the Loading Sound object (truck engine): fades in with the bar, runs a little faster as it fills, fades out at 100%.
            if (stretch != null)
            {
                float want = shown < 1f && GameSettings.SoundOn ? barIn * 0.9f * UISfx.Volume / 0.7f : 0f;
                stretch.volume = Mathf.MoveTowards(stretch.volume, want, dt * (shown < 1f ? 2f : 6f));
                stretch.pitch = Mathf.Lerp(0.85f, 1.1f, shown);   // stays slow and thick
                MusicPlayer.Master = shown < 1f ? 0.35f : Mathf.MoveTowards(MusicPlayer.Master, 1f, dt);   // music quieter while the sauce bubbles
                if (shown >= 1f && stretch.volume <= 0f && stretch.isPlaying) stretch.Stop();
            }

            // Sparks pulse
            float pulse = 0.9f + 0.15f * Mathf.Abs(Mathf.Sin(time * 7f));
            sparks.localScale = new Vector3(pulse, pulse, 1f);
            sparksImg.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.Sin(time * 11f));

            // Text
            if (shown < 1f)
            {
                loadingText.text = $"LOADING {Mathf.FloorToInt(shown * 100f)}%";
                tipTimer += dt;
                if (tipTimer > 2.8f)
                {
                    tipTimer = 0f;
                    tipIndex = (tipIndex + 1) % Tips.Length;
                    tipText.text = Tips[tipIndex];
                }
                // each new tip pops in
                float pop = 1f + 0.12f * Mathf.Exp(-tipTimer * 10f);
                tipText.rectTransform.localScale = new Vector3(pop, pop, 1f);
            }
            else if (doneTimer < 0f)
            {
                doneTimer = 0f;
                loadingText.text = "¡VAMOS!";
                loadingText.color = UIFactory.Saffron;
                UISfx.Ding(1.12f);
                if (hornClip != null) UISfx.PlayClip(hornClip, 0.6f, 1.08f);   // beep-beep, arrived!
                else UISfx.PlayClip(splatClip, 0.5f);                          // (no truck horn: big tomato SPLAT)
            }

            if (doneTimer >= 0f)
            {
                doneTimer += dt;
                float pop = 1f + 0.25f * Mathf.Exp(-doneTimer * 8f) * Mathf.Sin(doneTimer * 30f);
                loadingText.rectTransform.localScale = new Vector3(pop, pop, 1f);
                if (doneTimer > 0.55f && !activated)
                {
                    activated = true;
                    if (loading != null) loading.allowSceneActivation = true; // switch scenes under the overlay
                    if (onComplete != null) { var done = onComplete; onComplete = null; done(); } // e.g. build the menu now
                }
            }

            // When the new scene is live (or nothing had to load), fade the overlay away.
            if (activated && (loading == null || loading.isDone)) fadingOut = true;
            if (fadingOut)
            {
                rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, 0f, dt * 3f);
                rootGroup.blocksRaycasts = false;
                if (rootGroup.alpha <= 0f) Destroy(gameObject);
            }
        }
    }
}
