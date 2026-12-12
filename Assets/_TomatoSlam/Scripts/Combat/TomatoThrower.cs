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
        [Tooltip("Tomatoes every fighter starts a round with (and the most one can carry).")]
        [SerializeField] int ammoCapacity = 100;
        [Tooltip("Seconds a living fighter must stand at a tomato cart before the restock arrives.")]
        [SerializeField] float restockTime = 2f;
        [Tooltip("Tomatoes added each time that timer finishes.")]
        [SerializeField] int restockAmount = 25;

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
        float restockTimer;

        bool hasPending;
        Vector3 pendingTarget;
        float pendingCharge;
        float pendingDeadline;

        public int Ammo { get; private set; }
        /// <summary>Tomatoes a match started with (100 + what was bought in Uncle Fumy's shop).</summary>
        public int MaxAmmo => Mathf.Max(ammoCapacity, matchStartAmmo);
        int matchStartAmmo;
        bool stockTaken;
        public bool IsCharging { get; private set; }
        public float Charge { get; private set; }
        public bool NearCrate { get; private set; }

        /// <summary>0..1 progress of the cart timer while standing at a cart (host / offline only).</summary>
        public float RestockProgress => restockTime > 0f ? Mathf.Clamp01(restockTimer / restockTime) : 0f;
        public int RestockAmount => restockAmount;
        public float RestockTime => restockTime;
        /// <summary>Time.time of the last restock and how many tomatoes it gave (host / offline only).</summary>
        public float LastRestockTime { get; private set; } = -10f;
        public int LastRestockGiven { get; private set; }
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
            Ammo = ammoCapacity;
            Tomato.Prewarm(tomatoPrefab); // switched-off tomatoes ready for the first throws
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

            // Tomato cart: stand next to it for restockTime seconds and get restockAmount tomatoes.
            // Only living fighters can restock, and leaving the cart (or dying) restarts the timer.
            NearCrate = member != null && member.IsAlive && TomatoCrate.AnyInRange(transform.position);
            if (NearCrate && Ammo < ammoCapacity)
            {
                restockTimer += Time.deltaTime;
                if (restockTimer >= restockTime)
                {
                    int before = Ammo;
                    Ammo = Mathf.Min(ammoCapacity, Ammo + restockAmount);
                    LastRestockGiven = Ammo - before;
                    LastRestockTime = Time.time;
                    restockTimer = 0f; // still at the cart? the next batch starts counting right away
                }
            }
            else
            {
                restockTimer = 0f;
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
            Tomato tomato = Tomato.Spawn(tomatoPrefab, origin, UnityEngine.Random.rotation);
            tomato.Launch(velocity, member, baseRedness + fullChargeBonus * Mathf.Clamp01(charge), ownColliders);
            NetBridge.TomatoLaunched?.Invoke(this, origin, velocity);
            Ammo--;
        }

        /// <summary>Back to a full 100 (start of every round).</summary>
        public void Refill()
        {
            Ammo = ammoCapacity;

            // First round: the local player also gets the tomatoes bought in the shop (and the stock is used up).
            if (stockTaken) matchStartAmmo = 0;
            else if (member != null && member.IsHuman && !NetBridge.IsClientOnly)
            {
                stockTaken = true;
                int bonus = ShopSystem.TakeStock();
                if (bonus > 0)
                {
                    Ammo = ammoCapacity + bonus;
                    matchStartAmmo = Ammo;
                }
            }
            restockTimer = 0f;
            hasPending = false;
            CancelCharge();
        }
    }
}
