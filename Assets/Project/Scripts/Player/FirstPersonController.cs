
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour, SilentSignal.IChapterPlayer
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private Animator animator;
    [SerializeField] private Light flashlight;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float runSpeed = 5f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float jumpHeight = 1.2f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float lookLimit = 85f;

    [Header("Animation")]
    [SerializeField] private float animationDamping = 0.1f;

    private CharacterController controller;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float cameraPitch;
    private bool controlEnabled;
    private bool spawnPlaced;
    private bool grounded;
    private bool jumpInProgress;
    private float speedMultiplier = 1f;
    private bool runAllowed = true;
    private bool jumpAllowed = true;
    private Vector3 lookOffset;

    public bool IsRunning { get; private set; }
    public bool IsGrounded => controller.isGrounded;
    public Transform RootTransform => transform;
    public Transform ViewPivot => cameraPivot;
    public Animator CharacterAnimator => animator;
    /// <summary>Whether the player currently has control (SetControlEnabled).</summary>
    public bool ControlEnabled => controlEnabled;
    /// <summary>Vertical speed the controller is moving at (gravity -20, so not real-world falling speed).</summary>
    public float VerticalVelocity => verticalVelocity;
    /// <summary>Camera pitch in degrees (positive looks down), without any look offset.</summary>
    public float Pitch => cameraPitch;
    /// <summary>The camera pivot's local rotation this controller wants: pitch, then the look offset.</summary>
    public Quaternion ViewLocalRotation => Quaternion.Euler(cameraPitch, 0f, 0f) * Quaternion.Euler(lookOffset);

    /// <summary>Injuries and similar: scales walk and run speed, and can switch running and jumping off.
    /// The animation still blends against the normal speeds, so a slowed walk looks slower.</summary>
    public void SetMovementModifiers(float speedMultiplier, bool canRun, bool canJump)
    {
        this.speedMultiplier = Mathf.Max(0f, speedMultiplier);
        runAllowed = canRun;
        jumpAllowed = canJump;
    }

    /// <summary>Sets the look pitch (clamped to the look limit), e.g. to ease the view down to something held.</summary>
    public void SetPitch(float degrees)
    {
        cameraPitch = Mathf.Clamp(degrees, -lookLimit, lookLimit);
        ApplyView();
    }

    /// <summary>An extra camera rotation on top of the player's look (pitch, yaw, roll in degrees), for shakes,
    /// knock-downs and the like. It does not change where the player is looking. Zero to clear.</summary>
    public void SetLookOffset(Vector3 eulerDegrees)
    {
        lookOffset = eulerDegrees;
        ApplyView();
    }

    private void ApplyView()
    {
        if (cameraPivot != null) cameraPivot.localRotation = ViewLocalRotation;
    }

    private static readonly int MoveX =
        Animator.StringToHash("MoveX");

    private static readonly int MoveY =
        Animator.StringToHash("MoveY");
    private static readonly int Jump =
        Animator.StringToHash("Jump");
    private static readonly int Fall =
        Animator.StringToHash("IsFalling");
    private static readonly int Land =
        Animator.StringToHash("Land");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        grounded = controller.isGrounded;
        if (flashlight != null) flashlight.enabled = false;

        if (cameraPivot == null || animator == null)
        {
            Debug.LogError(
                "Assign CameraPivot and Animator to PlayerRig."
            );

            enabled = false;
        }
    }

    private void Start()
    {
        // The standalone player-development scene has no chapter loader or spawn marker.
        spawnPlaced = FindAnyObjectByType<SilentSignal.ChapterLoader>() == null;
        controlEnabled = spawnPlaced;
        LockCursor();
    }

    private void Update()
    {
        if (!spawnPlaced || !controlEnabled)
        {
            horizontalVelocity = Vector3.zero;
            IsRunning = false;
            if (animator != null)
            {
                animator.SetFloat(MoveX, 0f, animationDamping, Time.deltaTime);
                animator.SetFloat(MoveY, 0f, animationDamping, Time.deltaTime);
            }
            ApplyView();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        HandleCursor(keyboard, mouse);

        bool canControl =
            Cursor.lockState == CursorLockMode.Locked;

        if (canControl && mouse != null)
            HandleMouseLook(mouse);

        HandleMovement(keyboard, canControl);
        ApplyView();
        UpdateAnimation();
        bool flashlightAllowed = !SceneManager.GetSceneByName("Ch01_Root").isLoaded;
        if (canControl && flashlightAllowed && SilentSignal.Inp.FlashlightPressed() && flashlight != null &&
            SilentSignal.Inventory.Has(SilentSignal.ItemId.Flashlight))
            flashlight.enabled = !flashlight.enabled;
    }

    private void HandleCursor(
        Keyboard keyboard,
        Mouse mouse)
    {
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                 Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }
    }

    private void HandleMouseLook(Mouse mouse)
    {
        Vector2 mouseDelta = mouse.delta.ReadValue();

        float mouseX =
            mouseDelta.x * mouseSensitivity;

        float mouseY =
            mouseDelta.y * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        cameraPitch -= mouseY;

        cameraPitch = Mathf.Clamp(
            cameraPitch,
            -lookLimit,
            lookLimit
        );

        ApplyView();
    }

    private void HandleMovement(
        Keyboard keyboard,
        bool canControl)
    {
        Vector2 input = Vector2.zero;

        if (canControl && keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                input.y += 1f;

            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                input.y -= 1f;

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                input.x -= 1f;

            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                input.x += 1f;
        }

        input = Vector2.ClampMagnitude(input, 1f);

        IsRunning =
            canControl && runAllowed &&
            keyboard != null && keyboard.leftShiftKey.isPressed &&
            input.y > 0.9f &&
            Mathf.Abs(input.x) < 0.1f;

        float speed = IsRunning
            ? runSpeed
            : walkSpeed;

        Vector3 moveDirection =
            transform.right * input.x +
            transform.forward * input.y;

        Vector3 targetVelocity =
            moveDirection * (speed * speedMultiplier);

        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            acceleration * Time.deltaTime
        );

        bool wasGrounded = controller.isGrounded || grounded;

        if (wasGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        if (canControl && keyboard != null && keyboard.spaceKey.wasPressedThisFrame && wasGrounded && jumpAllowed)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpInProgress = true;
            wasGrounded = false;
            if (animator != null)
            {
                animator.ResetTrigger(Land);
                animator.SetTrigger(Jump);
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity =
            horizontalVelocity +
            Vector3.up * verticalVelocity;

        controller.Move(
            finalVelocity * Time.deltaTime
        );

        grounded = controller.isGrounded;
        if (animator != null)
        {
            animator.SetBool(Fall, jumpInProgress && !grounded && verticalVelocity <= 0f);
            if (jumpInProgress && !wasGrounded && grounded)
            {
                animator.SetBool(Fall, false);
                animator.SetTrigger(Land);
                jumpInProgress = false;
            }
        }
    }

    private void UpdateAnimation()
    {
        Vector3 localVelocity =
            transform.InverseTransformDirection(
                controller.velocity
            );

        float moveX = Mathf.Clamp(
            localVelocity.x / walkSpeed,
            -1f,
            1f
        );

        float forwardSpeed = localVelocity.z;

        float moveY;

        if (forwardSpeed <= walkSpeed)
        {
            moveY = Mathf.Clamp(
                forwardSpeed / walkSpeed,
                -1f,
                1f
            );
        }
        else
        {
            moveY = 1f + Mathf.InverseLerp(
                walkSpeed,
                runSpeed,
                forwardSpeed
            );
        }

        animator.SetFloat(
            MoveX,
            moveX,
            animationDamping,
            Time.deltaTime
        );

        animator.SetFloat(
            MoveY,
            moveY,
            animationDamping,
            Time.deltaTime
        );
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        ResetMotion();
        cameraPitch = 0f;
        ApplyView();
        spawnPlaced = true;
    }

    public void ResetMotion()
    {
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        grounded = false;
        if (controller != null && controller.enabled)
        {
            controller.Move(Vector3.down * 0.05f);
            grounded = controller.isGrounded;
        }
        jumpInProgress = false;
        IsRunning = false;
        if (animator != null)
        {
            animator.SetBool(Fall, false);
            animator.ResetTrigger(Jump);
            animator.ResetTrigger(Land);
        }
    }

    public void SetControlEnabled(bool enabled)
    {
        controlEnabled = enabled;
        if (enabled) LockCursor();
    }
}
