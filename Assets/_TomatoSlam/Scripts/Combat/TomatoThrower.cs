using System;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Lets an animation decide the exact moment the tomato leaves the hand.
    /// Implemented by BlockyAnimator; without one, tomatoes launch instantly.
    /// </summary>
    public interface IThrowAnimator
    {
        void OnChargeStarted();
        void OnChargeCancelled();
        /// <summary>Play the throw. Call TomatoThrower.ReleaseFromAnimation() at the release frame.</summary>
        void PlayThrow(bool fromCharge);
    }

    /// <summary>Ammo, charging and launching tomatoes. Used by humans and bots alike.</summary>
    public class TomatoThrower : MonoBehaviour
    {
        [SerializeField] Tomato tomatoPrefab;
        [SerializeField] Transform throwPoint;

        [Header("Ammo")]
        [Tooltip("TESTING: never run out of tomatoes. Turn off for real matches.")]
        [SerializeField] bool infiniteAmmo = true;
        [SerializeField] int maxAmmo = 10;
        [SerializeField] float refillInterval = 0.25f;

        [Header("Throw")]
        [SerializeField] float minSpeed = 16f;
        [SerializeField] float maxSpeed = 28f;
        [SerializeField] float chargeTime = 0.8f;
        [SerializeField] float cooldown = 0.2f;
        [Tooltip("Safety: launch anyway if the animation never reaches its release frame.")]
        [SerializeField] float maxReleaseDelay = 1f;

        [Header("Redness per hit")]
        [SerializeField] float baseRedness = 0.1f;
        [SerializeField] float fullChargeBonus = 0.08f;

        TeamMember member;
        Collider[] ownColliders;
        IThrowAnimator throwAnimator;
        float lastThrowTime = -10f;
        float nextRefillTime;

        bool hasPending;
        Vector3 pendingTarget;
        float pendingCharge;
        float pendingDeadline;

        public int Ammo { get; private set; }
        public int MaxAmmo => maxAmmo;
        public bool IsCharging { get; private set; }
        public float Charge { get; private set; }
        public bool NearCrate { get; private set; }
        public bool IsThrowing => hasPending;
        public Tomato TomatoPrefab => tomatoPrefab;
        public Collider[] OwnColliders => ownColliders;
        public TeamMember Member => member;

        /// <summary>A throw animation started (true = after a charge). Used to replicate the animation online.</summary>
        public event Action<bool> ThrowStarted;

        public float CurrentSpeed => SpeedFor(Charge);
        public float SpeedFor(float charge) => Mathf.Lerp(minSpeed, maxSpeed, Mathf.Clamp01(charge));
        public Vector3 ThrowOrigin => throwPoint != null ? throwPoint.position : transform.position + Vector3.up * 1.6f;

        public bool CanThrow =>
            Ammo > 0 && !hasPending && Time.time - lastThrowTime >= cooldown && member != null && member.IsAlive;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Tomato prefab, Transform point)
        {
            tomatoPrefab = prefab;
            throwPoint = point;
        }

        public void SetAnimator(IThrowAnimator animator) => throwAnimator = animator;

        void Awake()
        {
            member = GetComponent<TeamMember>();
            ownColliders = GetComponentsInChildren<Collider>(true);
            Ammo = maxAmmo;
        }

        /// <summary>Client: mirror the host's values for the HUD and animation.</summary>
        public void ApplyRemote(int ammo, bool charging, float charge, bool nearCrate)
        {
            Ammo = ammo;
            IsCharging = charging;
            Charge = charge;
            NearCrate = nearCrate;
        }

        void Update()
        {
            if (NetBridge.IsClientOnly) return; // the host owns ammo, charging and throwing

            if (IsCharging) Charge = Mathf.Min(1f, Charge + Time.deltaTime / chargeTime);

            if (hasPending && Time.time >= pendingDeadline) ReleaseFromAnimation();

            NearCrate = member != null && member.IsAlive && TomatoCrate.AnyInRange(transform.position);
            if (NearCrate && Ammo < maxAmmo && Time.time >= nextRefillTime)
            {
                Ammo++;
                nextRefillTime = Time.time + refillInterval;
            }
        }

        public void BeginCharge()
        {
            if (!CanThrow) return;
            IsCharging = true;
            Charge = 0f;
            throwAnimator?.OnChargeStarted();
        }

        public void CancelCharge()
        {
            bool wasCharging = IsCharging;
            IsCharging = false;
            Charge = 0f;
            if (wasCharging) throwAnimator?.OnChargeCancelled();
        }

        public bool ReleaseAt(Vector3 target)
        {
            if (!IsCharging) return false;
            float c = Charge;
            IsCharging = false;
            Charge = 0f;
            return StartThrow(target, c, true);
        }

        /// <summary>Instant throw without a charge (bots).</summary>
        public bool ThrowAt(Vector3 target, float charge) => StartThrow(target, charge, false);

        bool StartThrow(Vector3 target, float charge, bool fromCharge)
        {
            if (!CanThrow || tomatoPrefab == null)
            {
                if (fromCharge) throwAnimator?.OnChargeCancelled();
                return false;
            }

            lastThrowTime = Time.time;
            ThrowStarted?.Invoke(fromCharge);

            if (throwAnimator == null)
            {
                Launch(target, charge);
                return true;
            }

            hasPending = true;
            pendingTarget = target;
            pendingCharge = charge;
            pendingDeadline = Time.time + maxReleaseDelay;
            throwAnimator.PlayThrow(fromCharge);
            return true;
        }

        /// <summary>Called by the animation at the release frame.</summary>
        public void ReleaseFromAnimation()
        {
            if (!hasPending) return;
            hasPending = false;
            if (member != null && member.IsAlive) Launch(pendingTarget, pendingCharge);
        }

        void Launch(Vector3 target, float charge)
        {
            if (Ammo <= 0) return;
            Vector3 origin = ThrowOrigin;
            Vector3 velocity = Ballistics.SolveVelocity(origin, target, SpeedFor(charge), Ballistics.Gravity);
            Tomato tomato = Instantiate(tomatoPrefab, origin, UnityEngine.Random.rotation);
            tomato.Launch(velocity, member, baseRedness + fullChargeBonus * Mathf.Clamp01(charge), ownColliders);
            NetBridge.TomatoLaunched?.Invoke(this, origin, velocity);
            if (!infiniteAmmo) Ammo--;
        }

        public void Refill()
        {
            Ammo = maxAmmo;
            hasPending = false;
            CancelCharge();
        }
    }
}
