using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Prize money. When a match ends every player is ranked on the leaderboard (splats x 10 + outs x 50):
    ///   winning team: best scorer (1st) earns $100, every other winning teammate $25
    ///   losing team:  $10 team bonus, plus $2 for each member
    /// The local player's own share is added to a wallet saved in PlayerPrefs. The payout panel shows it,
    /// the HUD shows the wallet during a match and the main menu shows it too.
    /// Self-creating, no scene setup needed.
    /// </summary>
    public class CashSystem : MonoBehaviour
    {
        // ---- editable amounts
        public const int WinnerFirst = 100;
        public const int WinnerOther = 25;
        public const int LoserTeamBonus = 10;
        public const int LoserMember = 2;

        const string WalletKey = "TomatoSlam.Cash";

        public static int Wallet
        {
            get => PlayerPrefs.GetInt(WalletKey, 0);
            private set { PlayerPrefs.SetInt(WalletKey, Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        /// <summary>Takes money from the wallet. Returns false (and takes nothing) when there is not enough.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0 || Wallet < amount) return false;
            Wallet = Wallet - amount;
            return true;
        }

        /// <summary>Gives money (prizes, testing).</summary>
        public static void Add(int amount) => Wallet = Wallet + Mathf.Max(0, amount);

        public static string Money(int amount) => "$" + amount.ToString("N0");

        public class Line
        {
            public TeamMember Member;
            public int Rank;      // 1-based leaderboard position over all players
            public int Amount;    // personal prize
            public bool Winner;
        }

        public struct Result
        {
            public List<Line> Lines;
            public Team WinTeam, LoseTeam;
            public int WinTeamTotal, LoseTeamTotal;
            public Line Local;
        }

        // ------------------------------------------------------------------ payout maths

        public static Result Calculate(MatchManager match, Team winTeam)
        {
            var ranked = new List<TeamMember>();
            foreach (var f in match.Fighters) if (f != null) ranked.Add(f);
            ranked.Sort((a, b) =>
            {
                int s = Leaderboard.ScoreOf(b).CompareTo(Leaderboard.ScoreOf(a));
                return s != 0 ? s : MatchStats.For(b).Hits.CompareTo(MatchStats.For(a).Hits);
            });

            var res = new Result
            {
                Lines = new List<Line>(),
                WinTeam = winTeam,
                LoseTeam = winTeam == Team.Blue ? Team.White : Team.Blue,
            };

            bool firstWinnerGiven = false;
            for (int i = 0; i < ranked.Count; i++)
            {
                var m = ranked[i];
                bool winner = m.Team == winTeam;
                int amount;
                if (winner)
                {
                    amount = firstWinnerGiven ? WinnerOther : WinnerFirst; // best-ranked winner is the "1st"
                    firstWinnerGiven = true;
                    res.WinTeamTotal += amount;
                }
                else
                {
                    amount = LoserMember;
                    res.LoseTeamTotal += amount;
                }

                var line = new Line { Member = m, Rank = i + 1, Amount = amount, Winner = winner };
                res.Lines.Add(line);
                if (m == match.LocalPlayer) res.Local = line;
            }

            res.LoseTeamTotal += LoserTeamBonus;
            return res;
        }

        // ------------------------------------------------------------------ runtime

        /// <summary>The saved, editable Cash System (wallet badge + prize panel): open it to restyle.</summary>
        public const string PrefabPath = "Assets/_TomatoSlam/Resources/Prefabs/Cash System.prefab";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindFirstObjectByType<CashSystem>() != null) return;
            var prefab = Resources.Load<CashSystem>("Prefabs/Cash System");
            if (prefab != null) Instantiate(prefab).name = "Cash System";
            else new GameObject("Cash System").AddComponent<CashSystem>(); // prefab missing: builds itself
        }

        /// <summary>Simple version: cash is still counted and saved, but never shown (no corner badge, no prize panel). Set to true to bring both back.</summary>
        public static bool ShowCash = false;

        [Header("Saved UI (filled when the prefab is made)")]
        [SerializeField] Canvas canvas;
        [SerializeField] Text walletText;
        [SerializeField] GameObject walletBadge;
        [SerializeField] GameObject panel;
        [SerializeField] Text titleText, myText, myDetail, winText, loseText, totalText;
        bool paid;
        float overSince = -1f;
        int lastShownWallet = -1;

        void Awake()
        {
            DontDestroyOnLoad(gameObject); // lives across Loading -> Menu -> Arena
            if (canvas == null) Build();
        }

#if UNITY_EDITOR
        /// <summary>Saves the Cash System (with its UI) as the prefab above, so it is a real asset you can edit.</summary>
        public static void SaveAsPrefab()
        {
            bool hadEventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null;
            var go = new GameObject("Cash System");
            var cs = go.AddComponent<CashSystem>();
            cs.Build();
            if (!hadEventSystem) // don't leave an EventSystem behind in the open scene
            {
                var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
                if (es != null) DestroyImmediate(es.gameObject);
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
            UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            DestroyImmediate(go);
        }
#endif

        void Build()
        {
            canvas = UIFactory.CreateCanvas("Cash Canvas", 30);
            canvas.transform.SetParent(transform, false);
            // wallet badge (top-left)
            var badge = UIFactory.CreateImage("Wallet", canvas.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -150f), new Vector2(230f, 52f), new Color(0.15f, 0.06f, 0.03f, 0.8f), RuntimeSprites.Rounded);
            badge.raycastTarget = false;
            walletBadge = badge.gameObject;
            walletText = UIFactory.CreateText("WalletText", badge.transform, "", 30, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 48f));
            BuildPanel();
        }

        void BuildPanel()
        {
            var img = UIFactory.CreatePanel("Prizes", canvas.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-18f, -20f), new Vector2(400f, 560f));
            img.raycastTarget = false;
            panel = img.gameObject;
            Transform p = img.transform;

            titleText = UIFactory.CreateHeading("T", p, "PRIZE MONEY", 40, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(380f, 54f));
            myText = UIFactory.CreateHeading("My", p, "", 74, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(380f, 90f));
            myDetail = UIFactory.CreateText("MyD", p, "", 22, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(380f, 56f));
            winText = UIFactory.CreateText("Win", p, "", 22, UIFactory.Saffron, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(380f, 110f));
            loseText = UIFactory.CreateText("Lose", p, "", 22, UIFactory.Cream, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -370f), new Vector2(380f, 90f));
            totalText = UIFactory.CreateHeading("Tot", p, "", 34, UIFactory.Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(380f, 50f));
            panel.SetActive(false);
        }

        void Update()
        {
            var match = MatchManager.Instance;

            if (walletBadge.activeSelf != ShowCash) walletBadge.SetActive(ShowCash);
            int w = Wallet;
            if (w != lastShownWallet) { lastShownWallet = w; walletText.text = "CASH  " + Money(w); }

            if (match == null || match.State != MatchState.MatchOver || !match.MatchWinner.HasValue)
            {
                if (match != null && match.State != MatchState.MatchOver) { paid = false; overSince = -1f; }
                panel.SetActive(false);
                return;
            }

            if (overSince < 0f) overSince = Time.unscaledTime;
            if (Time.unscaledTime - overSince < 0.6f) return; // let a client's mirrored stats arrive

            if (!paid)
            {
                paid = true;
                var res = Calculate(match, match.MatchWinner.Value);
                if (res.Local != null) Wallet = Wallet + res.Local.Amount;
                if (res.Local != null && res.Local.Member != null)
                {
                    // career stats, XP and rank and the 10 best matches (all saved on the device)
                    var me = res.Local.Member;
                    var st = MatchStats.For(me);
                    CareerStats.RecordMatch(st.Thrown, st.Hits, st.Misses, st.Outs, match.Wins(me.Team), Leaderboard.ScoreOf(me), res.Local.Winner);
                    LocalLeaderboard.Add(Leaderboard.ScoreOf(me), st.Hits, st.Outs, res.Local.Winner, me.Team);
                }
                Fill(res);
                if (ShowCash) UISfx.Ding(1.3f);
            }
            panel.SetActive(ShowCash);
        }

        void Fill(Result r)
        {
            int winners = 0, losers = 0;
            foreach (var l in r.Lines) { if (l.Winner) winners++; else losers++; }

            if (r.Local != null)
            {
                myText.text = "+" + Money(r.Local.Amount);
                myText.color = r.Local.Winner ? UIFactory.Saffron : UIFactory.Cream;
                string place = r.Local.Rank == 1 ? "1st place" : $"{r.Local.Rank}th place";
                myDetail.text = r.Local.Winner
                    ? (r.Local.Amount == WinnerFirst ? $"Best on the winning team ({place})\n" : $"Winning team member ({place})\n") + "Added to your cash"
                    : $"Losing team member ({place})\nAdded to your cash";
            }
            else { myText.text = ""; myDetail.text = ""; }

            winText.text = $"TEAM {TeamInfo.GetName(r.WinTeam)} (WON)\n1st {Money(WinnerFirst)}  ·  others {Money(WinnerOther)} each\nTeam total {Money(r.WinTeamTotal)}";
            winText.color = TeamInfo.GetColor(r.WinTeam) == Color.clear ? UIFactory.Saffron : Color.Lerp(TeamInfo.GetColor(r.WinTeam), Color.white, 0.5f);
            loseText.text = $"TEAM {TeamInfo.GetName(r.LoseTeam)}\nTeam bonus {Money(LoserTeamBonus)}  ·  {Money(LoserMember)} each\nTeam total {Money(r.LoseTeamTotal)}";
            loseText.color = Color.Lerp(TeamInfo.GetColor(r.LoseTeam), Color.white, 0.5f);
            totalText.text = "CASH  " + Money(Wallet);
        }
    }
}
