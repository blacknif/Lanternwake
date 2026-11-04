// Lanternwake - PlayerMovement
// Client-authoritative first-person movement (FishNet "Moving Your Player Around" pattern):
// only the owner reads input and moves; NetworkTransform (Client Authoritative) syncs it to everyone.
// Physics: gravity, jumping with coyote time and jump buffering, ground snapping, smooth acceleration, reduced air control.
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;          // Player/OwnerObjects/Camera

    [Header("Speed (m/s)")]
    [SerializeField] private float walkSpeed = 4.5f;
    [SerializeField] private float sprintSpeed = 7f;
    [SerializeField] private float acceleration = 20f;        // how fast you reach full speed
    [SerializeField] private float deceleration = 25f;        // how fast you stop
    [SerializeField, Range(0f, 1f)] private float airControl = 0.4f;

    [Header("Jumping and gravity")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float maxFallSpeed = -50f;
    [SerializeField] private float coyoteTime = 0.12f;        // can still jump just after walking off an edge
    [SerializeField] private float jumpBufferTime = 0.12f;    // a jump pressed just before landing still counts
    [SerializeField] private float groundStickForce = -2f;    // keeps you on slopes and steps

    [Header("Mouse look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float maxLookAngle = 85f;

    private CharacterController controller;
    private Vector3 horizontalVelocity;
    private float verticalVelocity, pitch, lastGroundedTime = -1f, lastJumpPressedTime = -1f;

    public bool IsGrounded { get; private set; }
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;   // for animations later

    private void Awake() => controller = GetComponent<CharacterController>();

    private void Update()
    {
        if (!base.IsOwner) return;                              // never move other players
        Keyboard kb = Keyboard.current; Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        HandleCursor(kb, mouse);
        if (Cursor.lockState == CursorLockMode.Locked) Look(mouse);
        Move(kb);
    }

    private void HandleCursor(Keyboard kb, Mouse mouse)
    {
        if (kb.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    private void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
        transform.Rotate(0f, delta.x, 0f);                      // turn the whole body left/right (synced)
        pitch = Mathf.Clamp(pitch - delta.y, -maxLookAngle, maxLookAngle);
        cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);   // tilt only your view up/down (local)
    }

    private void Move(Keyboard kb)
    {
        float dt = Time.deltaTime;
        bool locked = Cursor.lockState == CursorLockMode.Locked;

        // --- Input (WASD, Shift to sprint, Space to jump). Rebindable controls come with the settings menu.
        Vector2 input = Vector2.zero;
        if (locked)
        {
            input = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                                (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude > 1f) input.Normalize();
            if (kb.spaceKey.wasPressedThisFrame) lastJumpPressedTime = Time.time;
        }
        float targetSpeed = locked && kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;

        // --- Ground check
        IsGrounded = controller.isGrounded;
        if (IsGrounded) lastGroundedTime = Time.time;

        // --- Horizontal: accelerate toward the target, with less control in the air
        Vector3 target = (transform.right * input.x + transform.forward * input.y) * targetSpeed;
        float rate = input.sqrMagnitude > 0.01f ? acceleration : deceleration;
        if (!IsGrounded) rate *= airControl;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, rate * dt);

        // --- Vertical: gravity, jumping, sticking to the ground
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        bool wantsJump = Time.time - lastJumpPressedTime <= jumpBufferTime;
        if (canJump && wantsJump)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastJumpPressedTime = lastGroundedTime = -1f;      // use up the jump
        }
        else if (IsGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = groundStickForce;
        }
        verticalVelocity = Mathf.Max(verticalVelocity + gravity * dt, maxFallSpeed);

        CollisionFlags hit = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
        if ((hit & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;   // bonk your head, start falling
    }
}
