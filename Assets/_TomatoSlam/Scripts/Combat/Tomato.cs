using UnityEngine;

namespace TomatoSlam
{
    /// <summary>The projectile. Splats on the first thing it touches.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public class Tomato : MonoBehaviour
    {
        [SerializeField] Material splatMaterial;
        [SerializeField] float lifetime = 6f;

        Rigidbody body;
        Collider ownCollider;
        TeamMember thrower;
        float rednessAmount;
        bool consumed;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Material splat) => splatMaterial = splat;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            ownCollider = GetComponent<Collider>();
        }

        public void Launch(Vector3 velocity, TeamMember owner, float redness, Collider[] ignore)
        {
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
        }

        void OnCollisionEnter(Collision collision)
        {
            if (consumed) return;
            consumed = true;

            ContactPoint contact = collision.GetContact(0);
            var health = collision.collider.GetComponentInParent<RednessHealth>();

            if (health != null)
            {
                var victim = health.GetComponent<TeamMember>();
                bool friendly = thrower != null && victim != null && victim.Team == thrower.Team;
                if (!friendly && !health.IsOut)
                    health.ApplyHit(rednessAmount, contact.point, thrower);
            }
            else if (collision.rigidbody == null)
            {
                SplatFX.SurfaceSplat(contact.point, contact.normal, splatMaterial);
            }

            SplatFX.Burst(contact.point, contact.normal, splatMaterial);
            Destroy(gameObject);
        }
    }
}
