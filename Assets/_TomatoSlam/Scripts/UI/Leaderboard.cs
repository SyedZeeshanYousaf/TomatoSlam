using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Animated in-match leaderboard ("Tabla de Campeones").
    /// Hold Tab (or gamepad Select/View) to show it; it also pops up by itself between rounds and at match end.
    /// Rows slide in one after another, numbers count up, rows glide to their new place when the ranking
    /// changes, scores pulse when they rise, and the leader wears a bobbing crown.
    /// Score = splats x 10 + outs x 50.
    /// </summary>
    public class Leaderboard : MonoBehaviour
    {
        const int SplatPoints = 10;
        const int OutPoints = 50;
        const float RowHeight = 62f;
        const float RowGap = 8f;
        const float Width = 1040f;

        class Row
        {
            public TeamMember Fighter;
            public RectTransform Root;
            public Image Card, Stripe, Medal;
            public Text Rank, Name, Splats, Outs, Accuracy, Score;
            public RectTransform Crown;
            public float Y, ShownScore, ShownSplats, ShownOuts, Punch;
            public int LastScore = -1;
            public float SlideIn; // 0 = off to the right, 1 = in place
            public float Delay;
            public bool Started;
            public int LastRank = -1;
        }

        public bool AutoShow { get; set; }
        public bool Visible => targetAlpha > 0.5f;

        // ---- saved in the scene by HUD "Build HUD (Edit Mode)". Rows are copies of "RowTemplate", one per player.
        [Header("Leaderboard objects in the scene (filled by 'Build HUD')")]
        [SerializeField] RectTransform root;
        [SerializeField] RectTransform rowsRoot, rowTemplate;
        [SerializeField] CanvasGroup group;
        [SerializeField] Text subtitle;
        [SerializeField] Button homeButton;
        [SerializeField] CanvasGroup homeGroup;
        readonly List<Row> rows = new List<Row>();
        readonly List<Row> sorted = new List<Row>();
        float alpha, targetAlpha, pop = 1f;
        bool wasVisible;
        bool anyCounting;
        float countTickTimer;

        static readonly Color GoldMedal = new Color(0.98f, 0.78f, 0.2f);
        static readonly Color SilverMedal = new Color(0.82f, 0.84f, 0.88f);
        static readonly Color BronzeMedal = new Color(0.8f, 0.5f, 0.25f);

        public static int ScoreOf(TeamMember f)
        {
            var r = MatchStats.For(f);
            return r.Hits * SplatPoints + r.Outs * OutPoints;
        }

        public void Build(Transform canvas)
        {
            root = UIFactory.CreateRect("Leaderboard", canvas, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -10f), new Vector2(Width, 160f + 8 * (RowHeight + RowGap)));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var bg = UIFactory.CreatePanel("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, root.sizeDelta);
            bg.color = new Color(0.27f, 0.05f, 0.04f, 0.96f);

            // azulejo strip under the header
            UIFactory.CreateTileStrip("Tiles", bg.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -100f), new Vector2(Width - 40f, 22f), 22f);

            // ribbon title
            var ribbon = UIFactory.CreateRibbon("Ribbon", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(620f, 84f), UIFactory.TomatoRed);
            UIFactory.AddTrim(ribbon.transform, UIFactory.Gold, 6f).color = new Color(1f, 0.85f, 0.4f, 0.6f);
            UIFactory.CreateHeading("Title", ribbon.transform, "TABLA DE CAMPEONES", 40, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(600f, 70f));
            subtitle = UIFactory.CreateText("Subtitle", bg.transform, "LEADERBOARD", 20, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(600f, 26f));

            // column headers
            float hy = -134f;
            Header(bg.transform, "#", 52f, hy, TextAnchor.MiddleCenter);
            Header(bg.transform, "PLAYER", 120f, hy, TextAnchor.MiddleLeft);
            Header(bg.transform, "SPLATS", 600f, hy, TextAnchor.MiddleCenter);
            Header(bg.transform, "OUTS", 720f, hy, TextAnchor.MiddleCenter);
            Header(bg.transform, "AIM", 830f, hy, TextAnchor.MiddleCenter);
            Header(bg.transform, "SCORE", 950f, hy, TextAnchor.MiddleCenter);

            rowsRoot = UIFactory.CreateRect("Rows", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -160f), new Vector2(Width - 40f, 8 * (RowHeight + RowGap)));

            // HOME button beside the title ribbon (back to the lobby). Clickable whenever the board is shown and the
            // pointer is free (between rounds, match end, touch); it fades with the board.
            homeButton = MenuKit.Pill("HomeButton", root, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, 6f),
                new Vector2(200f, 74f), MenuArt.IconHome, "HOME", 30);
            homeGroup = homeButton.gameObject.AddComponent<CanvasGroup>();
            homeGroup.ignoreParentGroups = true;
            homeGroup.alpha = 0f;
            homeGroup.blocksRaycasts = false;

            rowTemplate = BuildRowTemplate(rowsRoot);
        }

        void Start()
        {
            // the button's action is hooked up here (not saved in the scene)
            if (homeButton != null) homeButton.onClick.AddListener(() =>
            {
                UISfx.Pop();
                if (MatchManager.Instance != null) MatchManager.Instance.QuitToMenu();
                else UnityEngine.SceneManagement.SceneManager.LoadScene("GameLobby");
            });
        }

        /// <summary>The saved row look ("RowTemplate", switched off). Each player gets a copy of it.</summary>
        static RectTransform BuildRowTemplate(Transform parent)
        {
            var t = UIFactory.CreateRect("RowTemplate", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(Width - 40f, RowHeight));
            var card = UIFactory.CreateImage("Card", t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                t.sizeDelta, UIFactory.Cream, RuntimeSprites.Rounded);
            UIFactory.AddTrim(card.transform, UIFactory.Terracotta).color = new Color(UIFactory.Terracotta.r, UIFactory.Terracotta.g, UIFactory.Terracotta.b, 0.7f);
            UIFactory.CreateImage("Team", t, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f),
                new Vector2(12f, RowHeight - 14f), Color.white, RuntimeSprites.Rounded);
            UIFactory.CreateImage("Medal", t, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52f, 0f),
                new Vector2(46f, 46f), new Color(1f, 1f, 1f, 0f), RuntimeSprites.Medal);
            Cell(t, "Rank", 52f, 26, TextAnchor.MiddleCenter, UIFactory.Ink).text = "1";
            Cell(t, "Name", 100f, 26, TextAnchor.MiddleLeft, UIFactory.Ink, 440f).text = "Player";
            Cell(t, "Splats", 580f, 28, TextAnchor.MiddleCenter, UIFactory.Ink).text = "0";
            Cell(t, "Outs", 700f, 28, TextAnchor.MiddleCenter, UIFactory.Ink).text = "0";
            Cell(t, "Aim", 810f, 24, TextAnchor.MiddleCenter, new Color(0.35f, 0.2f, 0.12f)).text = "-";
            Cell(t, "Score", 930f, 32, TextAnchor.MiddleCenter, UIFactory.TomatoRed).text = "0";
            var crown = UIFactory.CreateImage("Crown", t, new Vector2(0f, 0.5f), new Vector2(0.5f, 0f),
                new Vector2(52f, 18f), new Vector2(42f, 42f), UIFactory.Gold, RuntimeSprites.Crown);
            crown.gameObject.SetActive(false);
            t.gameObject.SetActive(false);
            return t;
        }

        static void Header(Transform parent, string text, float x, float y, TextAnchor align)
        {
            UIFactory.CreateText("H_" + text, parent, text, 20, UIFactory.Gold, align,
                new Vector2(0f, 1f), new Vector2(align == TextAnchor.MiddleLeft ? 0f : 0.5f, 0.5f),
                new Vector2(x, y), new Vector2(160f, 28f));
        }

        Row CreateRow(TeamMember f)
        {
            var row = new Row { Fighter = f };
            row.Root = Instantiate(rowTemplate, rowsRoot);
            row.Root.name = "Row_" + f.DisplayName;
            row.Root.gameObject.SetActive(true);

            Transform r = row.Root;
            row.Card = r.Find("Card").GetComponent<Image>();
            row.Stripe = r.Find("Team").GetComponent<Image>();
            row.Stripe.color = f.TeamColor;
            row.Medal = r.Find("Medal").GetComponent<Image>();
            row.Rank = r.Find("Rank").GetComponent<Text>();
            row.Name = r.Find("Name").GetComponent<Text>();
            row.Splats = r.Find("Splats").GetComponent<Text>();
            row.Outs = r.Find("Outs").GetComponent<Text>();
            row.Accuracy = r.Find("Aim").GetComponent<Text>();
            row.Score = r.Find("Score").GetComponent<Text>();
            row.Crown = (RectTransform)r.Find("Crown");
            row.Crown.gameObject.SetActive(false);

            row.Y = -(rows.Count) * (RowHeight + RowGap);
            row.SlideIn = 0f;
            return row;
        }

        static Text Cell(Transform parent, string name, float x, int size, TextAnchor align, Color color, float width = 140f)
        {
            var t = UIFactory.CreateText(name, parent, "", size, color, align, new Vector2(0f, 0.5f),
                new Vector2(align == TextAnchor.MiddleLeft ? 0f : 0.5f, 0.5f), new Vector2(x, 0f), new Vector2(width, 50f));
            return t;
        }

        void SyncRows(MatchManager match)
        {
            foreach (var f in match.Fighters)
            {
                if (f == null) continue;
                bool known = false;
                foreach (var r in rows) if (r.Fighter == f) { known = true; break; }
                if (!known) rows.Add(CreateRow(f));
            }
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (rows[i].Fighter != null) continue;
                Destroy(rows[i].Root.gameObject);
                rows.RemoveAt(i);
            }
        }

        void Update()
        {
            var match = MatchManager.Instance;
            if (root == null || match == null) return;

            bool held = (Keyboard.current != null && Keyboard.current.tabKey.isPressed) ||
                        (Gamepad.current != null && Gamepad.current.selectButton.isPressed) ||
                        TouchInput.BoardHeld;
            targetAlpha = held || AutoShow ? 1f : 0f;

            float dt = Time.unscaledDeltaTime;
            alpha = Mathf.MoveTowards(alpha, targetAlpha, dt * 6f);
            group.alpha = alpha;
            if (homeGroup != null)
            {
                homeGroup.alpha = alpha;
                homeGroup.blocksRaycasts = homeGroup.interactable = alpha > 0.5f;
            }

            bool visible = alpha > 0.01f;
            if (visible && !wasVisible)
            {
                pop = 0.86f;
                SyncRows(match);
                for (int i = 0; i < rows.Count; i++)
                {
                    rows[i].SlideIn = 0f; rows[i].ShownScore = 0f; rows[i].ShownSplats = 0f; rows[i].ShownOuts = 0f;
                    rows[i].Started = false; rows[i].LastRank = -1;
                }

                // SFX: whoosh + guitar strum when the board opens, an "¡olé!" fanfare for the final results
                UISfx.Whoosh();
                if (match.State == MatchState.MatchOver) UISfx.Fanfare();
                else UISfx.Strum();
                SortRows();
                for (int i = 0; i < sorted.Count; i++) { sorted[i].Delay = 0.05f + i * 0.06f; sorted[i].Y = -i * (RowHeight + RowGap); }
            }
            wasVisible = visible;
            if (!visible) return;

            // pop-in with a little overshoot
            pop = Mathf.Lerp(pop, 1f, 1f - Mathf.Exp(-12f * dt));
            root.localScale = new Vector3(pop, pop, 1f);

            SyncRows(match);
            SortRows();
            subtitle.text = match.State == MatchState.MatchOver ? "FINAL RESULTS" :
                            match.State == MatchState.RoundOver ? $"AFTER ROUND {match.Round}" :
                            TouchInput.Active ? "LEADERBOARD  ·  hold the crown" : "LEADERBOARD  ·  hold TAB";

            var local = match.LocalPlayer;
            anyCounting = false;
            for (int rank = 0; rank < sorted.Count; rank++)
                AnimateRow(sorted[rank], rank, local, dt);

            // SFX: soft ticks while the numbers count up
            countTickTimer -= dt;
            if (anyCounting && countTickTimer <= 0f)
            {
                countTickTimer = 0.065f;
                UISfx.CountTick();
            }
        }

        void SortRows()
        {
            sorted.Clear();
            sorted.AddRange(rows);
            sorted.Sort((a, b) =>
            {
                int s = ScoreOf(b.Fighter).CompareTo(ScoreOf(a.Fighter));
                if (s != 0) return s;
                return MatchStats.For(b.Fighter).Hits.CompareTo(MatchStats.For(a.Fighter).Hits);
            });
        }

        void AnimateRow(Row row, int rank, TeamMember local, float dt)
        {
            var f = row.Fighter;
            var stats = MatchStats.For(f);
            int score = ScoreOf(f);

            // staggered slide-in from the right
            if (row.Delay > 0f) row.Delay -= dt;
            else row.SlideIn = Mathf.MoveTowards(row.SlideIn, 1f, dt * 3.5f);
            if (!row.Started && row.Delay <= 0f)
            {
                row.Started = true;
                UISfx.Tick(1f + 0.06f * (7 - Mathf.Min(rank, 7))); // each row lands with a rising tick
            }
            float e = 1f - Mathf.Pow(1f - row.SlideIn, 3f);

            // glide to the new rank position
            float targetY = -rank * (RowHeight + RowGap);
            row.Y = Mathf.Lerp(row.Y, targetY, 1f - Mathf.Exp(-10f * dt));
            row.Root.anchoredPosition = new Vector2((1f - e) * 700f, row.Y);
            row.Root.SetSiblingIndex(rowsRoot.childCount - 1 - rank);

            // count-up numbers
            row.ShownScore = Mathf.MoveTowards(row.ShownScore, score, Mathf.Max(30f, Mathf.Abs(score - row.ShownScore) * 4f) * dt);
            row.ShownSplats = Mathf.MoveTowards(row.ShownSplats, stats.Hits, Mathf.Max(8f, stats.Hits * 3f) * dt);
            row.ShownOuts = Mathf.MoveTowards(row.ShownOuts, stats.Outs, 6f * dt);

            if (row.Started && Mathf.Abs(row.ShownScore - score) > 0.5f) anyCounting = true;
            if (row.LastScore >= 0 && score > row.LastScore)
            {
                row.Punch = 1f;
                UISfx.Pop(); // score went up
            }
            if (row.LastRank >= 0 && rank < row.LastRank && row.SlideIn >= 1f)
                UISfx.Ding(rank == 0 ? 1.12f : 1f); // climbed the table (higher bell for taking 1st)
            row.LastRank = rank;
            row.LastScore = score;
            row.Punch = Mathf.MoveTowards(row.Punch, 0f, dt * 3f);
            float s = 1f + 0.06f * Mathf.Sin(row.Punch * Mathf.PI);
            row.Root.localScale = new Vector3(s, s, 1f);

            int finished = stats.Hits + stats.Misses;
            row.Rank.text = (rank + 1).ToString();
            row.Name.text = f.DisplayName + (f == local ? "  (YOU)" : "") + (f.IsAlive ? "" : "  - OUT");
            row.Splats.text = Mathf.RoundToInt(row.ShownSplats).ToString();
            row.Outs.text = Mathf.RoundToInt(row.ShownOuts).ToString();
            row.Accuracy.text = finished == 0 ? "-" : $"{Mathf.RoundToInt(100f * stats.Hits / finished)}%";
            row.Score.text = Mathf.RoundToInt(row.ShownScore).ToString();

            // podium medals + crown for the leader
            bool podium = rank < 3 && score > 0;
            row.Medal.color = podium ? (rank == 0 ? GoldMedal : rank == 1 ? SilverMedal : BronzeMedal) : new Color(1f, 1f, 1f, 0f);
            row.Rank.color = podium ? UIFactory.Ink : new Color(0.4f, 0.25f, 0.15f);
            bool leader = rank == 0 && score > 0;
            row.Crown.gameObject.SetActive(leader);
            if (leader)
            {
                float t = Time.unscaledTime;
                row.Crown.anchoredPosition = new Vector2(52f, 18f + Mathf.Abs(Mathf.Sin(t * 3f)) * 6f);
                row.Crown.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f) * 8f);
            }

            // highlight me; dim the eliminated
            Color card = f == local ? new Color(1f, 0.86f, 0.45f) : UIFactory.Cream;
            if (!f.IsAlive && IsPlaying()) card = Color.Lerp(card, new Color(0.7f, 0.62f, 0.55f), 0.5f);
            row.Card.color = card;
            row.Stripe.color = f.TeamColor;
        }

        static bool IsPlaying()
        {
            var m = MatchManager.Instance;
            return m != null && m.State == MatchState.Playing;
        }
    }
}
