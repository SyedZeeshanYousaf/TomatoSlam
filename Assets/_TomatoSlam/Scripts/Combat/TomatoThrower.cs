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

        [Header("Click to throw (human players)")]
        [Tooltip("Speed of a click throw (m/s). Faster = flatter, straighter to the crosshair.")]
        [SerializeField] float clickSpeed = 28f;
        [Tooltip("How red one click throw makes a shirt (0.12 = about 9 hits to be out).")]
        [SerializeField, Range(0.02f, 0.5f)] float clickRedness = 0.12f;
        [Tooltip("Hold the button: seconds between throws.")]
        [SerializeField, Range(0.2f, 2f)] float holdInterval = 0.45f;

        [Header("Crosshair lock (human players)")]
        [Tooltip("If the crosshair point is on (or this close to) a living enemy, the tomato locks on and always hits.")]
        [SerializeField] bool crosshairLock = true;
        [SerializeField, Range(0f, 2f)] float lockRadius = 0.7f;
        [Tooltip("Chance a throw with an enemy on the crosshair hits (1 = always, 0.75 = 3 out of 4).")]
        [SerializeField, Range(0f, 1f)] float lockHitChance = 0.75f;
        [Tooltip("On a missed roll the tomato flies this far past the enemy's side (m).")]
        [SerializeField, Range(0.5f, 3f)] float lockMissDistance = 1.3f;
        [Tooltip("Where on the enemy the locked tomato lands (height above their feet, m).")]
        [SerializeField] float lockHeight = 1.1f;

        [Header("Sound")]
        [Tooltip("3D AudioSource on the fighter (the \"Throw Sound\" child) that plays the throw.")]
        [SerializeField] AudioSource throwAudio;
        [SerializeField] AudioClip throwSound;
        [SerializeField, Range(0f, 1f)] float throwVolume = 0.8f;
        [Tooltip("Random pitch +/- this amount so repeated throws don't sound identical.")]
        [SerializeField, Range(0f, 0.3f)] float throwPitchVariation = 0.08f;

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
        Func<Vector3> liveAim;   // click throws: where the crosshair is when the tomato leaves the hand

        public int Ammo { get; private set; }
        /// <summary>Tomatoes a round starts with.</summary>
        public int MaxAmmo => Capacity;
        /// <summary>Most tomatoes a fighter can carry: the difficulty's Start Tomatoes (Easy 25 .. Extreme 100), else Ammo Capacity.</summary>
        public int Capacity
        {
            get { var tune = TomatoFlood.Tuning; return tune != null && tune.startTomatoes > 0 ? tune.startTomatoes : ammoCapacity; }
        }
        public bool IsCharging { get; private set; }
        public float Charge { get; private set; }
        public bool NearCrate { get; private set; }

        /// <summary>0..1 progress of the cart timer while standing at a cart (host / offline only).</summary>
        public float RestockProgress => restockTime > 0f ? Mathf.Clamp01(restockTimer / restockTime) : 0f;
        /// <summary>Tomatoes per cart refill: the difficulty's Refill Tomatoes (Easy 5 .. Extreme 25), else Restock Amount.</summary>
        public int RestockAmount
        {
            get { var tune = TomatoFlood.Tuning; return tune != null && tune.refillTomatoes > 0 ? tune.refillTomatoes : restockAmount; }
        }
        public float RestockTime => restockTime;
        /// <summary>Time.time of the last restock and how many tomatoes it gave (host / offline only).</summary>
        public float LastRestockTime { get; private set; } = -10f;
        public int LastRestockGiven { get; private set; }
        public bool IsThrowing => hasPending;
        public Tomato TomatoPrefab => tomatoPrefab;
        public float LockHeight => lockHeight;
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
            int before = Ammo;
            Ammo = ammo;
            if (ammo > before) LogAmmoUp(before, "copied from host (online)");
            IsCharging = charging;
            Charge = charge;
            NearCrate = nearCrate;
        }

        void Update()
        {

            if (IsCharging) Charge = Mathf.Min(1f, Charge + Time.deltaTime / chargeTime);

            if (hasPending && Time.time >= pendingDeadline) ReleaseFromAnimation();

            // Tomato cart: stand next to it for restockTime seconds and get restockAmount tomatoes.
            // Only living fighters can restock, and leaving the cart (or dying) restarts the timer.
            NearCrate = member != null && member.IsAlive && TomatoCrate.AnyInRange(transform.position);
            if (NearCrate && Ammo < Capacity)
            {
                restockTimer += Time.deltaTime;
                if (restockTimer >= restockTime)
                {
                    int before = Ammo;
                    Ammo = Mathf.Min(Capacity, Ammo + RestockAmount);
                    LogAmmoUp(before, "tomato cart restock (stood at a cart " + restockTime + "s)");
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

        /// <summary>Test log: every time the LOCAL player's tomatoes go up, say why (Editor / development builds only).</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void LogAmmoUp(int before, string reason)
        {
            if (Ammo <= before || member == null || !member.IsHuman) return;
            var mm = MatchManager.Instance;
            if (mm != null && mm.LocalPlayer != null && mm.LocalPlayer != member) return;
            Debug.Log($"[AmmoTest] {member.DisplayName}: {before} -> {Ammo} (+{Ammo - before}) because: {reason}  | round {(mm != null ? mm.Round : 0)}, t={Time.time:0.0}s, pos={transform.position}");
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

        public float HoldInterval => holdInterval;

        /// <summary>
        /// Click throw: starts at once, no charging. The aim is read again when the tomato leaves the hand,
        /// so it goes where the camera points then, also while turning.
        /// </summary>
        public bool ThrowNow(Func<Vector3> aim)
        {
            if (aim == null || !CanThrow) return false;
            liveAim = aim;
            if (StartThrow(aim(), 0f, false)) return true;
            liveAim = null;
            return false;
        }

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
            if (liveAim != null) pendingTarget = liveAim();
            if (member != null && member.IsAlive) Launch(pendingTarget, pendingCharge);
            liveAim = null;
        }

        void Launch(Vector3 target, float charge)
        {
            if (Ammo <= 0) return;
            bool click = liveAim != null;
            float speed = click ? clickSpeed : SpeedFor(charge);
            float redness = click ? clickRedness : baseRedness + fullChargeBonus * Mathf.Clamp01(charge);
            Vector3 origin = ThrowOrigin;
            TeamMember locked = FindLock(target, out bool onCap);
            Vector3 local = locked != null && onCap ? locked.Cap.LocalCentreIn(locked.transform) : new Vector3(0f, lockHeight, 0f);
            if (locked != null)
            {
                target = locked.transform.TransformPoint(local);
                var tune = TomatoFlood.Tuning;   // difficulty's accuracy (Arena > TomatoFlood > Levels), else this prefab's
                if (UnityEngine.Random.value > (tune != null ? tune.crosshairHitChance : lockHitChance))
                {
                    // missed roll: aim just past the enemy's left or right side, no lock-on
                    Vector3 side = Vector3.Cross(Vector3.up, (target - origin).normalized).normalized;
                    target += side * (UnityEngine.Random.value < 0.5f ? -lockMissDistance : lockMissDistance);
                    locked = null;
                }
            }
            Vector3 velocity = click && !Ballistics.InRange(origin, target, speed, Ballistics.Gravity)
                ? (target - origin).normalized * speed   // sky or too far: straight along the crosshair
                : Ballistics.SolveVelocity(origin, target, speed, Ballistics.Gravity);
            Tomato tomato = Tomato.Spawn(tomatoPrefab, origin, UnityEngine.Random.rotation);
            tomato.Launch(velocity, member, redness, ownColliders);
            if (locked != null) tomato.HomeOn(locked, local);
            PlayThrowSound(charge);
            Ammo--;
        }

        static readonly Collider[] lockHits = new Collider[16];

        /// <summary>A living enemy on (or within lockRadius of) the crosshair point, for human throwers. Null = normal throw.</summary>
        TeamMember FindLock(Vector3 aimPoint, out bool onCap)
        {
            onCap = false;
            if (!crosshairLock || member == null || !member.IsHuman) return null;
            int n = Physics.OverlapSphereNonAlloc(aimPoint, lockRadius, lockHits, ~0, QueryTriggerInteraction.Ignore);
            TeamMember best = null; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var tm = lockHits[i].GetComponentInParent<TeamMember>();
                if (tm == null || tm == member || tm.Team == member.Team || !tm.IsAlive) continue;
                float d = (lockHits[i].ClosestPoint(aimPoint) - aimPoint).sqrMagnitude;
                if (d < bestD) { bestD = d; best = tm; onCap = RedCap.HitBy(lockHits[i]) != null; }
            }
            return best;
        }

        /// <summary>The juicy swish as the tomato leaves the hand. A fully charged throw is a bit louder and deeper.
        /// Also used for replaying a throw.</summary>
        public void PlayThrowSound(float charge = 0.5f)
        {
            if (throwSound == null || !GameSettings.SoundOn) return;   // Settings > Sound
            charge = Mathf.Clamp01(charge);
            float vol = throwVolume * Mathf.Lerp(0.8f, 1f, charge);
            float pitch = Mathf.Lerp(1.05f, 0.92f, charge) + UnityEngine.Random.Range(-throwPitchVariation, throwPitchVariation);
            if (throwAudio != null) { throwAudio.pitch = pitch; throwAudio.PlayOneShot(throwSound, vol * GameSettings.SoundVolume); }
            else SplashAudio.Play(new[] { throwSound }, ThrowOrigin, vol, 3f, 30f, throwPitchVariation);
        }

#if UNITY_EDITOR
        /// <summary>Adds a "Throw Sound" child AudioSource and links it and the clip (used by the PhoneBridge "throw-sound" command).</summary>
        public void SetupThrowSoundInEditor(AudioClip clip)
        {
            var t = transform.Find("Throw Sound");
            var go = t != null ? t.gameObject : new GameObject("Throw Sound");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var src = go.GetComponent<AudioSource>(); if (src == null) src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = false; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f; src.maxDistance = 30f; src.dopplerLevel = 0f; src.spread = 30f;
            throwAudio = src; throwSound = clip;
        }
#endif

        /// <summary>Start of every round: the difficulty's starting tomatoes (Easy 25 .. Extreme 100).</summary>
        public void Refill()
        {
            int before = Ammo;
            Ammo = Capacity;
            restockTimer = 0f;
            hasPending = false;
            liveAim = null;
            CancelCharge();
            LogAmmoUp(before, "new round refill");
        }
    }
}
