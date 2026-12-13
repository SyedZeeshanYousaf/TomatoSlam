using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Moves a fighter. Knows nothing about input: the PlayerController (human) or
    /// BotBrain (AI) sets MoveInput / TargetYaw each frame. Later the network layer
    /// can drive it the same way.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CharacterMotor : MonoBehaviour
    {
        [Header("Speed")]
        [SerializeField] float walkSpeed = 3.45f;
        [SerializeField] float sprintSpeed = 5.25f;
        [Tooltip("How fast you reach full speed. High = snappy Roblox-style starts.")]
        [SerializeField] float acceleration = 30f;
        [Tooltip("How fast you stop. High = no sliding when you let go of the keys.")]
        [SerializeField] float deceleration = 45f;
        [SerializeField] float turnSpeed = 720f;

        [Header("Jump & gravity")]
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -22f;

        CharacterController controller;
        Vector3 planarVelocity;
        float verticalVelocity;
        bool jumpRequested;

        /// <summary>World-space planar move direction, magnitude 0..1.</summary>
        public Vector3 MoveInput { get; set; }
        public bool Sprint { get; set; }
        public float TargetYaw { get; set; }
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>Set by TomatoFlood: slower when wading through tomato juice.</summary>
        public float WadeMultiplier { get; set; } = 1f;
        /// <summary>Set by TomatoFlood: lower jumps in deep juice.</summary>
        public float JumpMultiplier { get; set; } = 1f;

        /// <summary>Online clients: the host moves this fighter; the motor only measures speed for animation.</summary>
        public bool Puppet { get; set; }
        bool puppetGrounded = true;
        Vector3 puppetLastPos, puppetVelocity;

        public Vector3 Velocity => Puppet ? puppetVelocity : planarVelocity + Vector3.up * verticalVelocity;
        public bool IsGrounded => Puppet ? puppetGrounded : controller != null && controller.enabled && controller.isGrounded;

        public void SetPuppetGrounded(bool grounded) => puppetGrounded = grounded;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            TargetYaw = transform.eulerAngles.y;
        }

        public void Jump() => jumpRequested = true;

        void Update()
        {
            if (Puppet)
            {
                float dt = Time.deltaTime;
                if (dt > 0f)
                {
                    Vector3 p = transform.position;
                    Vector3 v = (p - puppetLastPos) / dt;
                    if (v.sqrMagnitude > 900f) v = Vector3.zero; // teleport
                    puppetVelocity = Vector3.Lerp(puppetVelocity, v, 1f - Mathf.Exp(-12f * dt));
                    puppetLastPos = p;
                }
                return;
            }

            if (!controller.enabled)
            {
                planarVelocity = Vector3.zero;
                verticalVelocity = 0f;
                return;
            }

            Vector3 move = MoveInput;
            move.y = 0f;
            var tune = TomatoFlood.Tuning;   // the difficulty's speeds (Arena > TomatoFlood > Levels), else this prefab's
            float walk = tune != null ? tune.walkSpeed : walkSpeed, sprint = tune != null ? tune.runSpeed : sprintSpeed;
            Vector3 desired = Vector3.ClampMagnitude(move, 1f) * ((Sprint ? sprint : walk) * SpeedMultiplier * WadeMultiplier);
            float rate = desired.sqrMagnitude >= planarVelocity.sqrMagnitude ? acceleration : deceleration;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, rate * Time.deltaTime);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (jumpRequested) verticalVelocity = Mathf.Sqrt(2f * jumpHeight * JumpMultiplier * -gravity);
            }
            jumpRequested = false;

            verticalVelocity += gravity * Time.deltaTime;
            controller.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, TargetYaw, turnSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            TargetYaw = yaw;
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
            MoveInput = Vector3.zero;
            controller.enabled = true;
            puppetLastPos = position;
            NetBridge.Teleported?.Invoke(this, position, yaw);
        }
    }
}
