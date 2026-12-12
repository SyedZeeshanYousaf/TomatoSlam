using System;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The player's career: matches, wins, hits, outs, best score, XP and rank tier.
    /// Saved on the device (PlayerPrefs, as JSON) after every match and backed up online by <see cref="CloudSave"/>.
    /// XP rules and rank tiers are the constants below.
    /// </summary>
    public static class CareerStats
    {
        const string Key = "TomatoSlam.Career";

        [Serializable]
        public class Data
        {
            public int matches, wins, losses, roundsWon, thrown, hits, misses, outs, bestScore, xp;
        }

        // ---- XP per match (edit here)
        public const int XpWin = 100;
        public const int XpLoss = 30;
        public const int XpPerRoundWon = 20;
        public const int XpPerHit = 5;
        public const int XpPerOut = 25;

        // ---- rank tiers: name and the XP needed (edit here, keep them in order)
        static readonly string[] RankNames = { "Bronze", "Silver", "Gold", "Platinum", "Diamond", "Tomato Legend" };
        static readonly int[] RankXp = { 0, 500, 1500, 3500, 7000, 12000 };

        static Data cache;

        public static Data Current
        {
            get
            {
                if (cache == null) Load();
                return cache;
            }
        }

        /// <summary>XP earned in the last recorded match (for a results screen).</summary>
        public static int LastMatchXp { get; private set; }

        public static float Accuracy
        {
            get
            {
                var d = Current;
                return d.hits + d.misses == 0 ? 0f : (float)d.hits / (d.hits + d.misses);
            }
        }

        public static int RankIndex(int xp)
        {
            int r = 0;
            for (int i = 0; i < RankXp.Length; i++) if (xp >= RankXp[i]) r = i;
            return r;
        }

        public static string RankName(int xp) => RankNames[RankIndex(xp)];
        public static string Rank => RankName(Current.xp);

        /// <summary>XP needed for the next tier, or -1 at the top tier.</summary>
        public static int NextRankXp(int xp)
        {
            int r = RankIndex(xp);
            return r + 1 < RankXp.Length ? RankXp[r + 1] : -1;
        }

        /// <summary>Adds one finished match to the career and saves it. Called once per match by CashSystem.</summary>
        public static void RecordMatch(int thrown, int hits, int misses, int outs, int roundsWon, int score, bool won)
        {
            var d = Current;
            d.matches++;
            if (won) d.wins++; else d.losses++;
            d.roundsWon += roundsWon;
            d.thrown += thrown;
            d.hits += hits;
            d.misses += misses;
            d.outs += outs;
            d.bestScore = Mathf.Max(d.bestScore, score);

            LastMatchXp = (won ? XpWin : XpLoss) + roundsWon * XpPerRoundWon + hits * XpPerHit + outs * XpPerOut;
            string before = RankName(d.xp);
            d.xp += LastMatchXp;
            Save();
            Debug.Log($"[CloudSave] Match recorded: {(won ? "WIN" : "LOSS")}, rounds won {roundsWon}, hits {hits}, outs {outs}, " +
                      $"score {score}  ->  +{LastMatchXp} XP, total {d.xp} XP, rank {Rank}" + (Rank != before ? $" (RANK UP from {before}!)" : ""));
        }

        /// <summary>Replaces the whole career (used when a save is restored from the cloud).</summary>
        public static void Replace(Data d)
        {
            cache = d ?? new Data();
            Save();
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        static void Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            cache = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Data>(json);
            if (cache == null) cache = new Data();
        }
    }
}
