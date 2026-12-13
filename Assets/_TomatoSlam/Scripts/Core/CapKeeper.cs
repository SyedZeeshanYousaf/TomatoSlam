using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Who wears the red cap. At the end of every ROUND the top scorer so far on the leaderboard
    /// (splats x 10 + outs x 50) is saved; from the next round (and into the next match) that fighter wears the cap.
    /// Host / offline only (online clients get it from NetFighter).
    /// </summary>
    public static class CapKeeper
    {
        const string HolderKey = "TomatoSlam.CapHolder";
        const string PointsKey = "TomatoSlam.CapHolderPoints";

        /// <summary>Name of the fighter who earned the cap last match ("" = nobody yet).</summary>
        public static string Holder => PlayerPrefs.GetString(HolderKey, "");
        public static int HolderPoints => PlayerPrefs.GetInt(PointsKey, 0);

        /// <summary>Round over: the leaderboard's top scorer (this match so far) earns the cap for the next round.</summary>
        public static TeamMember SaveTopScorer(IReadOnlyList<TeamMember> fighters)
        {
            var best = FindTop(fighters, out int bestScore);
            if (best == null) return null;   // nobody scored: keep last holder
            PlayerPrefs.SetString(HolderKey, best.DisplayName);
            PlayerPrefs.SetInt(PointsKey, bestScore);
            PlayerPrefs.Save();
            Debug.Log($"[Red Cap] {best.DisplayName} ({bestScore} pts) wears the red cap from the next round");
            return best;
        }

        /// <summary>The leaderboard's top scorer (ties: more outs, then more splats); null if nobody scored. Works on every machine.</summary>
        public static TeamMember FindTop(IReadOnlyList<TeamMember> fighters, out int bestScore)
        {
            TeamMember best = null; bestScore = -1; int bestOuts = -1, bestHits = -1;
            foreach (var f in fighters)
            {
                if (f == null) continue;
                var r = MatchStats.For(f);
                int score = Leaderboard.ScoreOf(f);
                bool better = score > bestScore || (score == bestScore && (r.Outs > bestOuts || (r.Outs == bestOuts && r.Hits > bestHits)));
                if (better) { best = f; bestScore = score; bestOuts = r.Outs; bestHits = r.Hits; }
            }
            return bestScore > 0 ? best : null;
        }

        /// <summary>Put the cap on the saved holder and take it off everyone else.</summary>
        public static void Apply(IReadOnlyList<TeamMember> fighters)
        {
            string holder = Holder;
            foreach (var f in fighters)
                if (f != null && f.Cap != null) f.Cap.SetWorn(holder.Length > 0 && f.DisplayName == holder);
        }
    }
}
