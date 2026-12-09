using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Stand near a crate to refill tomatoes.</summary>
    public class TomatoCrate : MonoBehaviour
    {
        static readonly List<TomatoCrate> Crates = new List<TomatoCrate>();

        [SerializeField] float refillRadius = 2.3f;

        public static IReadOnlyList<TomatoCrate> All => Crates;

        void OnEnable() => Crates.Add(this);
        void OnDisable() => Crates.Remove(this);

        public bool InRange(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= refillRadius * refillRadius;
        }

        public static bool AnyInRange(Vector3 position)
        {
            for (int i = 0; i < Crates.Count; i++)
                if (Crates[i].InRange(position)) return true;
            return false;
        }

        public static TomatoCrate Nearest(Vector3 position)
        {
            TomatoCrate best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Crates.Count; i++)
            {
                float d = (Crates[i].transform.position - position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = Crates[i];
                }
            }
            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, refillRadius);
        }
    }
}
