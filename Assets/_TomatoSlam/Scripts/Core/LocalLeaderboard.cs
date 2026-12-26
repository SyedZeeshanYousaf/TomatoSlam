using System;
using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The player's 10 best matches, saved on this device only (PlayerPrefs; in a browser that is the browser's own storage).
    /// Added once per finished match by CashSystem. Best score first; equal scores: the older match keeps its place.
    /// </summary>
    public static class LocalLeaderboard
    {
        const string Key = "TomatoSlam.LocalLeaderboard";
        public const int MaxRows = 10;

        [Serializable]
        public class Row
        {
            public int score, hits, outs;
            public bool won;
            public Team team;
            public Difficulty difficulty;
            public string date;   // yyyy-MM-dd HH:mm, the player's local time
        }

        [Serializable]
        class Save { public List<Row> rows = new List<Row>(); }

        static Save cache;

        static Save Data
        {
            get
            {
                if (cache != null) return cache;
                string json = PlayerPrefs.GetString(Key, "");
                try { cache = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Save>(json); }
                catch (Exception) { cache = null; }   // unreadable save: start a new list
                if (cache == null) cache = new Save();
                if (cache.rows == null) cache.rows = new List<Row>();
                return cache;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache = null;

        /// <summary>Best match first, at most 10.</summary>
        public static IReadOnlyList<Row> Rows => Data.rows;

        /// <summary>Saves a finished match if it makes the top 10. Returns its place (1 = best ever), or 0 if it didn't.</summary>
        public static int Add(int score, int hits, int outs, bool won, Team team)
        {
            var rows = Data.rows;
            int at = rows.FindIndex(r => score > r.score);
            if (at < 0) at = rows.Count;
            if (at >= MaxRows) return 0;
            rows.Insert(at, new Row
            {
                score = score, hits = hits, outs = outs, won = won, team = team,
                difficulty = GameSettings.Difficulty, date = DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            });
            if (rows.Count > MaxRows) rows.RemoveRange(MaxRows, rows.Count - MaxRows);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
            return at + 1;
        }
    }
}
