using UnityEngine;

namespace TomatoSlam
{
    /// <summary>The projectile. Splats on the first thing it touches.</summary>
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

        Rigidbody body;
        Collider ownCollider;
        TeamMember thrower;
        float rednessAmount;
        bool consumed;
        bool launched;
        bool cosmetic;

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

            if (ignore != null)
            {
                foreach (var c in ignore)
                {
                    if (c != null && c.enabled && c.gameObject.activeInHierarchy)
                        Physics.IgnoreCollision(ownCollider, c, true);
                }
            }

            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 10f;
            Destroy(gameObject, lifetime);
            launched = true;
            if (!cosmetic) MatchStats.RegisterThrow(owner);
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
                    health.ApplyHit(rednessAmount, contact.point, thrower);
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
            Destroy(gameObject);
        }
    }
}
