using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// In-match HUD: team alive counts, round timer, kill feed, crosshair with charge ring, shirt redness meter,
    /// tomato count, name tags, banners, pause and match-over screens (+ Leaderboard and MobileControls).
    /// The UI lives in the Arena scene under "HUD Canvas" as normal objects you can move and restyle:
    /// right-click this component > "Build HUD (Edit Mode)" to (re)create it, then save the scene.
    /// Name tags are copies of the saved "TagTemplate" (one per player, made when players join).
    /// </summary>
    public class HUD : MonoBehaviour
    {
        const string CanvasName = "HUD Canvas";
        const float RednessBarWidth = 340f;
        const int FeedRows = 4;
        const float FeedLifetime = 6f;

        [SerializeField] float nameTagRange = 38f;

        struct FeedEntry
        {
            public string Text;
            public Color Color;
            public float Time;
        }

        class NameTag
        {
            public RectTransform Root;
            public Text Label;
            public RectTransform Fill;
        }

        MatchManager match;
        OverShoulderCamera cam;

        // ---- the UI in the scene (filled by "Build HUD (Edit Mode)")
        [Header("HUD objects in the scene (filled by 'Build HUD')")]
        [SerializeField] RectTransform canvasRect;
        [SerializeField] RectTransform tagRoot, tagTemplate;

        [SerializeField] Text timerText, roundText, blueCountText;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("yellowCountText")] Text whiteCountText;
        [SerializeField] List<Image> bluePips = new List<Image>();
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("yellowPips")] List<Image> whitePips = new List<Image>();

        [SerializeField] Text bannerText, promptText, ammoText, rednessText;
        [SerializeField] Text missYouText, missAllText, floodText, roomText;
        [SerializeField] RectTransform rednessFill;

        [SerializeField] RectTransform crosshair;
        [SerializeField] List<Image> crossParts = new List<Image>();
        [SerializeField] Image chargeRing;
        float hitMarkerUntil;

        [SerializeField] Image damageFlash;
        float damageAlpha;

        readonly List<FeedEntry> feed = new List<FeedEntry>();
        [SerializeField] List<Image> feedBackgrounds = new List<Image>();
        [SerializeField] List<Image> feedDots = new List<Image>();
        [SerializeField] List<Text> feedTexts = new List<Text>();

        [SerializeField] GameObject pausePanel, matchOverPanel;
        [SerializeField] Button resumeButton, pauseMenuButton, rematchButton, matchOverMenuButton;
        [SerializeField] Leaderboard leaderboard;
        [SerializeField] MobileControls mobile;
        bool touchPauseOpen;
        [SerializeField] Text matchOverTitle, matchOverScore;

        readonly Dictionary<TeamMember, NameTag> tags = new Dictionary<TeamMember, NameTag>();
        readonly List<TeamMember> scratch = new List<TeamMember>();

        MatchState lastState = MatchState.Countdown;
        float slamBannerUntil;
        bool subscribed;

        void Start()
        {
            cam = FindFirstObjectByType<OverShoulderCamera>();

            // Use the HUD saved in the scene; only build it here if the scene has none yet.
            if (canvasRect == null)
            {
                Debug.LogWarning("[HUD] 'HUD Canvas' is not saved in the scene, building it at runtime. Right-click the HUD component > Build HUD (Edit Mode) to save it.");
                BuildUI();
            }
            else UIFactory.EnsureEventSystem();

            EnsurePips(Team.Blue, bluePips);
            EnsurePips(Team.White, whitePips);
            WireButtons();
            if (mobile != null) mobile.OnPause = () => touchPauseOpen = true;

            RednessHealth.AnyHit += OnAnyHit;
            TrySubscribe();
        }

        /// <summary>Button actions are hooked up here (not saved in the scene), so they work for the saved HUD too.</summary>
        void WireButtons()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(() =>
            {
                if (TouchInput.Active) touchPauseOpen = false;
                else PlayerController.SetCursorLocked(true);
            });
            if (pauseMenuButton != null) pauseMenuButton.onClick.AddListener(() => { if (match != null) match.QuitToMenu(); });
            if (rematchButton != null) rematchButton.onClick.AddListener(() => { if (match != null) match.Rematch(); });
            if (matchOverMenuButton != null) matchOverMenuButton.onClick.AddListener(() => { if (match != null) match.QuitToMenu(); });
        }

        /// <summary>The scene saves 4 pips per team; if a match has more players per team, copy the last pip.</summary>
        void EnsurePips(Team team, List<Image> pips)
        {
            var m = MatchManager.Instance;
            if (m == null || pips.Count == 0) return;
            while (pips.Count < m.PlayersPerTeam)
            {
                var last = pips[pips.Count - 1];
                var copy = Instantiate(last, last.transform.parent);
                copy.name = "Pip" + pips.Count;
                copy.rectTransform.anchoredPosition = last.rectTransform.anchoredPosition + new Vector2(40f, 0f);
                pips.Add(copy);
            }
        }

