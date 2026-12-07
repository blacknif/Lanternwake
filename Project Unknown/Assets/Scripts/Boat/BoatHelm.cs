// Lanternwake - BoatHelm
// The ship's wheel. One player at a time takes the helm (E), rides the boat standing behind the wheel, and steers:
// Hold W to go, S to brake/reverse, A/D to turn, E lets go. The host decides who is steering; everyone sees it.
// The wheel turns with A/D on every PC (the helmsman's held key is synced, nothing else). The helmsman's fists hold
// two of its spoke handles, and go hand over hand: when the wheel carries a hand too far round, it lets go, lifts off
// and takes the next handle. FirstPersonHands (your own view) and KeeperHold (how crewmates see you) ask GetGrip
// where each fist is; every PC works it out from the same wheel angle, so they agree.
// Unstuck: the helmsman holds R (Reload) for 3 s and the host lifts the boat back to the last spot where it was sailing
// freely in open water (noted every 2 s), or else the nearest open water: upright, stopped, with everyone aboard (they
// ride as its children). Once per 20 s. Works for anything: aground, wedged on a rock, flipped.
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

public class BoatHelm : NetworkBehaviour, IInteractable
{
    [Tooltip("The BoatEngine on the Boat root. Found automatically if left empty.")]
    [SerializeField] private BoatEngine engine;
    [Tooltip("Where the helmsman's feet go, in the BOAT's local space (behind the wheel, facing the bow).")]
    [SerializeField] private Vector3 standLocalPosition = new Vector3(0.7f, 0.59f, -5.63f); // behind the wheel, starboard side of the wheelhouse
    [Tooltip("With a wheel: stand this far behind its middle (m), level with it; Stand Local Position then only gives the " +
             "deck height. Measured 18 Nov: at 0.57 m the Keeper's 0.56 m arms were fully stretched and the hands stopped " +
             "short of the handles; 0.38 m leaves the elbows bent, like a real helmsman.")]
    [SerializeField, Range(0.2f, 0.8f)] private float standBehindWheel = 0.38f;
    [Tooltip("The host refuses 'take the helm' from further away than this (metres). Generous, to allow for lag.")]
    [SerializeField, Min(1f)] private float maxTakeDistance = 4f;

    [Header("Wheel")]
    [Tooltip("The wheel model (HelmPost/SteeringWheel): spins with A/D, and the helmsman's hands hold its rim. If empty, the " +
             "first child with \"Wheel\" in its name is used.")]
    [SerializeField] private Transform wheel;
    [Tooltip("The wheel's spoke handles: how many, evenly spaced from the top (measured on the model: 8, one every 45°).")]
    [SerializeField, Min(2)] private int handleCount = 8;
    [Tooltip("Where a fist holds a handle, from the wheel's middle (m). Measured: the handles run 0.355–0.40 m out.")]
    [SerializeField] private float handleRadius = 0.375f;
    [Tooltip("Fists this far in front of the wheel's middle plane, towards you (m). The handles stick out ~3 cm on one face.")]
    [SerializeField] private float handleDepth = 0f;
    [Tooltip("Each hand's favourite spot: degrees each side of the top (45 = the handles at half past 10 and half past 1).")]
    [SerializeField, Range(10f, 90f)] private float handAngle = 45f;
    [Tooltip("How far the wheel may carry a hand from its favourite spot before it lets go and takes another handle (degrees).")]
    [SerializeField, Range(20f, 150f)] private float handReach = 70f;
    [Tooltip("Seconds a hand takes to move to the next handle.")]
    [SerializeField, Min(0.05f)] private float regripSeconds = 0.25f;
    [Tooltip("Radius of a spoke handle (m), for the fingers to wrap round. Measured 24 Nov on the model: 4.8 cm thick.")]
    [SerializeField, Min(0.005f)] private float handleBarRadius = 0.024f;
    [Tooltip("How far the wheel turns with A or D held (degrees).")]
    [SerializeField] private float maxWheelTurn = 100f;
    [Tooltip("How fast the wheel turns (degrees per second).")]
    [SerializeField] private float wheelTurnSpeed = 240f;

    // The player object of whoever is steering, or null. Only the host changes it.
    private readonly SyncVar<NetworkObject> helmsman = new SyncVar<NetworkObject>();
    // The helmsman's A/D (-1 left, 0, 1 right), so every PC's wheel turns the same way. Only the host changes it.
    private readonly SyncVar<sbyte> steerHeld = new SyncVar<sbyte>();

