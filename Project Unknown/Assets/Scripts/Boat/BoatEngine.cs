// Lanternwake - BoatEngine
// Drives the boat with plain WASD controls: hold W to go, S brakes and then reverses, let go and the boat glides to a
// stop; A/D swing the bow left/right (slowly when stopped, so docking is easy). Physics runs on the host only.
using FishNet.Object;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(BoatBuoyancy))]
public class BoatEngine : NetworkBehaviour
{
    [Header("Speed")]
    [Tooltip("Top speed holding W, metres per second. Engine upgrades raise this.")]
    [SerializeField, Min(0.5f)] private float topSpeed = 6.5f;
    [Tooltip("Top speed holding S (reverse), as a share of top speed.")]
    [SerializeField, Range(0.1f, 1f)] private float reverseShare = 0.4f;
    [Tooltip("How quickly W gets you going, m/s². 3.5 reaches top speed in about 2 seconds.")]
    [SerializeField, Min(0.1f)] private float acceleration = 3.5f;
    [Tooltip("How quickly the boat glides to a stop when nobody holds W or S, m/s².")]
    [SerializeField, Min(0.1f)] private float coastDeceleration = 3f;
    [Tooltip("How hard S brakes while going forward (and W while reversing), m/s².")]
    [SerializeField, Min(0.1f)] private float brakeDeceleration = 5f;
    [Tooltip("How tightly the boat holds the speed it's aiming for. Higher = snappier.")]
    [SerializeField, Min(0.1f)] private float responsiveness = 2.5f;
    [Tooltip("Where the propeller sits (boat-local). Must be under water, or the engine can't push.")]
    [SerializeField] private Vector3 propellerLocalPosition = new Vector3(0f, -0.75f, -7.4f); // Engine_T1 propeller on the 14 m hull

    [Header("Turning")]
    [Tooltip("Turn rate holding A/D at top speed, degrees per second.")]
    [SerializeField, Min(0f)] private float turnRateAtSpeed = 33f;
    [Tooltip("Turn rate holding A/D when stopped, so lining up with a dock is easy.")]
    [SerializeField, Min(0f)] private float turnRateStopped = 10f;
    [Tooltip("How quickly the steering reaches a full turn (and straightens when you let go), per second.")]
    [SerializeField, Min(0.1f)] private float steerSpeed = 4f;
    [Tooltip("How tightly the boat follows the turn rate. Higher = snappier.")]
    [SerializeField, Min(0.1f)] private float turnResponse = 3f;

    private Rigidbody rb;
    private BoatBuoyancy buoyancy;
    private float throttleInput;   // what the helm holds: +1 = W, -1 = S, 0 = nothing
    private float steerInput;      // -1 = A, +1 = D

    public float Steer { get; private set; }        // smoothed steering, -1 (left) .. 1 (right). Host only.
    public float ForwardSpeed { get; private set; } // m/s, negative when reversing. Host only.
    /// <summary>Host only: the helmsman is holding W/S/A/D right now (BoatMooring lets go of the dock).</summary>
    public bool HasInput => throttleInput != 0f || steerInput != 0f;

    /// <summary>Host: share of the top speeds the boat can reach (water in the hull slows it: BoatLeaks). 1 = full.</summary>
    public float SpeedScale { get; set; } = 1f;

    // Host-owned wind push (m/s², world space, horizontal). Zero until the Wind system arrives.
    public Vector3 WindPush { get; set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        buoyancy = GetComponent<BoatBuoyancy>();
        if (GetComponent<BoatSounds>() == null) gameObject.AddComponent<BoatSounds>();   // engine, hull water, creaks
    }

    // Server only: BoatHelm calls this from its ServerRpc whenever the helmsman's keys change.
    public void SetControls(float throttle, float steer)
    {
        if (!IsServerInitialized) return;
        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
    }

    private void FixedUpdate()
    {
        if (!IsServerInitialized) return;
        float dt = Time.fixedDeltaTime;
        float wet = buoyancy.SubmergedFraction;   // a boat in the air can't push or steer

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        ForwardSpeed = Vector3.Dot(rb.linearVelocity, forward);

        // What speed to aim for, and how hard we're allowed to push to get there.
        float target, limit;
        float upgrade = BoatUpgrades.EngineScale;   // Engine tier: faster and quicker off the mark
        float top = topSpeed * upgrade * Mathf.Clamp(SpeedScale, 0.1f, 1f);
        float acceleration = this.acceleration * upgrade;
        if (throttleInput > 0.01f)                 // W: go (brakes first if we were reversing)
        {
            target = top;
            limit = ForwardSpeed < -0.3f ? brakeDeceleration : acceleration;
        }
        else if (throttleInput < -0.01f)           // S: brake, then reverse once (nearly) stopped
        {
            bool stillGoingForward = ForwardSpeed > 0.3f;
            target = stillGoingForward ? 0f : -top * reverseShare;
            limit = stillGoingForward ? brakeDeceleration : acceleration;
        }
        else                                       // nothing held: glide to a stop
        {
            target = 0f;
            limit = coastDeceleration;
        }

        Vector3 propeller = transform.TransformPoint(propellerLocalPosition);
        bool propInWater = Ocean.Instance == null || Ocean.Instance.GetHeight(propeller) > propeller.y;
        if (propInWater)
        {
            // Cancel the keel's forward drag so the speeds and stopping times above are exactly what you get.
            float dragCancel = buoyancy.ForwardDrag * ForwardSpeed;
            float chase = Mathf.Clamp((target - ForwardSpeed) * responsiveness, -limit, limit);
            rb.AddForceAtPosition(forward * ((dragCancel + chase) * wet), propeller, ForceMode.Acceleration);
        }

        // Steering eases in and straightens out when you let go of A/D.
        Steer = Mathf.MoveTowards(Steer, steerInput, steerSpeed * dt);

        // A always swings the bow left and D right, even in reverse: no flipped controls to think about.
        float speedShare = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / (topSpeed * upgrade));
        float turnRate = Mathf.Lerp(turnRateStopped, turnRateAtSpeed, speedShare) * Mathf.Deg2Rad;
        float targetYaw = Steer * turnRate;
        float currentYaw = Vector3.Dot(rb.angularVelocity, transform.up);
        // Also cancel the buoyancy's rocking damping on the yaw axis, so the set turn rate is what you get.
        float yawAccel = (targetYaw - currentYaw) * turnResponse + buoyancy.AngularDamping * currentYaw;
        rb.AddTorque(transform.up * (yawAccel * wet), ForceMode.Acceleration);

        // Wind drift (zero for now).
        if (WindPush != Vector3.zero)
            rb.AddForce(Vector3.ProjectOnPlane(WindPush, Vector3.up) * wet, ForceMode.Acceleration);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.31f, 0.76f, 0.71f); // teal: the propeller
        Gizmos.DrawWireSphere(transform.TransformPoint(propellerLocalPosition), 0.2f);
    }
}