#if UNITY_EDITOR
        /// <summary>Builds the HUD as real objects under "HUD Canvas" so you can see and edit it without Play mode.</summary>
        [ContextMenu("Build HUD (Edit Mode)")]
        public void BuildInEditor() => BuildInEditor(true);

        public void BuildInEditor(bool ask)
        {
            if (Application.isPlaying) { Debug.LogWarning("[HUD] Stop Play mode first."); return; }
            var old = transform.Find(CanvasName);
            if (old != null)
            {
                if (ask && !UnityEditor.EditorUtility.DisplayDialog("Build HUD", "This replaces 'HUD Canvas' (and your edits in it). Continue?", "Build", "Cancel")) return;
                UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);
            }
            UnityEditor.Undo.RecordObject(this, "Build HUD");
            bluePips.Clear(); whitePips.Clear(); crossParts.Clear();
            feedBackgrounds.Clear(); feedDots.Clear(); feedTexts.Clear();
            BuildUI();
            UnityEditor.Undo.RegisterCreatedObjectUndo(canvasRect.gameObject, "Build HUD");

            // The Arena needs its own EventSystem for the HUD buttons (another open scene's one doesn't count).
            bool sceneHasEventSystem = false;
            foreach (var r in gameObject.scene.GetRootGameObjects())
                if (r.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true) != null) sceneHasEventSystem = true;
            if (!sceneHasEventSystem)
            {
                var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(es, gameObject.scene);
                UnityEditor.Undo.RegisterCreatedObjectUndo(es, "Build HUD");
            }

            UnityEditor.EditorUtility.SetDirty(this);
            if (leaderboard != null) UnityEditor.EditorUtility.SetDirty(leaderboard);
            if (mobile != null) UnityEditor.EditorUtility.SetDirty(mobile);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[HUD] HUD built under 'HUD Canvas'. Move/restyle it freely (keep the names). Save the scene with Ctrl+S.");
        }