    private static readonly List<BoatHelm> all = new List<BoatHelm>();
    private Quaternion wheelRest;   // the wheel's turn on its post with no steering
    private Vector3 axleLocal = Vector3.forward, centreLocal;   // its spin axis and middle, in its own space (from the model)
    private float wheelAngle;       // degrees, + = clockwise as the helmsman sees it

    // Which handle each hand holds (0 = right, 1 = left), and the move to it if it's changing handles right now.
    private struct HandOnWheel { public int handle, fromHandle; public float since; public bool moving; }
    private readonly HandOnWheel[] hands = new HandOnWheel[2];
    private bool handsPlaced;

    // Tab at the helm: look at the boat's radar up close; the scroll wheel then changes its range.
    private RadarScreen radar;
    private bool radarView;
    private const float RadarViewDistance = 0.38f;   // the 0.34 m screen then fills about three quarters of your view

    [Header("Unstuck (hold R at the helm)")]
    [Tooltip("Seconds the helmsman holds R before the boat is lifted free.")]
    [SerializeField, Min(0.5f)] private float unstuckHoldSeconds = 3f;
    [Tooltip("Seconds between two unstucks.")]
    [SerializeField, Min(0f)] private float unstuckCooldown = 20f;

    // Host: where the boat was sailing freely lately (position, heading, when), newest last.
    private readonly List<(Vector3 at, float yaw, float time)> freeSpots = new List<(Vector3, float, float)>();
    private float nextFreeSpotCheck, lastUnstuckServer = -100f;
    private float unstuckHeldSince = -1f, lastUnstuckLocal = -100f;
    private const float ClearRadius = 10f;   // the 14 m boat needs this much open water round its middle
    private const float MinDepth = 3f;       // and this much water under it
    private const int OpenWaterMask = ~(1 << 2);   // not the Ignore Raycast layer (as DebugTeleport)

    /// <summary>This PC's helmsman can unstuck the boat now (the control hint shows).</summary>
    public static bool UnstuckReady { get; private set; }
    /// <summary>0..1 while R is held at the helm (the control hint's bar), else 0.</summary>
    public static float UnstuckProgress { get; private set; }

    // --- Local (this PC) steering state ---
    private bool steeringLocally;
    private int steeringStartFrame;
    private sbyte lastThrottle, lastSteer;

    private void Awake()
    {
        if (engine == null) engine = GetComponentInParent<BoatEngine>();
        if (wheel == null) wheel = FindChild(transform, "Wheel");
        if (wheel != null) { wheelRest = wheel.localRotation; ReadWheelShape(); }
        else Debug.LogWarning("[BoatHelm] No wheel found under " + name + ": it won't turn and hands won't hold it. Set Wheel on BoatHelm.", this);
        helmsman.OnChange += OnHelmsmanChanged;
    }

    private void OnDestroy() => helmsman.OnChange -= OnHelmsmanChanged;
    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    /// <summary>The helm this player is steering, or null. Same answer on every PC (the helmsman is synced).</summary>
    public static BoatHelm SteeredBy(NetworkObject player)
    {
        if (player == null) return null;
        foreach (BoatHelm helm in all)
            if (helm != null && helm.helmsman.Value == player) return helm;
        return null;
    }

    public static bool IsSteering(NetworkObject player) => SteeredBy(player) != null;

