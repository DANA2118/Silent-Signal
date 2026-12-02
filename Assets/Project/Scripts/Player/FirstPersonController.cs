
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour, SilentSignal.IChapterPlayer
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private Animator animator;
    [SerializeField] private Light flashlight;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float runSpeed = 4.5f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float gravity = -20f;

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

    public bool IsRunning { get; private set; }
    public bool IsGrounded => controller.isGrounded;
    public Transform RootTransform => transform;
    public Transform ViewPivot => cameraPivot;
    public Animator CharacterAnimator => animator;

    private static readonly int MoveX =
        Animator.StringToHash("MoveX");

    private static readonly int MoveY =
        Animator.StringToHash("MoveY");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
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
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard == null || mouse == null)
            return;

        HandleCursor(keyboard, mouse);

        bool canControl =
            Cursor.lockState == CursorLockMode.Locked;

        if (canControl)
            HandleMouseLook(mouse);

        HandleMovement(keyboard, canControl);
        UpdateAnimation();
        if (canControl && SilentSignal.Inp.FlashlightPressed() && flashlight != null &&
            SilentSignal.Inventory.Has(SilentSignal.ItemId.Flashlight))
            flashlight.enabled = !flashlight.enabled;
    }

    private void HandleCursor(
        Keyboard keyboard,
        Mouse mouse)
    {
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse.leftButton.wasPressedThisFrame &&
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

        cameraPivot.localRotation =
            Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    private void HandleMovement(
        Keyboard keyboard,
        bool canControl)
    {
        Vector2 input = Vector2.zero;

        if (canControl)
        {
            if (keyboard.wKey.isPressed)
                input.y += 1f;

            if (keyboard.sKey.isPressed)
                input.y -= 1f;

            if (keyboard.aKey.isPressed)
                input.x -= 1f;

            if (keyboard.dKey.isPressed)
                input.x += 1f;
        }

        input = Vector2.ClampMagnitude(input, 1f);

        IsRunning =
            canControl &&
            keyboard.leftShiftKey.isPressed &&
            input.y > 0.9f &&
            Mathf.Abs(input.x) < 0.1f;

        float speed = IsRunning
            ? runSpeed
            : walkSpeed;

        Vector3 moveDirection =
            transform.right * input.x +
            transform.forward * input.y;

        Vector3 targetVelocity =
            moveDirection * speed;

        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            acceleration * Time.deltaTime
        );

        if (controller.isGrounded &&
            verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity =
            horizontalVelocity +
            Vector3.up * verticalVelocity;

        controller.Move(
            finalVelocity * Time.deltaTime
        );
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
        if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
        spawnPlaced = true;
    }

    public void ResetMotion()
    {
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        IsRunning = false;
    }

    public void SetControlEnabled(bool enabled)
    {
        controlEnabled = enabled;
        if (enabled) LockCursor();
    }
}
