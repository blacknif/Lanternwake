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

    [Header("Fall safety")]
    [SerializeField] private float fallResetHeight = -20f;    // fell out of the world? put the player back on solid ground
    [SerializeField] private float maxStepTime = 0.05f;       // cap one frame's movement after a loading hitch

    [Header("Mouse look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float maxLookAngle = 85f;

    private CharacterController controller;
    private Vector3 horizontalVelocity;
    private float verticalVelocity, pitch, lastGroundedTime = -1f, lastJumpPressedTime = -1f;
    private Vector3 lastSafePosition;

    public bool IsGrounded { get; private set; }
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;   // for animations later

    private void Awake() => controller = GetComponent<CharacterController>();

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (base.IsOwner) lastSafePosition = transform.position;   // the spawner already placed us on the ground
    }

    // Moving a CharacterController directly needs it switched off for a moment, or it snaps back.
    private void Teleport(Vector3 position)
    {
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
    }

    private void Update()
    {
        if (!base.IsOwner) return;                              // never move other players
        Keyboard kb = Keyboard.current; Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        HandleCursor(kb, mouse);
        if (!uiMode) Look(mouse);
        Move(kb);
    }

    // Esc toggles between "playing" (cursor locked, look around) and "UI mode" (cursor free, click the HUD).
    // We keep our OWN mode flag instead of reading Cursor.lockState, because the Unity Editor unlocks the cursor
    // by itself when Esc is pressed — reading lockState there made our toggle immediately lock it again.
    // Clicking does NOT re-lock the cursor, otherwise the lock would steal the click from HUD buttons.
    private bool uiMode;
    public bool InUIMode => uiMode;

    private void HandleCursor(Keyboard kb, Mouse mouse)
    {
        if (kb.escapeKey.wasPressedThisFrame) uiMode = !uiMode;

        CursorLockMode wanted = uiMode ? CursorLockMode.None : CursorLockMode.Locked;
        if (Cursor.lockState != wanted) Cursor.lockState = wanted;
        if (Cursor.visible != uiMode) Cursor.visible = uiMode;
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
        float dt = Mathf.Min(Time.deltaTime, maxStepTime);
        bool locked = !uiMode;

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

        // Safety net: remember where we last stood, and return there if we ever fall out of the world.
        if (controller.isGrounded) lastSafePosition = transform.position;
        if (transform.position.y < fallResetHeight)
        {
            Debug.LogWarning($"Lanternwake: fell out of the world at {transform.position}, returning to {lastSafePosition}");
            Teleport(lastSafePosition + Vector3.up * 0.5f);
        }
    }
}