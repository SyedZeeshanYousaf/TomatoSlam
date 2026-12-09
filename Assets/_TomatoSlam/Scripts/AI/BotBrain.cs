using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Simple fighter AI: advance, keep a fighting distance, strafe, throw with lead and error,
    /// and run to a crate when out of tomatoes.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(TomatoThrower), typeof(TeamMember))]
    public class BotBrain : MonoBehaviour
    {
        [Header("Combat")]
        [SerializeField] float engageRange = 26f;
        [SerializeField] float preferredMinDistance = 9f;
        [SerializeField] float preferredMaxDistance = 16f;
        [SerializeField] Vector2 throwInterval = new Vector2(0.9f, 2.0f);
        [SerializeField] float aimError = 0.9f;
        [SerializeField] float reactionTime = 0.35f;

        [Header("Movement")]
        [SerializeField] float avoidDistance = 1.6f;

        static readonly float[] AvoidAngles = { 45f, -45f, 90f, -90f, 135f, -135f };

        TeamMember me;
        TeamMember target;
        CharacterMotor motor;
        TomatoThrower thrower;

        float nextThink;
        float nextThrow;
        float strafeSign = 1f;
        float nextStrafeSwitch;
        Vector3 roamPoint;
        bool hasRoamPoint;

        Vector3 lastCheckPosition;
        float nextStuckCheck;
        float lastDesiredMagnitude;
        float unstickUntil;
        Vector3 unstickDirection;

        public bool Active { get; set; } = true;

        void Awake()
        {
            me = GetComponent<TeamMember>();
            motor = GetComponent<CharacterMotor>();
            thrower = GetComponent<TomatoThrower>();
        }

        void OnEnable()
        {
            nextThrow = Time.time + Random.Range(1f, 2f);
            hasRoamPoint = false;
        }

        void Update()
        {
            var match = MatchManager.Instance;
            if (!Active || !me.IsAlive || match == null)
            {
                motor.MoveInput = Vector3.zero;
                motor.Sprint = false;
                return;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + reactionTime;
                target = PickTarget(match);
            }
            if (target != null && !target.IsAlive) target = null;

            Vector3 pos = transform.position;
            Vector3 desired = Vector3.zero;
            float yaw = transform.eulerAngles.y;
            bool sprint = false;

            bool needAmmo = thrower.Ammo == 0 ||
                            (thrower.NearCrate && thrower.Ammo < thrower.MaxAmmo && (target == null || thrower.Ammo < 3));

            if (needAmmo)
            {
                var crate = TomatoCrate.Nearest(pos);
                if (crate != null && !thrower.NearCrate)
                {
                    Vector3 to = crate.transform.position - pos;
                    to.y = 0f;
                    desired = to.normalized;
                    yaw = YawOf(to);
                    sprint = true;
                }
                else if (target != null)
                {
                    yaw = YawOf(target.transform.position - pos);
                }
            }
            else if (target != null)
            {
                Vector3 to = target.transform.position - pos;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 forward = to / Mathf.Max(dist, 0.01f);
                Vector3 right = Vector3.Cross(Vector3.up, forward);

                float radial = dist > preferredMaxDistance ? 1f : dist < preferredMinDistance ? -0.8f : 0f;
                if (Time.time >= nextStrafeSwitch)
                {
                    strafeSign = Random.value < 0.5f ? -1f : 1f;
                    nextStrafeSwitch = Time.time + Random.Range(1.2f, 2.8f);
                }

                desired = forward * radial + right * (strafeSign * 0.75f);
                yaw = YawOf(forward);

                if (dist <= engageRange && Time.time >= nextThrow) TryThrow(dist);
            }
            else
            {
                if (!hasRoamPoint || (roamPoint - pos).sqrMagnitude < 4f)
                {
                    roamPoint = match.GetRoamPoint(me.Team);
                    hasRoamPoint = true;
                }
                Vector3 to = roamPoint - pos;
                to.y = 0f;
                desired = to.normalized;
                yaw = YawOf(to);
            }

            desired = Avoid(desired);
            desired = HandleStuck(pos, desired);

            motor.MoveInput = Vector3.ClampMagnitude(desired, 1f);
            motor.Sprint = sprint;
            motor.TargetYaw = yaw;
        }

        TeamMember PickTarget(MatchManager match)
        {
            TeamMember best = null;
            float bestDist = engageRange * engageRange * 2f;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || f.Team == me.Team || !f.IsAlive) continue;
                float d = (f.transform.position - transform.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = f;
                }
            }
            return best;
        }

        void TryThrow(float distance)
        {
            Vector3 chest = target.transform.position + Vector3.up * 1.2f;
            Vector3 eye = transform.position + Vector3.up * 1.6f;
            Vector3 toChest = chest - eye;

            // Need a clear line to the target.
            if (PhysicsUtil.Raycast(eye, toChest.normalized, toChest.magnitude, transform, out var hit) &&
                hit.collider.transform.root != target.transform.root)
            {
                nextThrow = Time.time + 0.3f;
                return;
            }

            float charge = Random.Range(0.25f, 1f);
            float flightTime = distance / thrower.SpeedFor(charge);
            Vector3 lead = target.Motor != null ? target.Motor.Velocity : Vector3.zero;
            lead.y = 0f;
            Vector3 aim = chest + lead * flightTime +
                          Random.insideUnitSphere * (aimError * Mathf.Clamp(distance / 12f, 0.5f, 2f));

            if (thrower.ThrowAt(aim, charge))
                nextThrow = Time.time + Random.Range(throwInterval.x, throwInterval.y);
        }

        Vector3 Avoid(Vector3 desired)
        {
            float mag = desired.magnitude;
            if (mag < 0.1f) return desired;

            Vector3 dir = desired / mag;
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (!PhysicsUtil.SphereCast(origin, 0.3f, dir, avoidDistance, transform, out _)) return desired;

            foreach (float angle in AvoidAngles)
            {
                Vector3 rotated = Quaternion.Euler(0f, angle, 0f) * dir;
                if (!PhysicsUtil.SphereCast(origin, 0.3f, rotated, avoidDistance, transform, out _))
                    return rotated * mag;
            }
            return -dir * mag;
        }

        Vector3 HandleStuck(Vector3 pos, Vector3 desired)
        {
            if (Time.time >= nextStuckCheck)
            {
                float moved = (pos - lastCheckPosition).sqrMagnitude;
                if (lastDesiredMagnitude > 0.3f && moved < 0.15f)
                {
                    hasRoamPoint = false;
                    strafeSign = -strafeSign;
                    float turn = Random.Range(90f, 180f) * (Random.value < 0.5f ? 1f : -1f);
                    unstickDirection = Quaternion.Euler(0f, turn, 0f) * transform.forward;
                    unstickUntil = Time.time + 0.7f;
                }
                lastCheckPosition = pos;
                nextStuckCheck = Time.time + 1f;
            }
            lastDesiredMagnitude = desired.magnitude;
            return Time.time < unstickUntil ? unstickDirection : desired;
        }

        static float YawOf(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude < 0.0001f ? 0f : Quaternion.LookRotation(dir).eulerAngles.y;
        }
    }
}