#endif

        void OnDestroy()
        {
            RednessHealth.AnyHit -= OnAnyHit;
            if (subscribed && match != null) match.Elimination -= OnElimination;
        }

        void TrySubscribe()
        {
            if (subscribed) return;
            match = MatchManager.Instance;
            if (match == null) return;
            match.Elimination += OnElimination;
            subscribed = true;
        }

        // ------------------------------------------------------------------ build

        void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas(CanvasName, 10);
            canvas.transform.SetParent(transform, false);
            canvasRect = (RectTransform)canvas.transform;
            Transform root = canvas.transform;

            tagRoot = UIFactory.Stretch("NameTags", root);
            tagTemplate = BuildTagTemplate(tagRoot);

            var flashRect = UIFactory.Stretch("DamageFlash", root);
            damageFlash = flashRect.gameObject.AddComponent<Image>();
            damageFlash.raycastTarget = false;
            damageFlash.color = new Color(0.8f, 0.08f, 0.05f, 0f);

            // Fiesta: papel picado across the top of the screen
            UIFactory.CreateBunting("Bunting", root, 0f, 2300f, 46f);

            int pips = MatchManager.Instance != null ? MatchManager.Instance.PlayersPerTeam : 4;
            BuildTeamPanel(root, Team.Blue, new Vector2(0f, 1f), new Vector2(32f, -28f), pips, bluePips, out blueCountText);
            BuildTeamPanel(root, Team.White, new Vector2(1f, 1f), new Vector2(-32f, -28f), pips, whitePips, out whiteCountText);

            // Timer
            var timerPanel = UIFactory.CreatePanel("TimerPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(300f, 116f));
            timerText = UIFactory.CreateText("Timer", timerPanel.transform, "2:30", 58, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(280f, 64f));
            roundText = UIFactory.CreateText("Round", timerPanel.transform, "ROUND 1", 22, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(280f, 30f));

            // Kill feed
            for (int i = 0; i < FeedRows; i++)
            {
                var bg = UIFactory.CreatePanel($"Feed{i}", root, new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-32f, -158f - i * 54f), new Vector2(430f, 46f));
                var dot = UIFactory.CreateImage("Dot", bg.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(18f, 18f), Color.white, RuntimeSprites.Circle);
                var text = UIFactory.CreateText("Text", bg.transform, "", 24, Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(370f, 40f));
                bg.gameObject.SetActive(false);
                feedBackgrounds.Add(bg);
                feedDots.Add(dot);
                feedTexts.Add(text);
            }

            // Banner + prompt
            bannerText = UIFactory.CreateText("Banner", root, "", 110, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1600f, 200f), true);
            promptText = UIFactory.CreateText("Prompt", root, "", 32, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(1200f, 50f), true);

            BuildCrosshair(root);
            BuildMissPanel(root);
            roomText = UIFactory.CreateText("Room", root, "", 26, new Color(1f, 0.82f, 0.25f), TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 156f), new Vector2(420f, 34f), true);
            BuildRednessPanel(root);
            BuildAmmoPanel(root);
            BuildPausePanel(root);
            BuildMatchOverPanel(root);

            leaderboard = GetComponent<Leaderboard>();
            if (leaderboard == null) leaderboard = gameObject.AddComponent<Leaderboard>();
            leaderboard.Build(root);

            // On-screen joystick + throw button (phones, tablets, touch screens, or forced on in the menu).
            // Always saved in the scene; MobileControls shows it only when touch controls are on.
            mobile = GetComponent<MobileControls>();
            if (mobile == null) mobile = gameObject.AddComponent<MobileControls>();
            mobile.Build(root);
        }

        void BuildTeamPanel(Transform root, Team team, Vector2 anchor, Vector2 position, int pipCount,
            List<Image> pips, out Text countText)
        {
            bool left = anchor.x < 0.5f;
            var panel = UIFactory.CreatePanel($"Team{team}", root, anchor, anchor, position, new Vector2(430f, 116f));
            UIFactory.CreateText("Label", panel.transform, $"TEAM {TeamInfo.GetName(team)}", 28, TeamInfo.GetLabelColor(team),
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(300f, 34f));

            for (int i = 0; i < pipCount; i++)
            {
                var pip = UIFactory.CreateImage($"Pip{i}", panel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(22f + i * 40f, 18f), new Vector2(30f, 30f), TeamInfo.GetColor(team), RuntimeSprites.Circle);
                pips.Add(pip);
            }

            countText = UIFactory.CreateText("Count", panel.transform, $"{pipCount}/{pipCount}", 46, Color.white,
                TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 10f), new Vector2(120f, 60f));
            if (!left) countText.alignment = TextAnchor.LowerRight;
        }

        void BuildCrosshair(Transform root)
        {
            crosshair = UIFactory.CreateRect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(120f, 120f));

            chargeRing = UIFactory.CreateImage("ChargeRing", crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(78f, 78f), new Color(1f, 0.82f, 0.25f), RuntimeSprites.Ring);
            chargeRing.type = Image.Type.Filled;
            chargeRing.fillMethod = Image.FillMethod.Radial360;
            chargeRing.fillOrigin = (int)Image.Origin360.Top;
            chargeRing.fillClockwise = true;
            chargeRing.fillAmount = 0f;

            crossParts.Add(UIFactory.CreateImage("Dot", crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(7f, 7f), Color.white, RuntimeSprites.Circle));
            Vector2[] offsets = { new Vector2(0f, 20f), new Vector2(0f, -20f), new Vector2(20f, 0f), new Vector2(-20f, 0f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2 size = i < 2 ? new Vector2(4f, 14f) : new Vector2(14f, 4f);
                crossParts.Add(UIFactory.CreateImage($"Tick{i}", crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    offsets[i], size, Color.white));
            }
        }

        void BuildMissPanel(Transform root)
        {
            var panel = UIFactory.CreatePanel("MissPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -154f), new Vector2(560f, 108f));
            missYouText = UIFactory.CreateText("You", panel.transform, "", 22, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(500f, 32f));
            floodText = UIFactory.CreateText("Flood", panel.transform, "", 22, new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 32f));
            missAllText = UIFactory.CreateText("All", panel.transform, "", 22, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(540f, 32f));
        }

        void UpdateMissPanel(TeamMember local)
        {
            var you = MatchStats.For(local);
            missYouText.text = $"YOU  missed {you.Misses} of {you.Hits + you.Misses}  ({Mathf.RoundToInt(you.MissRatio * 100f)}%)";
            var all = MatchStats.All;
            float street = GroundPaint.Instance != null ? GroundPaint.Instance.Coverage : 0f;
            var flood = TomatoFlood.Instance;
            if (flood == null) floodText.text = "";
            else if (!flood.Flooding && flood.Depth < 0.005f)
                floodText.text = $"STREET TURNING RED {Mathf.RoundToInt(flood.StreetRedness * 100f)}%   ({GameSettings.Name(flood.ActiveDifficulty)})";
            else
                floodText.text = $"TOMATO FLOOD {Mathf.RoundToInt(flood.Depth * 100f)} cm   ({GameSettings.Name(flood.ActiveDifficulty)})";
            missAllText.text = $"ALL  {all.OnGround} on the ground  ({Mathf.RoundToInt(all.MissRatio * 100f)}% miss)   STREET {Mathf.RoundToInt(street * 100f)}% RED";
        }

        void BuildRednessPanel(Transform root)
        {
            var panel = UIFactory.CreatePanel("ShirtPanel", root, Vector2.zero, Vector2.zero, new Vector2(32f, 32f), new Vector2(420f, 110f));
            UIFactory.CreateText("Label", panel.transform, "YOUR SHIRT", 24, UIFactory.Cream, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -16f), new Vector2(200f, 30f));
            rednessText = UIFactory.CreateText("Percent", panel.transform, "0% RED", 28, Color.white, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -14f), new Vector2(200f, 32f));

            var bar = UIFactory.CreateImage("Bar", panel.transform, Vector2.zero, Vector2.zero, new Vector2(40f, 24f),
                new Vector2(RednessBarWidth, 22f), new Color(0.97f, 0.96f, 0.93f));
            var fill = UIFactory.CreateImage("Fill", bar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(0f, 22f), UIFactory.TomatoRed);
            rednessFill = fill.rectTransform;
        }

        void BuildAmmoPanel(Transform root)
        {
            var panel = UIFactory.CreatePanel("AmmoPanel", root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-32f, 32f), new Vector2(300f, 110f));
            UIFactory.CreateImage("TomatoIcon", panel.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(58f, 58f), UIFactory.TomatoRed, RuntimeSprites.Circle);
            ammoText = UIFactory.CreateText("Ammo", panel.transform, "100/100", 44, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 4f), new Vector2(196f, 60f)); // fits "100/100"
            UIFactory.CreateText("Label", panel.transform, "TOMATOES", 20, UIFactory.Cream, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -14f), new Vector2(140f, 26f));
        }

        void BuildPausePanel(Transform root)
        {
            var overlay = UIFactory.Stretch("PausePanel", root);
            var img = overlay.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.55f);
            pausePanel = overlay.gameObject;

            UIFactory.CreateText("Title", overlay, "PAUSED", 96, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(800f, 120f), true);
            // (button actions are added in WireButtons)
            resumeButton = UIFactory.CreateButton("Resume", overlay, "RESUME", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f),
                new Vector2(420f, 90f), UIFactory.TomatoRed, null);
            pauseMenuButton = UIFactory.CreateButton("Menu", overlay, "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(0f, -90f),
                new Vector2(420f, 80f), UIFactory.DarkButton, null);
            pausePanel.SetActive(false);
        }

        void BuildMatchOverPanel(Transform root)
        {
            var overlay = UIFactory.Stretch("MatchOverPanel", root);
            var img = overlay.gameObject.AddComponent<Image>();
            img.color = new Color(0.12f, 0.02f, 0.01f, 0.7f);
            matchOverPanel = overlay.gameObject;

            // Title on top, the leaderboard in the middle (drawn by Leaderboard), buttons at the bottom.
            matchOverTitle = UIFactory.CreateHeading("Title", overlay, "", 110, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 455f), new Vector2(1400f, 130f));
            matchOverScore = UIFactory.CreateText("Score", overlay, "", 32, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 385f), new Vector2(1400f, 50f));
            rematchButton = UIFactory.CreateButton("Rematch", overlay, "REMATCH", new Vector2(0.5f, 0.5f), new Vector2(-230f, -475f),
                new Vector2(400f, 84f), UIFactory.TomatoRed, null);
            matchOverMenuButton = UIFactory.CreateButton("Menu", overlay, "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(230f, -475f),
                new Vector2(400f, 84f), UIFactory.DarkButton, null);
            matchOverPanel.SetActive(false);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            TrySubscribe();
            if (match == null) return;

            if (match.State != lastState)
            {
                if (match.State == MatchState.Playing) slamBannerUntil = Time.time + 1.3f;
                lastState = match.State;
            }

            var local = match.LocalPlayer;
            UpdateTopBar();
            UpdateBanner();
            UpdateLocalPlayer(local);
            UpdateMissPanel(local);
            UpdateFeed();
            UpdateNameTags(local);
            UpdatePanels(local);

            damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, Time.deltaTime * 1.6f);
            damageFlash.color = new Color(0.8f, 0.08f, 0.05f, damageAlpha);
        }

        void UpdateTopBar()
        {
            int seconds = Mathf.CeilToInt(match.TimeLeft);
            timerText.text = $"{seconds / 60}:{seconds % 60:00}";
            timerText.color = match.State == MatchState.Playing && seconds <= 10 ? UIFactory.TomatoRed : Color.white;
            roundText.text = $"RONDA {match.Round}     {match.Wins(Team.Blue)} - {match.Wins(Team.White)}";

            FillPips(Team.Blue, bluePips, blueCountText);
            FillPips(Team.White, whitePips, whiteCountText);
        }

        void FillPips(Team team, List<Image> pips, Text countText)
        {
            scratch.Clear();
            foreach (var f in match.Fighters)
                if (f != null && f.Team == team) scratch.Add(f);

            int alive = 0;
            for (int i = 0; i < pips.Count; i++)
            {
                bool exists = i < scratch.Count;
                pips[i].enabled = exists;
                if (!exists) continue;
                bool isAlive = scratch[i].IsAlive;
                if (isAlive) alive++;
                pips[i].color = isAlive ? TeamInfo.GetColor(team) : new Color(0.84f, 0.18f, 0.12f, 0.55f);
            }
            countText.text = $"{alive}/{scratch.Count}";
        }

        void UpdateBanner()
        {
            // Leaderboard pops up between rounds and at the end; the banner moves above it.
            bool board = match.State == MatchState.RoundOver || match.State == MatchState.MatchOver;
            if (leaderboard != null) leaderboard.AutoShow = board;
            bannerText.rectTransform.anchoredPosition = board ? new Vector2(0f, 445f) : new Vector2(0f, 170f);
            bannerText.fontSize = board ? 72 : 110;

            switch (match.State)
            {
                case MatchState.Countdown:
                    bannerText.text = $"¡{Mathf.Max(1, Mathf.CeilToInt(match.CountdownLeft))}!";
                    bannerText.color = UIFactory.Cream;
                    break;
                case MatchState.Playing:
                    bannerText.text = Time.time < slamBannerUntil ? "¡A TOMATAZOS!" : "";
                    bannerText.color = UIFactory.Saffron;
                    break;
                case MatchState.RoundOver:
                    var w = match.LastRoundWinner;
                    bannerText.text = w.HasValue ? $"¡OLÉ!  {TeamInfo.GetName(w.Value)} WINS THE ROUND" : "¡EMPATE!  DRAW";
                    bannerText.color = w.HasValue ? TeamInfo.GetLabelColor(w.Value) : Color.white;
                    break;
                default:
                    bannerText.text = "";
                    break;
            }
        }

        void UpdateLocalPlayer(TeamMember local)
        {
            if (local == null)
            {
                crosshair.gameObject.SetActive(false);
                return;
            }

            bool alive = local.IsAlive;
            var thrower = local.Thrower;
            var health = local.Health;

            // Remaining tomatoes out of the full 100: white, yellow when low, red when empty.
            ammoText.text = $"{thrower.Ammo}/{thrower.MaxAmmo}";
            ammoText.color = thrower.Ammo == 0 ? UIFactory.TomatoRed
                           : thrower.Ammo <= 25 ? new Color(1f, 0.85f, 0.2f)
                           : Color.white;

            rednessText.text = $"{Mathf.RoundToInt(health.Redness * 100f)}% RED";
            rednessFill.sizeDelta = new Vector2(RednessBarWidth * health.Redness, rednessFill.sizeDelta.y);

            bool showCrosshair = alive && (match.State == MatchState.Playing || match.State == MatchState.Countdown);
            crosshair.gameObject.SetActive(showCrosshair);
            chargeRing.fillAmount = thrower.IsCharging ? Mathf.Max(0.02f, thrower.Charge) : 0f;
            Color crossColor = Time.time < hitMarkerUntil ? UIFactory.TomatoRed : Color.white;
            foreach (var part in crossParts) part.color = crossColor;

            string prompt = "";
            if (match.State == MatchState.Countdown)
            {
                prompt = $"Round {match.Round}: get ready!";
            }
            else if (match.State == MatchState.Playing)
            {
                if (!alive)
                {
                    var spectated = cam != null && cam.Target != null ? cam.Target.GetComponent<TeamMember>() : null;
                    prompt = spectated != null && spectated != local
                        ? $"Your shirt is fully red. You're out!  Watching {spectated.DisplayName}"
                        : "Your shirt is fully red. You're out!";
                }
                else if (Time.time - thrower.LastRestockTime < 1.2f && thrower.LastRestockGiven > 0)
                {
                    prompt = $"+{thrower.LastRestockGiven} tomatoes!";
                }
                else if (thrower.NearCrate && thrower.Ammo < thrower.MaxAmmo)
                {
                    float left = Mathf.Max(0f, (1f - thrower.RestockProgress) * thrower.RestockTime);
                    prompt = thrower.RestockProgress > 0f
                        ? $"Restocking tomatoes... {left:0.0}s"
                        : "Restocking tomatoes...";
                }
                else if (thrower.Ammo == 0)
                {
                    prompt = "Out of tomatoes! Run to a tomato cart";
                }
            }
            promptText.text = prompt;
        }

        void UpdateFeed()
        {
            feed.RemoveAll(e => Time.time - e.Time > FeedLifetime);
            for (int i = 0; i < FeedRows; i++)
            {
                bool show = i < feed.Count;
                feedBackgrounds[i].gameObject.SetActive(show);
                if (!show) continue;

                var entry = feed[i];
                float age = Time.time - entry.Time;
                float alpha = Mathf.Clamp01(FeedLifetime - age);
                feedTexts[i].text = entry.Text;
                feedTexts[i].color = new Color(1f, 1f, 1f, alpha);
                feedDots[i].color = new Color(entry.Color.r, entry.Color.g, entry.Color.b, alpha);
                var bg = UIFactory.PanelColor;
                feedBackgrounds[i].color = new Color(bg.r, bg.g, bg.b, bg.a * alpha);
            }
        }

        void UpdateNameTags(TeamMember local)
        {
            if (cam == null || cam.Cam == null) return;

            foreach (var f in match.Fighters)
            {
                if (f == null || f == local) continue;
                if (!tags.TryGetValue(f, out var tag))
                {
                    tag = CreateTag(f);
                    tags[f] = tag;
                }

                Vector3 world = f.transform.position + Vector3.up * 2.25f;
                float dist = Vector3.Distance(cam.transform.position, world);
                Vector3 screen = cam.Cam.WorldToScreenPoint(world);
                bool visible = f.IsAlive && dist <= nameTagRange && screen.z > 0f;
                tag.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local2D);
                tag.Root.anchoredPosition = local2D;
                float scale = Mathf.Lerp(1f, 0.6f, dist / nameTagRange);
                tag.Root.localScale = new Vector3(scale, scale, 1f);
                tag.Fill.sizeDelta = new Vector2(100f * f.Health.Redness, tag.Fill.sizeDelta.y);
            }
        }

        /// <summary>The saved name tag look ("TagTemplate", switched off). Each player gets a copy of it.</summary>
        static RectTransform BuildTagTemplate(Transform parent)
        {
            var root = UIFactory.CreateRect("TagTemplate", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(180f, 50f));
            var label = UIFactory.CreateText("Name", root, "Player", 24, Color.white,
                TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(180f, 30f));
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);

            var bar = UIFactory.CreateImage("Bar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero,
                new Vector2(100f, 8f), new Color(0.97f, 0.96f, 0.93f, 0.9f));
            UIFactory.CreateImage("Fill", bar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(0f, 8f), UIFactory.TomatoRed);
            root.gameObject.SetActive(false);
            return root;
        }

        NameTag CreateTag(TeamMember f)
        {
            var root = Instantiate(tagTemplate, tagRoot);
            root.name = $"Tag_{f.DisplayName}";
            var label = root.Find("Name").GetComponent<Text>();
            label.text = f.DisplayName;
            label.color = TeamInfo.GetLabelColor(f.Team);
            var fill = (RectTransform)root.Find("Bar/Fill");
            return new NameTag { Root = root, Label = label, Fill = fill };
        }

        void UpdatePanels(TeamMember local)
        {
            bool matchOver = match.State == MatchState.MatchOver;
            bool paused = TouchInput.Active ? touchPauseOpen : !PlayerController.CursorLocked;
            pausePanel.SetActive(!matchOver && paused);
            if (mobile != null) mobile.Hidden = paused;
            matchOverPanel.SetActive(matchOver);

            if (matchOver && match.MatchWinner.HasValue)
            {
                Team winner = match.MatchWinner.Value;
                bool won = local != null && local.Team == winner;
                matchOverTitle.text = won ? "¡VICTORIA!" : "¡DERROTA!";
                matchOverTitle.color = won ? UIFactory.Saffron : UIFactory.Cream;
                matchOverScore.text =
                    $"{(won ? "YOU WIN" : "YOU LOSE")}  ·  TEAM {TeamInfo.GetName(winner)} WINS  {match.Wins(Team.Blue)} - {match.Wins(Team.White)}";
            }
        }

        // ------------------------------------------------------------------ events

        void OnElimination(TeamMember victim, TeamMember attacker)
        {
            if (victim == null) return;
            string text = attacker != null
                ? $"{attacker.DisplayName} splatted {victim.DisplayName}"
                : $"{victim.DisplayName} is out!";
            feed.Insert(0, new FeedEntry { Text = text, Color = victim.TeamColor, Time = Time.time });
            if (feed.Count > FeedRows) feed.RemoveAt(feed.Count - 1);
        }

        void OnAnyHit(RednessHealth victim, TeamMember attacker)
        {
            if (match == null || match.LocalPlayer == null) return;
            if (victim.gameObject == match.LocalPlayer.gameObject) damageAlpha = 0.35f;
            if (attacker != null && attacker == match.LocalPlayer) hitMarkerUntil = Time.time + 0.25f;
        }
    }
}