    /// <summary>Where one of the helmsman's fists is (world): round a spoke handle, turning with the wheel, or on its
    /// way to the next one. The fist's frame as ArmRig wants it: Y = along the handle (thumb towards its tip), Z = into
    /// the wheel. closed = how shut the fingers are (1 = gripping; they open while the hand moves). False = no wheel.</summary>
    public bool GetGrip(bool rightHand, out Vector3 position, out Quaternion rotation, out float closed)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        closed = 1f;
        if (wheel == null || !WheelFrame(out Vector3 centre, out Vector3 axle, out Vector3 up, out Vector3 right, out _)) return false;
        HandOnWheel hand = hands[rightHand ? 0 : 1];
        float angle = HandleAngle(hand.handle), lift = 0f;
        if (hand.moving)
        {
            // Let go, lift a little towards you, swing round to the next handle, grab it.
            float s = Mathf.Clamp01((Time.time - hand.since) / regripSeconds), e = s * s * (3f - 2f * s);
            float from = HandleAngle(hand.fromHandle);
            angle = from + Mathf.DeltaAngle(from, angle) * e;
            lift = 0.08f * Mathf.Sin(s * Mathf.PI);
            closed = 1f - 0.7f * Mathf.Sin(s * Mathf.PI);
        }
        float t = angle * Mathf.Deg2Rad;   // clockwise from the top, as the helmsman sees it
        Vector3 outward = Mathf.Sin(t) * right + Mathf.Cos(t) * up;
        position = centre + outward * handleRadius + axle * (handleDepth + lift);
        rotation = Quaternion.LookRotation(-axle, outward);
        return true;
    }

    public bool GetGrip(bool rightHand, out Vector3 position, out Quaternion rotation) => GetGrip(rightHand, out position, out rotation, out _);

    // Where handle k is right now (degrees clockwise from the top, -180..180): the handles turn with the wheel.
    private float HandleAngle(int k) => Mathf.DeltaAngle(0f, k * 360f / handleCount + wheelAngle);

    // The handle nearest a spot on the wheel, skipping one (the other hand's).
    private int NearestHandle(float angle, int skip)
    {
        int best = 0;
        float bestGap = float.MaxValue;
        for (int k = 0; k < handleCount; k++)
        {
            if (k == skip) continue;
            float gap = Mathf.Abs(Mathf.DeltaAngle(HandleAngle(k), angle));
            if (gap < bestGap) { bestGap = gap; best = k; }
        }
        return best;
    }

    // Every PC, every frame: hand over hand. A hand carried too far from its favourite spot takes the handle nearest
    // that spot (never the other hand's).
    private void UpdateHands()
    {
        for (int h = 0; h < 2; h++)
        {
            float favourite = h == 0 ? handAngle : -handAngle;
            HandOnWheel hand = hands[h];
            if (!handsPlaced)
                hand = new HandOnWheel { handle = NearestHandle(favourite, h == 0 ? -1 : hands[0].handle) };
            else if (hand.moving && Time.time - hand.since >= regripSeconds)
                hand.moving = false;
            else if (!hand.moving && Mathf.Abs(Mathf.DeltaAngle(HandleAngle(hand.handle), favourite)) > handReach)
            {
                int next = NearestHandle(favourite, hands[1 - h].handle);
                if (next != hand.handle) hand = new HandOnWheel { handle = next, fromHandle = hand.handle, since = Time.time, moving = true };
            }
            hands[h] = hand;
        }
        handsPlaced = true;
    }

    /// <summary>How thick a spoke handle is (radius, m): the hands wrap round it.</summary>
    public float HandleBarRadius => handleBarRadius;

    /// <summary>The middle of the wheel (world), for "is it in view".</summary>
    public Vector3 WheelCentre => wheel != null ? wheel.TransformPoint(centreLocal) : transform.position;

    // The wheel's spin axis and middle, read from the model itself: it's thinnest along its axle (0.16 m against 0.8 m
    // across). The imported model carries its own axis turn, so the wheel object's Z is NOT its axle (that put the
    // fists sideways with the fingers up, 18 Nov). Read once, at rest.
    private void ReadWheelShape()
    {
        MeshFilter mesh = wheel.GetComponentInChildren<MeshFilter>();
        if (mesh == null || mesh.sharedMesh == null) return;
        Bounds b = mesh.sharedMesh.bounds;   // in the mesh's own space
        Vector3 size = b.size;
        Vector3 thin = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
        axleLocal = wheel.InverseTransformDirection(mesh.transform.TransformDirection(thin)).normalized;
        centreLocal = wheel.InverseTransformPoint(mesh.transform.TransformPoint(b.center));
    }

    // The wheel without its spin: middle, axle pointing at the helmsman, top (towards the boat's up), the helmsman's
    // right, and which way a positive turn about the axle goes (so the model spins the same way the grips move).
    private bool WheelFrame(out Vector3 centre, out Vector3 axle, out Vector3 up, out Vector3 right, out float spinSign)
    {
        Quaternion rest = (wheel.parent != null ? wheel.parent.rotation : Quaternion.identity) * wheelRest;
        Vector3 pivot = wheel.parent != null ? wheel.parent.TransformPoint(wheel.localPosition) : wheel.position;
        centre = pivot + rest * Vector3.Scale(centreLocal, wheel.lossyScale);
        Vector3 modelAxle = rest * axleLocal;
        axle = modelAxle;
        Vector3 stand = engine != null ? engine.transform.TransformPoint(standLocalPosition) : centre - transform.forward;   // which side you're on
        if (Vector3.Dot(axle, stand - centre) < 0f) axle = -axle;
        Vector3 boatUp = engine != null ? engine.transform.up : Vector3.up;
        up = Vector3.ProjectOnPlane(boatUp, axle).normalized;
        right = Vector3.Cross(up, -axle);   // the helmsman looks along -axle
        spinSign = Vector3.Dot(Quaternion.AngleAxis(1f, modelAxle) * up, right) > 0f ? 1f : -1f;
        return up.sqrMagnitude > 0.5f;
    }

    // Where the helmsman's feet go, in the boat's space: straight behind the wheel's middle at Stand Behind Wheel, on
    // the deck height of Stand Local Position. Without a wheel: Stand Local Position as it is.
    private Vector3 StandLocal()
    {
        if (wheel == null || engine == null || !WheelFrame(out Vector3 centre, out Vector3 axle, out _, out _, out _)) return standLocalPosition;
        Transform boat = engine.transform;
        Vector3 back = Vector3.ProjectOnPlane(boat.InverseTransformDirection(axle), Vector3.up).normalized;   // towards you, level
        Vector3 feet = boat.InverseTransformPoint(centre) + back * standBehindWheel;
        feet.y = standLocalPosition.y;
        return feet;
    }

    private void SpinWheel()
    {
        if (wheel == null) return;
        sbyte held = steeringLocally ? lastSteer : steerHeld.Value;   // the helmsman's own wheel answers at once
        wheelAngle = Mathf.MoveTowards(wheelAngle, held * maxWheelTurn, wheelTurnSpeed * Time.deltaTime);
        if (WheelFrame(out _, out _, out _, out _, out float spinSign))
            wheel.localRotation = wheelRest * Quaternion.AngleAxis(spinSign * wheelAngle, axleLocal);
        UpdateHands();
    }

    // The first child (not the helm itself) whose name contains this, e.g. "SteeringWheel" (measured in the scene, 18 Nov).
    private static Transform FindChild(Transform root, string part)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
        return null;
    }

    // ============ IInteractable (runs on the player's own PC) ============
    public bool CanInteract(PlayerInteractor who) => helmsman.Value == null;
    public string GetPrompt(PlayerInteractor who) => helmsman.Value == null ? "Steer" : null;   // taken: you can see who's there
    public void Interact(PlayerInteractor who) => TakeHelmServerRpc();

    // ============ Host side ============
    public override void OnStartServer()
    {
        base.OnStartServer();
        ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
    }

    [ServerRpc(RequireOwnership = false)]
    private void TakeHelmServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;   // the player object the spawner gave this connection
        if (player == null || helmsman.Value != null) return;
        if (Vector3.Distance(player.transform.position, transform.position) > maxTakeDistance) return;
        helmsman.Value = player;
    }

    [ServerRpc(RequireOwnership = false)]
    private void LeaveHelmServerRpc(NetworkConnection caller = null)
    {
        if (IsHelmsman(caller)) ReleaseHelm();
    }

    // Sent only when the held keys change (W/S and A/D), not every frame.
    [ServerRpc(RequireOwnership = false)]
    private void SetControlsServerRpc(sbyte throttle, sbyte steer, NetworkConnection caller = null)
    {
        if (!IsHelmsman(caller)) return;
        engine.SetControls(throttle, steer);
        steerHeld.Value = (sbyte)Mathf.Clamp(steer, -1, 1);
    }

    [ServerRpc(RequireOwnership = false)]
    private void UnstuckServerRpc(NetworkConnection caller = null)
    {
        if (!IsHelmsman(caller) || Time.time - lastUnstuckServer < unstuckCooldown || engine == null) return;
        if (engine.TryGetComponent(out BoatMooring mooring) && mooring.MooredAt != null) return;   // tied up: not stuck
        Rigidbody body = engine.GetComponent<Rigidbody>();
        if (body == null) return;
        if (!FindFreeWater(body.position, out Vector3 to, out float yaw)) return;
        lastUnstuckServer = Time.time;
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = to;
        body.rotation = facing;
        body.transform.SetPositionAndRotation(to, facing);
        Physics.SyncTransforms();
        engine.SetControls(0f, 0f);
        steerHeld.Value = 0;
        freeSpots.Clear();
        UnstuckObserversRpc(to);
    }

    [ObserversRpc]
    private void UnstuckObserversRpc(Vector3 at) => Sfx.Play("splash_big", at, 1f, 60f);

    // Host, every 2 s: sailing along upright in open water? Note the spot (the last 15, about 30 s).
    private void NoteFreeSpot()
    {
        if (!IsServerInitialized || engine == null || Time.time < nextFreeSpotCheck) return;
        nextFreeSpotCheck = Time.time + 2f;
        Rigidbody body = engine.GetComponent<Rigidbody>();
        if (body == null) return;
        Vector3 v = body.linearVelocity;
        if (engine.transform.up.y < 0.95f || new Vector2(v.x, v.z).magnitude < 1.5f) return;
        if (!OpenWater(body.position)) return;
        freeSpots.Add((body.position, engine.transform.eulerAngles.y, Time.time));
        if (freeSpots.Count > 15) freeSpots.RemoveAt(0);
    }

    // The newest free spot at least 8 s old (the newest ones may be where it just ran aground) that's still open, or
    // else the nearest open water around the boat, keeping its heading.
    private bool FindFreeWater(Vector3 from, out Vector3 at, out float yaw)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        for (int i = freeSpots.Count - 1; i >= 0; i--)
        {
            (Vector3 p, float y, float t) = freeSpots[i];
            if (Time.time - t < 8f || !OpenWater(p)) continue;
            at = new Vector3(p.x, sea + 0.3f, p.z);
            yaw = y;
            return true;
        }
        yaw = engine.transform.eulerAngles.y;
        for (float r = 15f; r <= 300f; r += 10f)
            for (int a = 0; a < 16; a++)
            {
                Vector3 p = from + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r;
                if (!OpenWater(p)) continue;
                at = new Vector3(p.x, sea + 0.3f, p.z);
                return true;
            }
        at = default;
        return false;
    }

    // Room for the boat here: nothing solid within Clear Radius of the waterline, and at least Min Depth of water
    // under its middle and all round it. The boat itself, players, loose items and triggers don't count.
    private bool OpenWater(Vector3 p)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        Vector3 c = new Vector3(p.x, sea, p.z);
        foreach (Collider col in Physics.OverlapSphere(c, ClearRadius, OpenWaterMask, QueryTriggerInteraction.Ignore))
            if (Solid(col)) return false;
        for (int i = 0; i < 9; i++)
        {
            Vector3 q = c + (i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 8f);
            foreach (RaycastHit hit in Physics.RaycastAll(q + Vector3.up * 60f, Vector3.down, 60f + MinDepth, OpenWaterMask, QueryTriggerInteraction.Ignore))
                if (Solid(hit.collider)) return false;
        }
        return true;
    }

    private bool Solid(Collider col)
    {
        if (col == null || col is CharacterController) return false;
        if (engine != null && col.transform.IsChildOf(engine.transform)) return false;
        Rigidbody rb = col.attachedRigidbody;
        return rb == null || rb.isKinematic;   // loose things (items, crates) don't block
    }

    // Helmsman's PC: R held long enough → ask the host.
    private void HoldUnstuck(bool held)
    {
        UnstuckReady = Time.time - lastUnstuckLocal >= unstuckCooldown;
        if (!held || !UnstuckReady) { unstuckHeldSince = -1f; UnstuckProgress = 0f; return; }
        if (unstuckHeldSince < 0f) unstuckHeldSince = Time.time;
        UnstuckProgress = Mathf.Clamp01((Time.time - unstuckHeldSince) / unstuckHoldSeconds);
        if (UnstuckProgress < 1f) return;
        lastUnstuckLocal = Time.time;
        unstuckHeldSince = -1f;
        UnstuckProgress = 0f;
        UnstuckServerRpc();
    }

    private bool IsHelmsman(NetworkConnection conn) =>
        conn != null && helmsman.Value != null && helmsman.Value.Owner == conn;

    // Nobody holding the keys any more: the boat glides to a stop and straightens out.
    private void ReleaseHelm()
    {
        helmsman.Value = null;
        steerHeld.Value = 0;
        engine.SetControls(0f, 0f);
    }

    private void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped && helmsman.Value != null && helmsman.Value.Owner == conn)
            ReleaseHelm();
    }

    // ============ Everyone: start/stop steering when the host's choice reaches this PC ============
    private void OnHelmsmanChanged(NetworkObject previous, NetworkObject next, bool asServer)
    {
        handsPlaced = false;   // a new helmsman starts on the favourite handles
        if (asServer) return;
        PlayerInteractor me = PlayerInteractor.Local;
        if (me == null) return;
        bool mine = next != null && next == me.NetworkObject;
        if (mine && !steeringLocally) StartSteering(me);
        else if (!mine && steeringLocally) StopSteering(me);
    }

    private void StartSteering(PlayerInteractor me)
    {
        steeringLocally = true;
        steeringStartFrame = Time.frameCount;   // the E that took the helm must not also let go of it
        lastThrottle = 0;
        lastSteer = 0;
        me.Busy = true;
        GameHud.SetPrompt(null, false);

        // Ride the boat: become its child so its motion carries you. FishNet's runtime parenting plus
        // NetworkTransform "Synchronize Parent" makes everyone else see you on the boat too.
        me.Movement.SetMovementLocked(true);
        // NetworkTransform looks up the FIRST NetworkBehaviour on the parent, so parent to that same one.
        me.NetworkObject.SetParent(engine.GetComponent<NetworkBehaviour>());
        me.transform.localPosition = StandLocal();
        me.transform.localRotation = Quaternion.identity;   // face the bow
    }

    private void StopSteering(PlayerInteractor me)
    {
        steeringLocally = false;
        radarView = false;
        UnstuckReady = false;
        UnstuckProgress = 0f;
        unstuckHeldSince = -1f;
        me.Movement.SetViewFocus(null, 0f);
        GameHud.SetHotbarHidden(false);
        // Stay the boat's child: you're standing on its deck, and PlayerMovement's deck riding takes over from here.
        me.Movement.SetMovementLocked(false);
        me.Busy = false;
    }

    private void Update()
    {
        // Host safety net: the helmsman's player object vanished without a clean disconnect.
        if (IsServerInitialized && !ReferenceEquals(helmsman.Value, null) && helmsman.Value == null)
            ReleaseHelm();
        SpinWheel();   // every PC
        NoteFreeSpot();   // host

        if (!steeringLocally) return;
        PlayerInteractor me = PlayerInteractor.Local;
        if (me == null) { steeringLocally = false; return; }
        HoldUnstuck(Keyboard.current != null && !me.Movement.InUIMode && Keybinds.Held(Bind.Reload));

        // Held keys, or nothing at all while a menu is open (so the boat doesn't run off with W stuck down).
        Keyboard kb = Keyboard.current;
        sbyte throttle = 0, steer = 0;
        if (kb != null && !me.Movement.InUIMode)
        {
            if (Keybinds.Pressed(Bind.Interact) && Time.frameCount > steeringStartFrame) LeaveHelmServerRpc();
            if (radar == null && engine != null) radar = engine.GetComponentInChildren<RadarScreen>(true);
            if (Keybinds.Pressed(Bind.Radar) && radar != null)
            {
                radarView = !radarView;
                me.Movement.SetViewFocus(radarView ? radar.transform : null, RadarViewDistance);
                GameHud.SetHotbarHidden(radarView);   // nothing but the radar on screen
            }
            Mouse mouse = Mouse.current;
            if (radarView && radar != null && mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll < -0.01f) radar.Zoom(1);         // scroll down / towards you: see further
                else if (scroll > 0.01f) radar.Zoom(-1);    // scroll up: closer in
            }
            throttle = (sbyte)((Keybinds.Held(Bind.Forward) ? 1 : 0) - (Keybinds.Held(Bind.Back) ? 1 : 0));
            steer = (sbyte)((Keybinds.Held(Bind.Right) ? 1 : 0) - (Keybinds.Held(Bind.Left) ? 1 : 0));
        }
        if (throttle != lastThrottle || steer != lastSteer)   // only send when it changes, not every frame
        {
            lastThrottle = throttle;
            lastSteer = steer;
            SetControlsServerRpc(throttle, steer);
        }
        // No speed gauge on screen (Chu, 18 Nov: not needed; the screen stays empty while you steer).
    }

    private void OnDrawGizmosSelected()
    {
        BoatEngine e = engine != null ? engine : GetComponentInParent<BoatEngine>();
        if (e == null) return;
        Gizmos.color = new Color(0.96f, 0.65f, 0.14f); // lantern amber: where the helmsman stands
        Vector3 feet = e.transform.TransformPoint(Application.isPlaying ? StandLocal() : standLocalPosition);
        Gizmos.DrawWireCube(feet + e.transform.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f));
    }
}
