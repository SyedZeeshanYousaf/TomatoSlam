using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The projectile. Splats on the first thing it touches.
    /// Tomatoes are pooled: use Tomato.Spawn(prefab, ...) instead of Instantiate. A finished tomato is switched
    /// off and reused by the next throw, so throwing 100 tomatoes creates (almost) no garbage.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public class Tomato : MonoBehaviour
    {
        [SerializeField] Material splatMaterial;
        [SerializeField] float lifetime = 6f;

        [Header("Splash sound (3D)")]
        [Tooltip("One is picked at random for every splat. Drop your own clips here.")]
        [SerializeField] AudioClip[] splashSounds;
        [SerializeField, Range(0f, 1f)] float splashVolume = 0.9f;
        [Tooltip("Full volume within this distance (m).")]
        [SerializeField] float soundMinDistance = 2f;
        [Tooltip("Silent beyond this distance (m).")]
        [SerializeField] float soundMaxDistance = 35f;

        [Header("Crosshair lock (100% hit)")]
        [Tooltip("How hard a locked tomato steers toward its target (m/s per second).")]
        [SerializeField] float homingSteer = 90f;
        [Tooltip("Inside this distance the tomato flies straight into the target.")]
        [SerializeField] float homingFinalDistance = 2.5f;

        Rigidbody body;
        Collider ownCollider;
        Transform homingTarget;
        RednessHealth homingHealth;
        Vector3 homingOffset;
        float homingSpeed;
        TeamMember thrower;
        float rednessAmount;
        bool consumed;
        bool launched;
        bool cosmetic;

        // ---- pooling ----
        const int MaxPooled = 120;       // spare tomatoes kept; extras are destroyed
        const int DefaultPrewarm = 40;   // created (switched off) before the first throw

        static readonly Dictionary<Tomato, Stack<Tomato>> pools = new Dictionary<Tomato, Stack<Tomato>>();
        static readonly HashSet<Tomato> prewarmed = new HashSet<Tomato>();
        static Transform poolRoot;

        Tomato sourcePrefab;             // which prefab this copy came from (null = not pooled)
        float expireAt;
        readonly List<Collider> ignored = new List<Collider>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pools.Clear();
            prewarmed.Clear();
            poolRoot = null;
        }

        static Stack<Tomato> PoolFor(Tomato prefab)
        {
            if (!pools.TryGetValue(prefab, out var stack))
            {
                stack = new Stack<Tomato>();
                pools[prefab] = stack;
            }
            return stack;
        }

        static Transform Root()
        {
            if (poolRoot == null) poolRoot = new GameObject("Tomato Pool").transform;
            return poolRoot;
        }

        /// <summary>Creates switched-off tomatoes ahead of time so the first throws don't hitch. Safe to call many times.</summary>
        public static void Prewarm(Tomato prefab, int count = DefaultPrewarm)
        {
            if (prefab == null || prewarmed.Contains(prefab)) return;
            prewarmed.Add(prefab);

            var stack = PoolFor(prefab);
            for (int i = stack.Count; i < count; i++)
            {
                var t = Instantiate(prefab, Root());
                t.sourcePrefab = prefab;
                t.gameObject.SetActive(false);
                stack.Push(t);
            }
        }

        /// <summary>Gets a tomato from the pool (or makes one if the pool is empty). Replaces Instantiate.</summary>
        public static Tomato Spawn(Tomato prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;

            var stack = PoolFor(prefab);
            Tomato t = null;
            while (stack.Count > 0 && t == null) t = stack.Pop();   // skips copies lost in a scene change

            if (t == null)
            {
                t = Instantiate(prefab, position, rotation, Root());
                t.sourcePrefab = prefab;
                return t;
            }

            t.transform.SetPositionAndRotation(position, rotation);
            t.gameObject.SetActive(true);
            return t;
        }

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Material splat) => splatMaterial = splat;

        /// <summary>Editor/builder hook.</summary>
        public void ConfigureSounds(AudioClip[] clips) => splashSounds = clips;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            ownCollider = GetComponent<Collider>();
        }

        /// <param name="isCosmetic">Online clients: a look-alike of the host's tomato. Splats and sounds, but no damage or stats.</param>
        public void Launch(Vector3 velocity, TeamMember owner, float redness, Collider[] ignore, bool isCosmetic = false)
        {
            cosmetic = isCosmetic;
            thrower = owner;
            rednessAmount = redness;
            consumed = false;

            ignored.Clear();
            if (ignore != null)
            {
                foreach (var c in ignore)
                {
                    if (c != null && c.enabled && c.gameObject.activeInHierarchy)
                    {
                        Physics.IgnoreCollision(ownCollider, c, true);
                        ignored.Add(c);
                    }
                }
            }

            body.position = transform.position;
            body.rotation = transform.rotation;
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 10f;
            expireAt = Time.time + lifetime;
            launched = true;
            homingTarget = null; homingHealth = null;
            if (!cosmetic) MatchStats.RegisterThrow(owner);
        }

        /// <summary>Crosshair lock: steer into this enemy until it hits (stops if they're already out).</summary>
        public void HomeOn(TeamMember target, Vector3 localAimPoint)
        {
            if (target == null) return;
            homingTarget = target.transform;
            homingHealth = target.Health;
            homingOffset = localAimPoint;
            homingSpeed = Mathf.Max(14f, body.linearVelocity.magnitude);
            expireAt = Time.time + lifetime;
        }

        void FixedUpdate()
        {
            if (!launched || consumed || homingTarget == null) return;
            if (!homingTarget.gameObject.activeInHierarchy || (homingHealth != null && homingHealth.IsOut)) { homingTarget = null; return; }
            Vector3 aim = homingTarget.TransformPoint(homingOffset);
            Vector3 to = aim - body.position;
            float dist = to.magnitude;
            if (dist < 0.01f) return;
            Vector3 desired = to / dist * homingSpeed;
            body.linearVelocity = dist <= homingFinalDistance
                ? desired                                                                              // last stretch: straight in
                : Vector3.MoveTowards(body.linearVelocity, desired, homingSteer * Time.fixedDeltaTime); // curve toward them
        }

        void Update()
        {
            // Flew off the map / timed out without touching anything: a miss, then back to the pool.
            if (!launched || consumed || Time.time < expireAt) return;
            if (!cosmetic) MatchStats.RegisterResult(thrower, false, false);
            launched = false;
            Recycle();
        }

        /// <summary>Switches this tomato off and puts it back in its pool (or destroys it if it isn't pooled / the pool is full).</summary>
        void Recycle()
        {
            // Undo the "ignore my own thrower" pairs so the next throw (maybe by someone else) can hit that person.
            foreach (var c in ignored)
                if (c != null) Physics.IgnoreCollision(ownCollider, c, false);
            ignored.Clear();

            launched = false;
            thrower = null;
            homingTarget = null; homingHealth = null;

            var stack = sourcePrefab != null ? PoolFor(sourcePrefab) : null;
            if (stack == null || stack.Count >= MaxPooled)
            {
                Destroy(gameObject);
                return;
            }

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            gameObject.SetActive(false);
            stack.Push(this);
        }

        void OnDestroy()
        {
            // Flew off the map / timed out without touching anything: still a miss.
            if (launched && !consumed && !cosmetic) MatchStats.RegisterResult(thrower, false, false);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (consumed) return;
            consumed = true;

            ContactPoint contact = collision.GetContact(0);
            var health = collision.collider.GetComponentInParent<RednessHealth>();
            bool hitEnemy = false;
            bool onGround = false;

            if (health != null)
            {
                var victim = health.GetComponent<TeamMember>();
                bool friendly = thrower != null && victim != null && victim.Team == thrower.Team;
                if (!friendly && !health.IsOut && !cosmetic)
                {
                    var cap = RedCap.HitBy(collision.collider);   // a tomato on the red cap counts extra
                    health.ApplyHit(cap != null ? rednessAmount * cap.DamageMultiplier : rednessAmount, contact.point, thrower);
                    hitEnemy = true;
                }
            }
            else if (collision.rigidbody == null)
            {
                // Missed and hit the street: stain the ground paint layer (it fills up over the match).
                onGround = contact.normal.y > 0.6f && GroundPaint.Instance != null && GroundPaint.Instance.Paint(contact.point);
                if (!onGround) SplatFX.SurfaceSplat(contact.point, contact.normal, splatMaterial);
            }

            if (!cosmetic) MatchStats.RegisterResult(thrower, hitEnemy, onGround);

            SplatFX.Burst(contact.point, contact.normal, splatMaterial);
            SplashAudio.Play(splashSounds, contact.point, splashVolume, soundMinDistance, soundMaxDistance);
            Recycle();
        }
    }
}
