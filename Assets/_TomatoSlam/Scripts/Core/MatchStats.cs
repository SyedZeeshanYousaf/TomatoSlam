using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Counts throws, hits and misses for the whole match and for each player.
    /// A miss is any tomato that doesn't splat an enemy (ground, wall, teammate, or flying off).
    /// </summary>
    public static class MatchStats
    {
        public class Record
        {
            public int Thrown, Hits, Misses, OnGround, Outs;
            /// <summary>0..1 share of finished throws that missed.</summary>
            public float MissRatio => Hits + Misses == 0 ? 0f : (float)Misses / (Hits + Misses);
        }

        public static readonly Record All = new Record();
        static readonly Dictionary<TeamMember, Record> PerPlayer = new Dictionary<TeamMember, Record>();
        static readonly Record Empty = new Record();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            All.Thrown = All.Hits = All.Misses = All.OnGround = All.Outs = 0;
            PerPlayer.Clear();
        }

        /// <summary>Client: mirror the host's totals.</summary>
        public static void SetRemoteAll(int thrown, int hits, int misses, int onGround)
        {
            All.Thrown = thrown; All.Hits = hits; All.Misses = misses; All.OnGround = onGround;
        }

        /// <summary>Client: mirror the host's numbers for one fighter.</summary>
        public static void SetRemoteFor(TeamMember member, int thrown, int hits, int misses, int onGround, int outs = 0)
        {
            var r = Get(member);
            if (r == null) return;
            r.Thrown = thrown; r.Hits = hits; r.Misses = misses; r.OnGround = onGround; r.Outs = outs;
        }

        /// <summary>The attacker knocked someone out (for the leaderboard).</summary>
        public static void RegisterElimination(TeamMember attacker)
        {
            All.Outs++;
            var r = Get(attacker);
            if (r != null) r.Outs++;
        }

        public static Record For(TeamMember member)
        {
            if (member == null) return Empty;
            return PerPlayer.TryGetValue(member, out var r) ? r : Empty;
        }

        static Record Get(TeamMember member)
        {
            if (member == null) return null;
            if (!PerPlayer.TryGetValue(member, out var r)) PerPlayer[member] = r = new Record();
            return r;
        }

        public static void RegisterThrow(TeamMember thrower)
        {
            All.Thrown++;
            var r = Get(thrower);
            if (r != null) r.Thrown++;
        }

        public static void RegisterResult(TeamMember thrower, bool hitEnemy, bool landedOnGround)
        {
            var r = Get(thrower);
            if (hitEnemy)
            {
                All.Hits++;
                if (r != null) r.Hits++;
                return;
            }

            All.Misses++;
            if (r != null) r.Misses++;
            if (landedOnGround)
            {
                All.OnGround++;
                if (r != null) r.OnGround++;
            }
        }
    }
}
