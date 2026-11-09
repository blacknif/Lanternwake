// Lanternwake - PlayerMovement
// Client-authoritative first-person movement (FishNet "Moving Your Player Around" pattern):
// only the owner reads input and moves; NetworkTransform (Client Authoritative) syncs it to everyone.
// Physics: gravity, jumping with coyote time and jump buffering, ground snapping, smooth acceleration, reduced air control.
// Boats: standing on a BoatDeck makes you its child so it carries you (and everyone sees you on its deck); fall
// overboard and you're put back on deck after a couple of seconds (no swimming yet).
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

    [Header("Riding boats")]
    [Tooltip("Seconds in the water before you're put back on the boat's deck (no swimming yet).")]
    [SerializeField] private float overboardRespawnDelay = 2f;
    [Tooltip("How fast you sink while in the water, m/s.")]
    [SerializeField] private float sinkSpeed = 1f;

    [Header("Mouse look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float maxLookAngle = 85f;

    private CharacterController controller;
    private Vector3 horizontalVelocity;
    private float verticalVelocity, pitch, lastGroundedTime = -1f, lastJumpPressedTime = -1f;
    private Vector3 lastSafePosition;
    private float offDeckTime, inWaterTime;
    private bool inWater;
    private BoatDeck lastDeck;
    private Vector3 lastDeckPosition, deckVelocity;

    public bool IsGrounded { get; private set; }
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;   // for animations later

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        // Other bodies don't bump into your capsule. Without this the capsule acts like an immovable wall to the
        // boat's physics: a crewmate standing on deck could stop the boat dead, and players shoved each other.
        // You still walk on the deck and stop at walls (that's your own movement); you just pass through crewmates.
        controller.detectCollisions = false;
    }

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
        if (!MovementLocked && controller.enabled)
        {
            Move(kb);
            UpdateBoatRiding(Mathf.Min(Time.deltaTime, maxStepTime));
        }
    }

    // Something else is moving you (standing at the helm): no walking, gravity or jumping, but you can still look around.
    public bool MovementLocked { get; private set; }

    public void SetMovementLocked(bool locked)
    {
        MovementLocked = locked;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        controller.enabled = !locked;
        if (!locked)
        {
            // The boat may have been rolling: stand back up straight, keeping the way you face.
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            if (transform.parent == null) lastSafePosition = transform.position;
        }
    }

    // The CharacterController is only off while something else places you (the helm). A CharacterController has its
    // own physics body, so riding as the boat's child doesn't add your capsule to the boat's weight or balance.
    private void LateUpdate()
    {
        bool wantController = !MovementLocked;
        if (controller.enabled != wantController) controller.enabled = wantController;

        // Stay upright on a rolling deck: turn with the boat, but don't tilt with it (kinder to everyone's stomach).
        if (base.IsOwner && transform.parent != null)
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
    }

    // ============ Riding boats (owner only) ============

    // The boat carries you by moving your Transform (you're its child), but the CharacterController keeps its own
    // copy of where you are and would snap you back to it on the next Move: that's the sliding/jitter on deck.
    // Switching it off and on makes it pick up where you really are. On a guest's PC the boat is moved by
    // NetworkTransform, so also push the boat's colliders to where it's drawn (the host's boat is real physics).
    private void ReseatOnBoat()
    {
        if (!IsServerInitialized) Physics.SyncTransforms();
        controller.enabled = false;
        controller.enabled = true;
    }
    private BoatDeck CurrentDeck => transform.parent != null ? transform.parent.GetComponent<BoatDeck>() : null;

    // Which boat (if any) is under your feet, looking up to `extra` metres below them.
    private BoatDeck DeckBelow(float extra)
    {
        Vector3 centre = transform.TransformPoint(controller.center);
        float radius = controller.radius * 0.9f;
        float reach = controller.height * 0.5f - radius + extra;   // from the capsule centre to `extra` below the feet
        if (Physics.SphereCast(centre, radius, Vector3.down, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<BoatDeck>();
        return null;
    }

    private void UpdateBoatRiding(float dt)
    {
        BoatDeck riding = CurrentDeck;

        // Remember how the boat is moving, so going over the side keeps its speed.
        if (riding != null && dt > 0f)
        {
            deckVelocity = (riding.transform.position - lastDeckPosition) / dt;
            lastDeckPosition = riding.transform.position;
        }

        // Board when you land on a boat; stay aboard while you're above it (jumping keeps you moving with it).
        BoatDeck below = DeckBelow(IsGrounded ? 0.3f : 4f);
        if (below != null)
        {
            offDeckTime = 0f;
            if (below != riding && IsGrounded) Board(below);
        }
        else if (riding != null)
        {
            offDeckTime += dt;
            if (IsGrounded || offDeckTime > 0.3f) LeaveBoat();   // standing on something else, or off the side
        }

        // Overboard: sink slowly, then get put back on deck. Swimming comes later.
        Ocean ocean = Ocean.Instance;
        inWater = ocean != null && transform.position.y < ocean.GetHeight(transform.position) - 0.6f;
        inWaterTime = inWater ? inWaterTime + dt : 0f;
        if (inWaterTime > overboardRespawnDelay) PutBackOnDeck();
    }

    private void Board(BoatDeck deck)
    {
        NetworkObject.SetParent(deck.ParentTarget);   // world position stays; NetworkTransform syncs the parent
        lastDeck = deck;
        lastDeckPosition = deck.transform.position;
        deckVelocity = Vector3.zero;
    }

    private void LeaveBoat()
    {
        NetworkObject.UnsetParent();
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        horizontalVelocity += Vector3.ProjectOnPlane(deckVelocity, Vector3.up);   // keep the boat's speed as you go over
        deckVelocity = Vector3.zero;
    }

    private void PutBackOnDeck()
    {
        inWaterTime = 0f;
        BoatDeck deck = lastDeck != null ? lastDeck : BoatDeck.Nearest(transform.position);
        if (deck == null) { Teleport(lastSafePosition + Vector3.up * 0.5f); return; }
        if (CurrentDeck != deck) Board(deck);
        Teleport(deck.RespawnPosition);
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

        // --- Riding a boat: start this step from where the boat carried you (see ReseatOnBoat).
        if (transform.parent != null) ReseatOnBoat();

        // --- Ground check (from last step's collision flags, which survive the re-seat)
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
        if (inWater) verticalVelocity = Mathf.Max(verticalVelocity, -sinkSpeed);   // water slows your fall

        CollisionFlags hit = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
        IsGrounded = (hit & CollisionFlags.Below) != 0;
        if ((hit & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;   // bonk your head, start falling

        // Safety net: remember where we last stood on solid ground (a spot on a moving boat is useless later),
        // and return there, or to the boat, if we ever fall out of the world.
        if (IsGrounded && transform.parent == null) lastSafePosition = transform.position;
        if (transform.position.y < fallResetHeight)
        {
            Debug.LogWarning($"Lanternwake: fell out of the world at {transform.position}, putting you back");
            if (lastDeck != null) PutBackOnDeck();
            else Teleport(lastSafePosition + Vector3.up * 0.5f);
        }
    }
}