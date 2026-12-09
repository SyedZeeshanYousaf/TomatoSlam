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
        [SerializeField] float walkSpeed = 4.6f;
        [SerializeField] float sprintSpeed = 7f;
        [SerializeField] float acceleration = 14f;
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

        public Vector3 Velocity => planarVelocity + Vector3.up * verticalVelocity;
        public bool IsGrounded => controller != null && controller.enabled && controller.isGrounded;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            TargetYaw = transform.eulerAngles.y;
        }

        public void Jump() => jumpRequested = true;

        void Update()
        {
            if (!controller.enabled)
            {
                planarVelocity = Vector3.zero;
                verticalVelocity = 0f;
                return;
            }

            Vector3 move = MoveInput;
            move.y = 0f;
            Vector3 desired = Vector3.ClampMagnitude(move, 1f) * ((Sprint ? sprintSpeed : walkSpeed) * SpeedMultiplier);
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, acceleration * Time.deltaTime);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (jumpRequested) verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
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
        }
    }
}
