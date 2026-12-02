
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private Animator animator;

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

    public bool IsRunning { get; private set; }
    public bool IsGrounded => controller.isGrounded;

    private static readonly int MoveX =
        Animator.StringToHash("MoveX");

    private static readonly int MoveY =
        Animator.StringToHash("MoveY");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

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
        LockCursor();
    }

    private void Update()
    {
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
}
