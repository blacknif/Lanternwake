// Lanternwake - BoatMooring
// Keeps the boat beside a dock while nobody is steering: like mooring lines, a soft pull toward the dock's
// MooringPoint (position and heading; bow out to sea or back to the shore, whichever is nearer). Steering (any of
// W/A/S/D at the helm) lets go at once. Stop the boat close to a dock again and it moors by itself. Host only — the
// boat's NetworkTransform shows the result to everyone. Put it on the Boat, next to BoatEngine.
using UnityEngine;

public class BoatMooring : MonoBehaviour
{
    [Tooltip("Boat (BoatEngine): tells us when the helmsman is steering.")]
    [SerializeField] private BoatEngine engine;
    [Tooltip("A stopped boat this close to a dock's mooring point (m) moors there by itself.")]
    [SerializeField] private float catchDistance = 8f;
    [Tooltip("...if it's slower than this (m/s).")]
    [SerializeField] private float catchSpeed = 1.2f;
    [Tooltip("...and points within this many degrees of the dock's line (either way round).")]
    [SerializeField] private float catchAngle = 40f;
    [Tooltip("How firmly the lines pull (higher = snaps in faster). Damping is set to match, so it doesn't bounce. " +
             "BoatEngine's glide-to-a-stop also slows it, so it settles in a few seconds rather than snapping.")]
    [SerializeField] private float pull = 0.8f;
    [Tooltip("Seconds after you stop steering before it can moor again (so you can drift away from the dock).")]
    [SerializeField] private float releaseTime = 3f;

    private Rigidbody body;
    private Dock moored;
    private bool bowToShore;      // moored facing the shore instead of the sea
    private float lastSteered = -100f;

    /// <summary>The dock it's tied to right now (host only), or null.</summary>
    public Dock MooredAt => moored;

    /// <summary>Host: let go of the dock now (the test teleport moves the boat away), as if someone had steered.</summary>
    public void CastOff()
    {
        moored = null;
        lastSteered = Time.time;
    }

    /// <summary>Host (WorldSave): tie up at this dock now, bow whichever way the boat already points.</summary>
    public void MoorAt(Dock dock)
    {
        if (dock == null || dock.MooringPoint == null) return;
        moored = dock;
        bowToShore = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, dock.MooringPoint.eulerAngles.y)) > 90f;
        lastSteered = -100f;
    }

    private void Reset() => engine = GetComponent<BoatEngine>();

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (engine == null) engine = GetComponent<BoatEngine>();
    }

    private void FixedUpdate()
    {
        if (engine == null || !engine.IsServerInitialized || body == null || body.isKinematic) return;

        if (engine.HasInput)
        {
            moored = null;   // casting off
            lastSteered = Time.time;
            return;
        }
        if (moored == null)
        {
            if (Time.time - lastSteered < releaseTime) return;
            TryCatch();
            if (moored == null) return;
        }
        Hold();
    }

    private void TryCatch()
    {
        Vector3 v = body.linearVelocity;
        if (new Vector2(v.x, v.z).magnitude > catchSpeed) return;
        float best = catchDistance;
        foreach (Dock dock in Dock.All)
        {
            if (dock.MooringPoint == null) continue;
            Vector3 offset = dock.MooringPoint.position - body.position;
            float distance = new Vector2(offset.x, offset.z).magnitude;
            if (distance > best) continue;
            float angle = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, dock.MooringPoint.eulerAngles.y));
            bool reversed = angle > 90f;
            if ((reversed ? 180f - angle : angle) > catchAngle) continue;
            best = distance;
            moored = dock;
            bowToShore = reversed;
        }
    }

    // A spring with matching damping (critically damped): eases in without overshooting, sideways and in heading only —
    // the waves still lift and rock the boat as usual.
    private void Hold()
    {
        Transform point = moored.MooringPoint;
        float k = pull * pull, c = 2f * pull;

        Vector3 offset = point.position - body.position;
        offset.y = 0f;
        Vector3 v = body.linearVelocity;
        v.y = 0f;
        Vector3 accel = Vector3.ClampMagnitude(offset * k - v * c, 2f);
        body.AddForce(accel, ForceMode.Acceleration);

        float targetYaw = point.eulerAngles.y + (bowToShore ? 180f : 0f);
        float yawError = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw) * Mathf.Deg2Rad;
        float yawAccel = Mathf.Clamp(yawError * k - body.angularVelocity.y * c, -1f, 1f);
        body.AddTorque(Vector3.up * yawAccel, ForceMode.Acceleration);
    }
}
