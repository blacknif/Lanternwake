// Lanternwake - BoatHelm
// The ship's wheel. One player at a time takes the helm (E), rides the boat standing behind the wheel, and steers:
// Hold W to go, S to brake/reverse, A/D to turn, E lets go. The host decides who is steering; everyone sees it.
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
    [Tooltip("The host refuses 'take the helm' from further away than this (metres). Generous, to allow for lag.")]
    [SerializeField, Min(1f)] private float maxTakeDistance = 4f;

    // The player object of whoever is steering, or null. Only the host changes it.
    private readonly SyncVar<NetworkObject> helmsman = new SyncVar<NetworkObject>();

    // --- Local (this PC) steering state ---
    private bool steeringLocally;
    private int steeringStartFrame;
    private sbyte lastThrottle, lastSteer;
    private Vector3 lastBoatPosition;
    private float shownSpeed;

    private void Awake()
    {
        if (engine == null) engine = GetComponentInParent<BoatEngine>();
        helmsman.OnChange += OnHelmsmanChanged;
    }

    private void OnDestroy() => helmsman.OnChange -= OnHelmsmanChanged;

    // ============ IInteractable (runs on the player's own PC) ============
    public bool CanInteract(PlayerInteractor who) => helmsman.Value == null;
    public string GetPrompt(PlayerInteractor who) => helmsman.Value == null ? "Take the helm" : "Someone is at the helm";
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
        if (IsHelmsman(caller)) engine.SetControls(throttle, steer);
    }

    private bool IsHelmsman(NetworkConnection conn) =>
        conn != null && helmsman.Value != null && helmsman.Value.Owner == conn;

    // Nobody holding the keys any more: the boat glides to a stop and straightens out.
    private void ReleaseHelm()
    {
        helmsman.Value = null;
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
        lastBoatPosition = engine.transform.position;
        me.Busy = true;
        GameHud.SetPrompt(null, false);

        // Ride the boat: become its child so its motion carries you. FishNet's runtime parenting plus
        // NetworkTransform "Synchronize Parent" makes everyone else see you on the boat too.
        me.Movement.SetMovementLocked(true);
        // NetworkTransform looks up the FIRST NetworkBehaviour on the parent, so parent to that same one.
        me.NetworkObject.SetParent(engine.GetComponent<NetworkBehaviour>());
        me.transform.localPosition = standLocalPosition;
        me.transform.localRotation = Quaternion.identity;   // face the bow
    }

    private void StopSteering(PlayerInteractor me)
    {
        steeringLocally = false;
        // Stay the boat's child: you're standing on its deck, and PlayerMovement's deck riding takes over from here.
        me.Movement.SetMovementLocked(false);
        me.Busy = false;
        GameHud.SetGauge(null, null);
    }

    private void Update()
    {
        // Host safety net: the helmsman's player object vanished without a clean disconnect.
        if (IsServerInitialized && !ReferenceEquals(helmsman.Value, null) && helmsman.Value == null)
            ReleaseHelm();

        if (!steeringLocally) return;
        PlayerInteractor me = PlayerInteractor.Local;
        if (me == null) { steeringLocally = false; return; }

        // Held keys, or nothing at all while a menu is open (so the boat doesn't run off with W stuck down).
        Keyboard kb = Keyboard.current;
        sbyte throttle = 0, steer = 0;
        if (kb != null && !me.Movement.InUIMode)
        {
            if (kb.eKey.wasPressedThisFrame && Time.frameCount > steeringStartFrame) LeaveHelmServerRpc();
            throttle = (sbyte)((kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            steer = (sbyte)((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0));
        }
        if (throttle != lastThrottle || steer != lastSteer)   // only send when it changes, not every frame
        {
            lastThrottle = throttle;
            lastSteer = steer;
            SetControlsServerRpc(throttle, steer);
        }

        // Gauge: guests' boats are moved by NetworkTransform, so measure speed from how far the boat moved.
        Vector3 boatPos = engine.transform.position;
        if (Time.deltaTime > 0f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(engine.transform.forward, Vector3.up).normalized;
            float speed = Vector3.Dot(boatPos - lastBoatPosition, forward) / Time.deltaTime;
            shownSpeed = Mathf.Lerp(shownSpeed, speed, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }
        lastBoatPosition = boatPos;
        GameHud.SetGauge(GaugeState(throttle), $"{Mathf.Abs(shownSpeed):0.0} m/s");
    }

    // A word for the gauge, from what you're holding and how the boat is actually moving.
    private string GaugeState(sbyte throttle)
    {
        if (throttle > 0) return shownSpeed < -0.3f ? "Braking" : "Ahead";
        if (throttle < 0) return shownSpeed > 0.3f ? "Braking" : "Reverse";
        return Mathf.Abs(shownSpeed) > 0.3f ? "Drifting" : "Stopped";
    }

    private void OnDrawGizmosSelected()
    {
        BoatEngine e = engine != null ? engine : GetComponentInParent<BoatEngine>();
        if (e == null) return;
        Gizmos.color = new Color(0.96f, 0.65f, 0.14f); // lantern amber: where the helmsman stands
        Vector3 feet = e.transform.TransformPoint(standLocalPosition);
        Gizmos.DrawWireCube(feet + e.transform.up * 0.9f, new Vector3(0.7f, 1.8f, 0.7f));
    }
}
