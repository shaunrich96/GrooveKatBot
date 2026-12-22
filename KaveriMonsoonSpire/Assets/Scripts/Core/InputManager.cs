using UnityEngine;

#if UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kaveri.Core
{
    /// <summary>
    /// Unified input layer. Supports both Unity's Input System package (Xbox / PS5 controllers)
    * and legacy Input Manager keyboard fallback. Normalizes all inputs so the
    * rest of the game doesn't care which device is being used.
    * </summary>
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set; }

        [Header("Device")]
        [Tooltip("Enable to use Unity Input System package for Xbox / PlayStation controller support")]
        public bool useInputSystemPackage = true;

        [Header("Legacy Fallback (Keyboard)")]
        public KeyCode jumpKey = KeyCode.Space;
        public KeyCode dashKey = KeyCode.X;
        public KeyCode shootKey = KeyCode.Z;
        public KeyCode skillTreeKey = KeyCode.S;
        public KeyCode pauseKey = KeyCode.Escape;

        [Header("Controller Deadzones")]
        public float leftStickDeadzone = 0.2f;
        public float rightStickDeadzone = 0.2f;
        public float triggerDeadzone = 0.1f;

        // Cached values
        private Vector2 moveInput;
        private bool jumpPressed;
        private bool dashPressed;
        private bool shootPressed;
        private bool skillTreePressed;
        private bool pausePressed;
        private bool shootHeld;
        private Vector2 aimDirection;

#if UNITY_INPUT_SYSTEM
        private PlayerInput input;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

#if UNITY_INPUT_SYSTEM
            if (useInputSystemPackage)
            {
                input = new PlayerInput();
                input.Enable();
            }
#endif
        }

        private void OnDestroy()
        {
#if UNITY_INPUT_SYSTEM
            if (input != null) input.Disable();
#endif
        }

        private void Update()
        {
#if UNITY_INPUT_SYSTEM
            if (useInputSystemPackage && input != null)
            {
                ReadInputSystem();
            }
            else
            {
                ReadLegacyInput();
            }
#else
            ReadLegacyInput();
#endif
        }

        private void ReadInputSystem()
        {
            // Movement (left stick or D-pad)
            moveInput = input.Gameplay.Move.ReadValue<Vector2>();

            // Apply deadzone
            if (moveInput.magnitude < leftStickDeadzone)
                moveInput = Vector2.zero;

            // Jump (A / Cross button)
            jumpPressed = input.Gameplay.Jump.triggered;

            // Dash (B / Circle button)
            dashPressed = input.Gameplay.Dash.triggered;

            // Shoot (X / Square button) or Right Trigger
            shootPressed = input.Gameplay.Shoot.triggered;
            float rightTrigger = input.Gameplay.RightTrigger.ReadValue<float>();
            if (rightTrigger > triggerDeadzone)
                shootPressed = true;

            // Aim direction (right stick)
            aimDirection = input.Gameplay.Aim.ReadValue<Vector2>();
            if (aimDirection.magnitude < rightStickDeadzone)
                aimDirection = Vector2.zero;

            // Skill tree (Y / Triangle button)
            skillTreePressed = input.Gameplay.SkillTree.triggered;

            // Pause (Start / Options button)
            pausePressed = input.Gameplay.Pause.triggered;
        }

        private void ReadLegacyInput()
        {
            moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

            jumpPressed = Input.GetKeyDown(jumpKey);
            dashPressed = Input.GetKeyDown(dashKey);
            shootPressed = Input.GetKeyDown(shootKey);
            shootHeld = Input.GetKey(shootKey);
            skillTreePressed = Input.GetKeyDown(skillTreeKey);
            pausePressed = Input.GetKeyDown(pauseKey);
            aimDirection = Vector2.zero; // Keyboard doesn't have aim stick
        }

        // Public accessors
        public Vector2 MoveInput => moveInput;
        public bool JumpPressed => jumpPressed;
        public bool DashPressed => dashPressed;
        public bool ShootPressed => shootPressed;
        public bool ShootHeld => shootHeld;
        public bool SkillTreePressed => skillTreePressed;
        public bool PausePressed => pausePressed;
        public Vector2 AimDirection => aimDirection;

        // Controller vibration / rumble (Xbox / PlayStation)
        public void Rumble(float lowFrequency, float highFrequency, float duration)
        {
#if UNITY_INPUT_SYSTEM
            if (!useInputSystemPackage) return;

            foreach (var pad in Gamepad.all)
            {
                if (pad.current.rumbleMotor != null)
                {
                    pad.SetMotorSpeeds(lowFrequency, highFrequency);
                }
            }

            // Stop after duration
            Invoke(nameof(StopRumble), duration);
#else
            // No rumble without Input System package
#endif
        }

        private void StopRumble()
        {
#if UNITY_INPUT_SYSTEM
            foreach (var pad in Gamepad.all)
            {
                if (pad.current.rumbleMotor != null)
                    pad.SetMotorSpeeds(0f, 0f);
            }
#endif
        }

        public bool IsControllerConnected()
        {
#if UNITY_INPUT_SYSTEM
            return Gamepad.all.Count > 0;
#else
            return false;
#endif
        }
    }
}

/// <summary>
/// Input System action definitions. This is generated code stub —
* in Unity, create Assets/Input/InputActions.inputactions with the
* actions listed below, then generate the C# class PlayerInput.
/// </summary>
#if UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem;

public partial class PlayerInput : IInputActionCollection
{
    public InputActionMap Gameplay { get; }

    public PlayerInput()
    {
        Gameplay = new InputActionMap("Gameplay");

        // Movement
        Gameplay.AddAction("Move", binding: "<Gamepad>/leftStick", processors: "deadzone(min=0.2)");
        Gameplay.AddAction("Move", binding: "<Gamepad>/dpad");

        // Buttons
        Gameplay.AddAction("Jump", binding: "<Gamepad>/buttonSouth");   // A / Cross
        Gameplay.AddAction("Dash", binding: "<Gamepad>/buttonEast");    // B / Circle
        Gameplay.AddAction("Shoot", binding: "<Gamepad>/buttonWest");   // X / Square
        Gameplay.AddAction("Shoot", binding: "<Gamepad>/rightTrigger"); // Right trigger alt
        Gameplay.AddAction("SkillTree", binding: "<Gamepad>/buttonNorth"); // Y / Triangle
        Gameplay.AddAction("Pause", binding: "<Gamepad>/start");        // Start / Options

        // Aim (right stick)
        Gameplay.AddAction("Aim", binding: "<Gamepad>/rightStick");

        Gameplay.Enable();
    }
}
#endif
