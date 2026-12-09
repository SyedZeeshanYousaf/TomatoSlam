using UnityEngine;
using UnityEngine.InputSystem;

namespace TomatoSlam
{
    /// <summary>
    /// Human input (keyboard + mouse, or gamepad) -> motor, thrower and camera.
    /// Mouse: WASD move, Shift sprint, Space jump, hold Left Click to charge and release to throw,
    /// Right Click cancels, Esc frees the cursor.
    /// Gamepad: left stick move, right stick look, hold Right Trigger to throw, B cancels, A jumps.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(TomatoThrower), typeof(TeamMember))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] float mouseSensitivity = 0.1f;
        [SerializeField] float gamepadLookSpeed = 160f;

        CharacterMotor motor;
        TomatoThrower thrower;
        TeamMember member;
        TrajectoryPreview preview;
        OverShoulderCamera cam;

        /// <summary>False during countdowns and round breaks. Looking around still works.</summary>
        public bool InputEnabled { get; set; } = true;

        public static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            thrower = GetComponent<TomatoThrower>();
            member = GetComponent<TeamMember>();
            preview = GetComponent<TrajectoryPreview>();
        }

        void Start()
        {
            cam = FindFirstObjectByType<OverShoulderCamera>();
            if (cam != null) cam.SetTarget(transform, true);
            SetCursorLocked(true);
        }

        void OnDisable()
        {
            if (preview != null) preview.Hide();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
            bool mouseActive = CursorLocked;

            if (cam != null)
            {
                Vector2 look = Vector2.zero;
                if (mouseActive && mouse != null) look += mouse.delta.ReadValue() * mouseSensitivity;
                if (pad != null) look += pad.rightStick.ReadValue() * (gamepadLookSpeed * Time.deltaTime);
                cam.AddLook(look);
            }

            if (!InputEnabled || !member.IsAlive || cam == null)
            {
                StopActing();
                return;
            }

            // Movement
            Vector2 move = Vector2.zero;
            if (keyboard != null && mouseActive)
            {
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
            }
            if (pad != null) move += pad.leftStick.ReadValue();
            move = Vector2.ClampMagnitude(move, 1f);

            motor.MoveInput = cam.PlanarForward * move.y + cam.PlanarRight * move.x;
            motor.Sprint = (keyboard != null && mouseActive && keyboard.leftShiftKey.isPressed) ||
                           (pad != null && pad.leftStickButton.isPressed);
            motor.TargetYaw = cam.Yaw;

            if ((keyboard != null && mouseActive && keyboard.spaceKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame))
                motor.Jump();

            // Throwing
            bool firePressed = (mouseActive && mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                               (pad != null && pad.rightTrigger.wasPressedThisFrame);
            bool fireHeld = (mouseActive && mouse != null && mouse.leftButton.isPressed) ||
                            (pad != null && pad.rightTrigger.isPressed);
            bool cancel = (mouseActive && mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                          (pad != null && pad.buttonEast.wasPressedThisFrame);

            if (firePressed) thrower.BeginCharge();

            if (thrower.IsCharging)
            {
                if (cancel)
                {
                    thrower.CancelCharge();
                    if (preview != null) preview.Hide();
                }
                else
                {
                    Vector3 aim = cam.GetAimPoint(transform);
                    if (!fireHeld)
                    {
                        thrower.ReleaseAt(aim);
                        if (preview != null) preview.Hide();
                    }
                    else if (preview != null)
                    {
                        Vector3 v = Ballistics.SolveVelocity(thrower.ThrowOrigin, aim, thrower.CurrentSpeed, Ballistics.Gravity);
                        preview.Show(thrower.ThrowOrigin, v, transform);
                    }
                }
            }
            else if (preview != null)
            {
                preview.Hide();
            }

            cam.Aiming = thrower.IsCharging;
        }

        void StopActing()
        {
            motor.MoveInput = Vector3.zero;
            motor.Sprint = false;
            if (thrower.IsCharging) thrower.CancelCharge();
            if (preview != null) preview.Hide();
            if (cam != null) cam.Aiming = false;
        }
    }
}
