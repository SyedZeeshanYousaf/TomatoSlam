using UnityEngine;
using UnityEngine.InputSystem;

namespace TomatoSlam
{
    /// <summary>
    /// Human input (keyboard + mouse, or gamepad) -> motor, thrower and camera.
    /// Mouse: WASD move, mouse look, Left Click throws at the crosshair (hold = keep throwing), Shift sprint, Space jump,
    /// Esc frees the cursor.
    /// Gamepad: left stick move, right stick look, Right Trigger throws, A jumps.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor), typeof(TomatoThrower), typeof(TeamMember))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] float mouseSensitivity = 0.1f;
        [SerializeField] float gamepadLookSpeed = 160f;
        [Tooltip("On-screen controls: degrees of camera turn per 1080p-screen pixel dragged.")]
        [SerializeField] float touchLookSensitivity = 0.13f;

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
            aimPoint = () => cam != null ? cam.GetAimPoint(transform) : transform.position + transform.forward * 20f;
            if (preview != null) preview.Hide();
            SetCursorLocked(!TouchInput.ShouldShow()); // touch controls need a free pointer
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
            // keyboard (WASD / Shift / Space) also works on a computer while the on-screen touch controls are shown (the cursor is free then)
            bool keyboardActive = mouseActive || !Application.isMobilePlatform;

            if (cam != null)
            {
                Vector2 look = Vector2.zero;
                if (mouseActive && mouse != null) look += mouse.delta.ReadValue() * mouseSensitivity;
                if (pad != null) look += pad.rightStick.ReadValue() * (gamepadLookSpeed * Time.deltaTime);
                look += TouchInput.ConsumeLook() * (touchLookSensitivity * 1080f / Mathf.Max(1, Screen.height));
                cam.AddLook(look);
            }

            if (!InputEnabled || !member.IsAlive || cam == null)
            {
                StopActing();
                return;
            }

            // Movement
            Vector2 move = Vector2.zero;
            if (keyboard != null && keyboardActive)
            {
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
            }
            if (pad != null) move += pad.leftStick.ReadValue();
            move += TouchInput.Move;
            move = Vector2.ClampMagnitude(move, 1f);

            motor.MoveInput = cam.PlanarForward * move.y + cam.PlanarRight * move.x;
            motor.Sprint = (keyboard != null && keyboardActive && keyboard.leftShiftKey.isPressed) ||
                           (pad != null && pad.leftStickButton.isPressed);
            motor.TargetYaw = cam.Yaw;

            if ((keyboard != null && keyboardActive && keyboard.spaceKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame) || TouchInput.JumpPressed)
                motor.Jump();

            // Throwing: one click = one tomato at the crosshair, at once. Holding the button keeps throwing.
            bool firePressed = (mouseActive && mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                               (pad != null && pad.rightTrigger.wasPressedThisFrame) || TouchInput.FirePressed;
            bool fireHeld = (mouseActive && mouse != null && mouse.leftButton.isPressed) ||
                            (pad != null && pad.rightTrigger.isPressed) || TouchInput.FireHeld;

            if (firePressed) { clickUntil = Time.time + ClickBuffer; holding = true; }
            if (!fireHeld) holding = false;

            bool wantThrow = Time.time <= clickUntil || (holding && Time.time >= nextHoldThrow);
            if (wantThrow && thrower.ThrowNow(aimPoint))
            {
                clickUntil = -1f;
                nextHoldThrow = Time.time + thrower.HoldInterval;
            }
        }

        const float ClickBuffer = 0.25f;   // a click during the previous throw still counts
        float clickUntil = -1f, nextHoldThrow;
        bool holding;                      // the button went down in the game (not on a menu button) and is still down
        System.Func<Vector3> aimPoint;

        void StopActing()
        {
            motor.MoveInput = Vector3.zero;
            motor.Sprint = false;
            holding = false;
            clickUntil = -1f;
        }
    }
}
