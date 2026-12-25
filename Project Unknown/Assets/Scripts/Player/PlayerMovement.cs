// Lanternwake - PlayerMovement
// Client-authoritative first-person movement (FishNet "Moving Your Player Around" pattern):
// only the owner reads input and moves; NetworkTransform (Client Authoritative) syncs it to everyone.
// Physics: gravity, jumping with coyote time and jump buffering, ground snapping, smooth acceleration, reduced air control.
// Boats: standing on a BoatDeck makes you its child so it carries you (and everyone sees you on its deck).
// Water: deeper than chest height you swim. You ride the waves at the surface; Ctrl/C dives, Space swims up (and leaps out
// of the water once you are at the top), W follows
// your view underwater, and letting go floats you back up (breath and drowning: PlayerHealth). Climb a boat's ladder
// with E to get back aboard (no shortcut back: Chu, 30 Nov). Downed: you can only look around.
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;          // Player/OwnerObjects/Camera

    [Header("Speed (m/s)")]
    [SerializeField] private float walkSpeed = 3.5f;     // a jog for the 1.6 m Keeper (was 4.5: legs couldn't keep up)
    [SerializeField] private float sprintSpeed = 5.5f;   // Shift (was 7)
    [SerializeField] private float acceleration = 20f;        // how fast you reach full speed
    [SerializeField] private float deceleration = 25f;        // how fast you stop
    [SerializeField, Range(0f, 1f)] private float airControl = 0.4f;
    [Tooltip("Carrying something heavy (a crate): walk at this share of Walk Speed, with no sprinting or jumping.")]
    [SerializeField, Range(0.2f, 1f)] private float heavyCarrySpeed = 0.6f;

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

    [Header("Swimming")]
    [Tooltip("Your feet must be this far under the surface before you swim instead of wading (m). 1.15 = chest-deep on the 1.6 m Keeper.")]
    [SerializeField] private float swimDepth = 1.15f;
    [Tooltip("Where your feet float at rest, below the wave height (m). 1.05 keeps the Keeper's eyes (1.40 m) 0.35 m above the water.")]
    [SerializeField] private float floatDepth = 1.05f;
    [Tooltip("How tightly you ride the waves at the surface. Higher = your head stays above even fast waves.")]
    [SerializeField] private float surfaceFollow = 10f;
    [SerializeField] private float swimSpeed = 3f;
    [SerializeField] private float swimSprintSpeed = 4.5f;
    [Tooltip("How quickly you reach swimming speed and slow down again, m/s².")]
    [SerializeField] private float swimAcceleration = 6f;
    [Tooltip("Underwater with nothing pressed, you float back up this fast (m/s).")]
    [SerializeField] private float floatUpSpeed = 1.2f;
    [Tooltip("Jump at the surface to leap out of the water: this high (m) above where you float. 1.3 lifts your feet about 0.25 m clear: enough for a low rock or dock, not for a boat's side.")]
    [SerializeField] private float waterLeapHeight = 1.3f;
    [Tooltip("Deepest you can dive, metres below the surface.")]
    [SerializeField] private float maxDiveDepth = 9f;

    [Header("Getting back aboard")]
    [Tooltip("How fast you climb a boat's ladder, m/s.")]
    [SerializeField] private float climbSpeed = 1.6f;

    [Header("Mouse look")]
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float maxLookAngle = 85f;

    private CharacterController controller;
    private PlayerInventory inventory;   // carrying something heavy slows you down
    private Vector3 horizontalVelocity;
    private float verticalVelocity, pitch, lastGroundedTime = -1f, lastJumpPressedTime = -1f;
    private Vector3 lastSafePosition;
    private float offDeckTime, underwaterTime;
    private bool surfacing;
    private bool leaping;       // on the way up out of the water: don't start swimming again until you fall back
    private BoatDeck lastDeck;
    private Vector3 lastDeckPosition, deckVelocity;
    private Vector3[] climbPath;   // boat-local waypoints while climbing a ladder
    private int climbIndex;
    private BoatDeck climbDeck;
    private BoatLadder climbLadder;
    private const float ClimbTurnSpeed = 540f;   // deg/s: how fast you turn to face the ladder

    public bool IsGrounded { get; private set; }
    public bool IsSwimming { get; private set; }
    public bool IsClimbing => climbPath != null;
    public bool IsOnLadder => climbPath != null && climbIndex <= 1;   // hands on the rungs (not stepping over the rail)
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;   // read by KeeperAnimator
    /// <summary>Fires on your own PC the moment a jump starts (KeeperAnimator turns it into the Jump animation).</summary>
    public event System.Action Jumped;
    /// <summary>Your up/down look in degrees (positive = looking down). KeeperAnimator shares it so others see where you look.</summary>
    public float LookPitch => pitch;

    // A gun's kick (PlayerWeapons): your view tips up for a moment and settles back by itself, so where you were
    // aiming stays where it was (it only shows on the camera, never in pitch).
    private float kick;
    /// <summary>Owner: kick the view up by this many degrees (a gunshot).</summary>
    public void Kick(float degrees) => kick = Mathf.Min(kick + degrees, 8f);

    /// <summary>Owner (PlayerWeapons): share of walking speed while guarding with a cutlass (1 = not slowed). No
    /// sprinting while it's below 1.</summary>
    public float GuardSlow { get; set; } = 1f;

    private void Awake()
    {
        if (GetComponent<PlayerFootsteps>() == null) gameObject.AddComponent<PlayerFootsteps>();   // steps, strokes, splashes
        controller = GetComponent<CharacterController>();
        inventory = GetComponent<PlayerInventory>();
        // Other bodies don't bump into your capsule. Without this the capsule acts like an immovable wall to the
        // boat's physics: a crewmate standing on deck could stop the boat dead, and players shoved each other.
        // You still walk on the deck and stop at walls (that's your own movement); you just pass through crewmates.
        controller.detectCollisions = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (base.IsOwner) lastSafePosition = transform.position;   // the spawner already placed us on the ground
        InstancedField.Walkers.Add(transform);                     // Mistwood's grass parts round every player, on every PC
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        InstancedField.Walkers.Remove(transform);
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
        float dt = Mathf.Min(Time.deltaTime, maxStepTime);

        HandleCursor(kb, mouse);
        if (!uiMode) Look(mouse);
        if (IsClimbing)
        {
            Climb(dt);
        }
        else if (!MovementLocked && controller.enabled)
        {
            Move(kb, dt);
            UpdateBoatRiding(dt);
        }
    }

    // Something else is moving you (standing at the helm): no walking, gravity or jumping, but you can still look around.
    public bool MovementLocked { get; private set; }
    [Tooltip("At the helm your body stays facing the wheel; your head turns at most this far left/right (degrees). 0 = straight ahead only.")]
    [SerializeField, Range(0f, 120f)] private float helmLookLimit = 0f;
    [Tooltip("At the helm you look ahead tilted down this much (degrees), so you see the wheel, your hands and the bow.")]
    [SerializeField, Range(-30f, 45f)] private float helmViewPitch = 12f;
    [Tooltip("How far you may still tilt your view up/down from that at the helm (degrees). 0 = fixed (Chu, 18 Nov).")]
    [SerializeField, Range(0f, 60f)] private float helmPitchRange = 0f;
    private float headYaw;          // head turn at the helm (only your view; the body doesn't move)
    private float helmPitchOffset;  // up/down tilt at the helm, within Helm Pitch Range
    private bool lockedAtHelm;      // locked for the helm (its fixed view), not just for reading the map
    private const float HelmViewEase = 120f;   // degrees per second: settling into the helm view
    [Tooltip("At the helm your view moves this far back behind your head (m), so the wheel and your hands fit on screen. " +
             "Your body stays at the wheel (crewmates see you holding it); your first-person arms move forward to match.")]
    [SerializeField, Range(0f, 0.8f)] private float helmCameraBack = 0.3f;
    private Vector3 cameraRest;
    private bool cameraRestSet;
    private float cameraBack;

    /// <summary>How far your view is pulled back behind your head right now (m, along your body's back).</summary>
    public float CameraPullBack => cameraBack;

    // Downed (PlayerHealth): no walking, jumping or diving; in the water you float up to the surface and stay there.
    [Tooltip("Downed on land, your view sinks to this height above your feet (m): where the lying Keeper's head is.")]
    [SerializeField, Range(0.1f, 1f)] private float downedEyeHeight = 0.3f;
    private float cameraDrop;

    /// <summary>Downed: waiting for a crewmate (PlayerHealth sets it on your own PC).</summary>
    public bool IsDowned { get; private set; }

    public void SetDowned(bool value)
    {
        if (IsDowned == value) return;
        if (!value) transform.Rotate(0f, headYaw, 0f);   // getting up: face the way you were looking
        headYaw = 0f;
        IsDowned = value;
        horizontalVelocity = Vector3.zero;
    }

    /// <summary>Your own PC: thrown by a big hit (Old Snapjaw). You fly off at `push` (m/s) and steer less until you
    /// land. Not while swimming, climbing or at the helm.</summary>
    public void Knock(Vector3 push)
    {
        if (!IsOwner || IsSwimming || IsClimbing || MovementLocked || IsDowned) return;
        horizontalVelocity = new Vector3(push.x, 0f, push.z);
        verticalVelocity = Mathf.Max(verticalVelocity, push.y);
        IsGrounded = false;          // in the air: air control, so the throw carries you
        lastGroundedTime = -1f;      // and no jumping out of it
    }

    // Looking straight at something up close (Tab at the helm: the radar screen; the map table). Eased in and out.
    private Transform focusTarget, lastFocus;
    private float focusDistance, focusBlend;
    private const float FocusSeconds = 0.35f;

    /// <summary>Your view is (partly) on a focus target: first-person hands step aside meanwhile.</summary>
    public bool ViewFocused => focusBlend > 0.01f;

    /// <summary>Move your view to look straight at target's face (a quad: it faces along its -Z) from distance m;
    /// null = back to your normal view.</summary>
    public void SetViewFocus(Transform target, float distance)
    {
        focusTarget = target;
        if (target != null) { lastFocus = target; focusDistance = distance; }
    }

    /// <summary>Stop (or start again) walking, gravity and jumping. atHelm: also the helm's fixed view (straight ahead,
    /// tilted down, pulled back); false (reading the map table) leaves your view where it was.</summary>
    public void SetMovementLocked(bool locked, bool atHelm = true)
    {
        // At the helm your body stays facing the wheel and only your head turns; letting go keeps the way you look.
        if (!locked && MovementLocked) transform.Rotate(0f, headYaw, 0f);
        headYaw = 0f;
        helmPitchOffset = 0f;
        lockedAtHelm = locked && atHelm;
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

    // The CharacterController is only off while something else places you (the helm, climbing a ladder).
    // A CharacterController has its own physics body, so riding as the boat's child doesn't change the boat's balance.
    private void LateUpdate()
    {
        bool wantController = !MovementLocked && !IsClimbing;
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
        // Not the Item layer: you walk through items, so one under your feet mustn't count as what you stand on.
        if (Physics.SphereCast(centre, radius, Vector3.down, out RaycastHit hit, reach, ~GameLayers.ItemMask, QueryTriggerInteraction.Ignore))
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
        BoatDeck below = IsSwimming ? null : DeckBelow(IsGrounded ? 0.3f : 4f);
        if (below != null)
        {
            offDeckTime = 0f;
            if (below != riding && IsGrounded) Board(below);
        }
        else if (riding != null)
        {
            offDeckTime += dt;
            if (IsGrounded || IsSwimming || offDeckTime > 0.3f) LeaveBoat();   // on something else, in the water, or off the side
        }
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

    private void PutBackOnDeck(BoatDeck deck)
    {
        if (deck == null) deck = lastDeck != null ? lastDeck : BoatDeck.Nearest(transform.position);
        if (deck == null) { Teleport(lastSafePosition + Vector3.up * 0.5f); return; }
        IsSwimming = false;
        underwaterTime = 0f;
        surfacing = false;
        if (CurrentDeck != deck) Board(deck);
        Teleport(deck.RespawnPosition);
    }

    /// <summary>Your own PC: if you're not aboard a boat, you're put back on the nearest one's deck (the crew washing
    /// up at the harbour after the boat filled with water). Anyone aboard rides along anyway.</summary>
    public void ReturnToDeck()
    {
        if (!IsOwner || MovementLocked || IsClimbing || CurrentDeck != null) return;
        PutBackOnDeck(BoatDeck.Nearest(transform.position));
    }

    /// <summary>Host → this player's own PC (WorldSave): stand where the save says. onBoat: spot and yaw are relative
    /// to the boat as this PC sees it, so you land on the deck even if the boat is still settling.</summary>
    [TargetRpc]
    public void PlaceTargetRpc(NetworkConnection conn, bool onBoat, Vector3 spot, float yaw)
    {
        if (IsClimbing || MovementLocked) return;
        BoatDeck deck = onBoat && BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        if (onBoat && (deck == null || deck.ParentTarget == null)) return;
        if (transform.parent != null) LeaveBoat();
        IsSwimming = false;
        underwaterTime = 0f;
        surfacing = false;
        Transform boat = deck != null ? deck.ParentTarget.transform : null;
        Vector3 at = boat != null ? boat.TransformPoint(spot) : spot;
        Teleport(at);
        transform.rotation = Quaternion.Euler(0f, boat != null ? boat.eulerAngles.y + yaw : yaw, 0f);
        if (deck != null) Board(deck);
        else lastSafePosition = at;
        LoadingScreen.PlayerReady();   // still loading? Then keep the screen up a little longer, until this place is in too
    }

    /// <summary>Your own PC, test tool only (DebugTeleport, F6): jump to a spot, stepping off any boat first.</summary>
    public void TeleportForTesting(Vector3 position)
    {
        if (!IsOwner || MovementLocked || IsClimbing) return;
        if (transform.parent != null) LeaveBoat();
        IsSwimming = false;
        underwaterTime = 0f;
        surfacing = false;
        Teleport(position);
        lastSafePosition = position;
    }

    // ============ Ladders (BoatLadder calls this on your own PC when you press E) ============

    public void StartClimb(BoatLadder ladder)
    {
        if (IsClimbing || MovementLocked || ladder == null || ladder.Deck == null) return;
        BoatDeck deck = ladder.Deck;
        if (CurrentDeck != deck) Board(deck);   // ride the boat while you climb, so the ladder can't sail off without you
        climbDeck = deck;
        climbLadder = ladder;
        climbPath = ladder.ClimbPathBoatLocal(transform.position);
        climbIndex = 0;
        IsSwimming = false;
        underwaterTime = 0f;
        surfacing = false;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        controller.enabled = false;            // we place you along the ladder ourselves
    }

    private void Climb(float dt)
    {
        // Your parent is the boat root (where BoatDeck lives), so localPosition is in the boat's space.
        if (climbDeck == null || transform.parent != climbDeck.transform) { EndClimb(); return; }
        Vector3 goal = climbPath[climbIndex];
        Vector3 before = transform.localPosition;
        transform.localPosition = Vector3.MoveTowards(before, goal, climbSpeed * dt);

        // Face the ladder: its +Z points into the boat, i.e. at the hull you're climbing. The rotation is synced,
        // so everyone sees you facing the rungs; your mouse still tilts your view up and down.
        if (climbLadder != null)
        {
            Vector3 facing = Vector3.ProjectOnPlane(climbLadder.transform.forward, Vector3.up);
            if (facing.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), ClimbTurnSpeed * dt);
        }

        // Stepping over the rail and down onto the deck: report that movement, so the legs walk instead of climbing.
        horizontalVelocity = IsOnLadder ? Vector3.zero
            : Vector3.ProjectOnPlane(transform.parent.TransformVector(transform.localPosition - before) / Mathf.Max(dt, 0.0001f), Vector3.up);

        if ((transform.localPosition - goal).sqrMagnitude < 0.0001f && ++climbIndex >= climbPath.Length) EndClimb();
    }

    private void EndClimb()
    {
        climbPath = null;
        climbDeck = null;
        climbLadder = null;
        horizontalVelocity = Vector3.zero;
        controller.enabled = !MovementLocked;
        lastGroundedTime = Time.time;
    }

    // Esc toggles between "playing" (cursor locked, look around) and "UI mode" (cursor free, click the HUD).
    // We keep our OWN mode flag instead of reading Cursor.lockState, because the Unity Editor unlocks the cursor
    // by itself when Esc is pressed — reading lockState there made our toggle immediately lock it again.
    // Clicking does NOT re-lock the cursor, otherwise the lock would steal the click from HUD buttons.
    private bool uiMode;
    public bool InUIMode => uiMode;
    /// <summary>Leave (or enter) UI mode from a menu button, e.g. the pause menu's RESUME.</summary>
    public void SetUIMode(bool on) => uiMode = on;

    private void HandleCursor(Keyboard kb, Mouse mouse)
    {
        // (Esc while Settings → KEYS waits for a key only cancels that, it doesn't close the pause menu.)
        if (kb.escapeKey.wasPressedThisFrame && !SettingsPanel.CapturingKey) uiMode = !uiMode;

        CursorLockMode wanted = uiMode ? CursorLockMode.None : CursorLockMode.Locked;
        if (Cursor.lockState != wanted) Cursor.lockState = wanted;
        if (Cursor.visible != uiMode) Cursor.visible = uiMode;
    }

    private void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue() * (lookSensitivity * GameSettings.MouseSensitivity);   // × the player's own setting
        if (GameSettings.InvertY) delta.y = -delta.y;
        if (MovementLocked && !lockedAtHelm)
        {
            // Reading the map table: your view is on the map, the mouse does nothing, and you look where you were after.
        }
        else if (MovementLocked)
        {
            // At the helm: the view settles straight ahead at Helm View Pitch; the mouse only moves it within the limits.
            headYaw = Mathf.Clamp(headYaw + delta.x, -helmLookLimit, helmLookLimit);
            helmPitchOffset = Mathf.Clamp(helmPitchOffset - delta.y, -helmPitchRange, helmPitchRange);
            pitch = Mathf.MoveTowards(pitch, helmViewPitch + helmPitchOffset, HelmViewEase * Time.deltaTime);
        }
        else if (IsDowned)
        {
            // Downed: look around freely, but only your view turns; your body stays lying the way it fell.
            headYaw = Mathf.DeltaAngle(0f, headYaw + delta.x);
            pitch = Mathf.Clamp(pitch - delta.y, -maxLookAngle, maxLookAngle);
        }
        else
        {
            if (!IsClimbing) transform.Rotate(0f, delta.x, 0f);     // turn the whole body left/right (synced); on a ladder you face the ladder
            pitch = Mathf.Clamp(pitch - delta.y, -maxLookAngle, maxLookAngle);
        }
        kick *= Mathf.Exp(-14f * Time.deltaTime);   // mostly gone in a quarter of a second
        cameraPivot.localEulerAngles = new Vector3(pitch - kick, headYaw, 0f);   // tilt (and at the helm turn) only your view

        // At the helm: ease the view back behind your head (1 m/s), and forward again when you let go.
        // Downed on land: down near the ground where your head lies (in the water you float with your eyes out already).
        if (!cameraRestSet) { cameraRest = cameraPivot.localPosition; cameraRestSet = true; }
        cameraBack = Mathf.MoveTowards(cameraBack, lockedAtHelm ? helmCameraBack : 0f, Time.deltaTime);
        float drop = IsDowned && !IsSwimming ? Mathf.Max(0f, cameraRest.y - downedEyeHeight) : 0f;
        cameraDrop = Mathf.MoveTowards(cameraDrop, drop, 2.5f * Time.deltaTime);
        cameraPivot.localPosition = cameraRest + Vector3.back * cameraBack + Vector3.down * cameraDrop;

        // Looking at the radar (or anything else): ease from the normal view to straight in front of its face.
        focusBlend = Mathf.MoveTowards(focusBlend, focusTarget != null ? 1f : 0f, Time.deltaTime / FocusSeconds);
        if (focusBlend > 0f && lastFocus != null)
        {
            Vector3 face = -lastFocus.forward;   // a quad's visible side looks along its -Z
            Vector3 at = lastFocus.position + face * focusDistance;
            Quaternion look = Quaternion.LookRotation(-face, lastFocus.up);
            float e = focusBlend * focusBlend * (3f - 2f * focusBlend);
            cameraPivot.SetPositionAndRotation(Vector3.Lerp(cameraPivot.position, at, e), Quaternion.Slerp(cameraPivot.rotation, look, e));
        }
    }

    private void Move(Keyboard kb, float dt)
    {
        bool locked = !uiMode && !IsDowned;   // your keys move you (not in a menu, not while downed)

        // --- Input (WASD, Shift to sprint, Space to jump / swim up, Ctrl or C to swim down).
        Vector2 input = Vector2.zero;
        if (locked)
        {
            input = new Vector2((Keybinds.Held(Bind.Right) ? 1 : 0) - (Keybinds.Held(Bind.Left) ? 1 : 0),
                                (Keybinds.Held(Bind.Forward) ? 1 : 0) - (Keybinds.Held(Bind.Back) ? 1 : 0));
            if (input.sqrMagnitude > 1f) input.Normalize();
            if (Keybinds.Pressed(Bind.Jump)) lastJumpPressedTime = Time.time;
        }
        bool sprint = locked && Keybinds.Held(Bind.Sprint);

        // --- Riding a boat: start this step from where the boat carried you (see ReseatOnBoat).
        if (transform.parent != null) ReseatOnBoat();

        // --- Deep water? Swim instead of walking. (Never while standing on a boat's deck.)
        Ocean ocean = Ocean.Instance;
        float water = ocean != null ? ocean.GetHeight(transform.position) : float.NegativeInfinity;
        float feetDepth = water - transform.position.y;
        if (verticalVelocity <= 0f) leaping = false;
        if (!IsSwimming && !leaping && transform.parent == null && feetDepth > swimDepth) StartSwimming();
        else if (IsSwimming && (transform.parent != null || feetDepth < swimDepth - 0.35f)) IsSwimming = false;
        if (IsSwimming)
        {
            Swim(kb, input, sprint, locked, water, dt);
            return;
        }

        // --- Ground check (from last step's collision flags, which survive the re-seat)
        if (IsGrounded) lastGroundedTime = Time.time;

        // --- Horizontal: accelerate toward the target, with less control in the air
        bool heavy = inventory != null && inventory.CarryingHeavy;
        float targetSpeed = heavy ? walkSpeed * heavyCarrySpeed : sprint && GuardSlow >= 1f ? sprintSpeed : walkSpeed * GuardSlow;
        Vector3 target = (transform.right * input.x + transform.forward * input.y) * targetSpeed;
        float rate = input.sqrMagnitude > 0.01f ? acceleration : deceleration;
        if (!IsGrounded) rate *= airControl;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, rate * dt);

        // --- Vertical: gravity, jumping, sticking to the ground
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        bool wantsJump = !heavy && Time.time - lastJumpPressedTime <= jumpBufferTime;   // no jumping with a crate
        if (canJump && wantsJump)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastJumpPressedTime = lastGroundedTime = -1f;      // use up the jump
            Jumped?.Invoke();
        }
        else if (IsGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = groundStickForce;
        }
        verticalVelocity = Mathf.Max(verticalVelocity + gravity * dt, maxFallSpeed);

        CollisionFlags hit = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
        IsGrounded = (hit & CollisionFlags.Below) != 0;
        if ((hit & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;   // bonk your head, start falling

        // Safety net: remember where we last stood on solid ground (a spot on a moving boat is useless later),
        // and return there, or to the boat, if we ever fall out of the world.
        if (IsGrounded && transform.parent == null) lastSafePosition = transform.position;
        if (transform.position.y < fallResetHeight)
        {
            Debug.LogWarning($"Lanternwake: fell out of the world at {transform.position}, putting you back");
            if (lastDeck != null) PutBackOnDeck(lastDeck);
            else Teleport(lastSafePosition + Vector3.up * 0.5f);
        }
    }

    // ============ Swimming ============

    private void StartSwimming()
    {
        IsSwimming = true;
        underwaterTime = 0f;
        surfacing = false;
        verticalVelocity = Mathf.Max(verticalVelocity * 0.35f, -3f);   // the water catches you instead of letting you plunge
    }

    private void Swim(Keyboard kb, Vector2 input, bool sprint, bool controls, float water, float dt)
    {
        float restY = water - floatDepth;                         // where your feet sit when floating
        float feetDepth = water - transform.position.y;
        bool up = controls && Keybinds.Held(Bind.Jump);
        bool down = controls && Keybinds.Held(Bind.SwimDown);
        float speed = sprint ? swimSprintSpeed : swimSpeed;
        if (inventory != null && inventory.CarryingHeavy)
        {
            down = false;                          // hanging on to a crate: it floats, so you stay at the surface
            speed = swimSpeed * heavyCarrySpeed;   // and you swim slowly
        }

        // Breath and drowning are PlayerHealth's (week 6). Downed, you float up to the surface so a crewmate can reach you.
        bool headUnder = water > transform.position.y + 1.65f;
        underwaterTime = headUnder ? underwaterTime + dt : 0f;
        if (IsDowned && headUnder) surfacing = true;
        if (!headUnder) surfacing = false;
        if (surfacing) down = false;

        // Floating on top (or just under it) and not diving: ride the waves.
        bool onSurface = !down && transform.position.y >= restY - 0.35f;

        // At the top, a fresh press of Jump leaps out of the water. (Holding it to swim up doesn't, so you never bounce by accident.)
        bool heavy = inventory != null && inventory.CarryingHeavy;
        if (onSurface && controls && !heavy && !surfacing && Time.time - lastJumpPressedTime <= jumpBufferTime)
        {
            IsSwimming = false;
            leaping = true;
            underwaterTime = 0f;
            verticalVelocity = Mathf.Sqrt(waterLeapHeight * -2f * gravity);
            lastJumpPressedTime = lastGroundedTime = -1f;      // use up the jump
            Jumped?.Invoke();
            return;     // Move() takes it from here, as for any jump
        }

        // WASD: always level on the surface (looking around never dives you by accident); underwater, W follows your view.
        Vector3 forward = onSurface ? transform.forward : cameraPivot.forward;
        Vector3 wish = Vector3.ClampMagnitude(transform.right * input.x + forward * input.y, 1f) * speed;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, new Vector3(wish.x, 0f, wish.z), swimAcceleration * dt);

        float vy;
        if (onSurface)
        {
            // Follow the wave height closely, worked out fresh from your position every frame, so a fast wave can't
            // leave you behind under the water (that was the old "always underwater" bug).
            vy = Mathf.Clamp((restY - transform.position.y) * surfaceFollow, -6f, 6f);
        }
        else
        {
            // Underwater: Space swims up, Ctrl/C swims down, W goes where you look; with nothing pressed you float up.
            float target;
            if (up || surfacing) target = speed;
            else if (down) target = -speed;
            else if (wish.y < -0.2f * speed) target = wish.y;            // swimming down on purpose (looking down + W)
            else target = Mathf.Max(wish.y, floatUpSpeed);
            if (feetDepth > maxDiveDepth) target = Mathf.Max(target, 0f);  // deep enough
            vy = Mathf.MoveTowards(verticalVelocity, target, swimAcceleration * 2f * dt);
            if (dt > 0f && transform.position.y + vy * dt > restY) vy = (restY - transform.position.y) / dt;   // stop at the top
        }
        verticalVelocity = vy;

        CollisionFlags hit = controller.Move((horizontalVelocity + Vector3.up * vy) * dt);
        IsGrounded = (hit & CollisionFlags.Below) != 0;   // touching the sea floor or a rock
    }
}
