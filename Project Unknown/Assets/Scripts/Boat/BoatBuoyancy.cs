// Lanternwake - BoatBuoyancy
// Makes the boat float on the shared waves: the host pushes each float point up by how far it sits below WaveMath's surface.
using FishNet.Object;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BoatBuoyancy : NetworkBehaviour
{
    [Header("Float points")]
    [Tooltip("Empties along the bottom of the hull. Spread wide = stable. 6 is plenty.")]
    [SerializeField] private Transform[] floatPoints;
    [Tooltip("How deep each float point sits in calm water, in metres. Bigger = the boat sits lower and bobs slower.")]
    [SerializeField, Min(0.05f)] private float restDepth = 0.35f;
    [Tooltip("Points deeper than this push no harder, so a big wave can't launch the boat into the air.")]
    [SerializeField, Min(0.1f)] private float maxDepth = 1.2f;

    [Header("Rocking")]
    [Tooltip("How much the waves tilt the boat. 1 = follows every wave (realistic), 0 = stays level and only bobs up and down. "
           + "0.5 keeps the deck steady enough to walk on.")]
    [SerializeField, Range(0f, 1f)] private float rocking = 0.5f;

    [Header("Settling (how quickly bobbing and rocking calm down)")]
    [SerializeField, Min(0f)] private float verticalDamping = 2.5f;
    [SerializeField, Min(0f)] private float angularDamping = 1.5f;

    [Header("Water drag (the keel)")]
    [Tooltip("Resistance going forward. Low = glides.")]
    [SerializeField, Min(0f)] private float forwardDrag = 0.2f;
    [Tooltip("Resistance sliding sideways. High = the boat goes where it points instead of drifting like ice.")]
    [SerializeField, Min(0f)] private float sidewaysDrag = 2.5f;

    [Header("Balance")]
    [Tooltip("Moves the centre of mass down (local metres), so the boat rolls back upright like a real keel.")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.4f, 0f);

    private Rigidbody rb;
    private float[] waterHeights;   // reused every physics step, no garbage

    // 0 = fully out of the water, 1 = every float point under. The engine uses it (no thrust while airborne).
    public float SubmergedFraction { get; private set; }

    /// <summary>Host: extra weight as a share of the boat's own (water in the hull: BoatLeaks). 0.35 = sits 35 % deeper.</summary>
    public float ExtraWeight { get; set; }

    // The engine cancels these so its speeds and turn rates come out exactly as set, whatever the drag tuning.
    public float ForwardDrag => forwardDrag;
    public float AngularDamping => angularDamping;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.ResetCenterOfMass();
        rb.centerOfMass += centerOfMassOffset;
        // Nobody simulates until the network starts: otherwise the boat could fall before the host takes over.
        rb.isKinematic = true;
    }

    // Only the host runs the boat's physics. Guests keep it kinematic and NetworkTransform moves it
    // to wherever the host's boat is, so everyone sees one boat, not four slightly different ones.
    public override void OnStartServer()
    {
        base.OnStartServer();
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate; // smooth on the host's screen between physics steps
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        rb.isKinematic = true;
    }

    private void FixedUpdate()
    {
        if (!IsServerInitialized) return;
        Ocean ocean = Ocean.Instance;
        if (ocean == null || floatPoints == null || floatPoints.Length == 0) return;

        // Chosen so that all points at restDepth exactly cancel gravity: the boat settles at that depth on calm water.
        int count = floatPoints.Length;
        float liftPerPoint = Physics.gravity.magnitude / count;
        int under = 0;

        // Calmer rocking: pull each point's water height toward the average under the whole boat. The boat still
        // rises and falls with the waves, but tilts only `rocking` as much as the real wave slope.
        if (waterHeights == null || waterHeights.Length != count) waterHeights = new float[count];
        float sum = 0f;
        int valid = 0;
        for (int i = 0; i < count; i++)
        {
            if (floatPoints[i] == null) continue;
            waterHeights[i] = ocean.GetHeight(floatPoints[i].position);
            sum += waterHeights[i];
            valid++;
        }
        float average = valid > 0 ? sum / valid : 0f;

        for (int i = 0; i < count; i++)
        {
            Transform point = floatPoints[i];
            if (point == null) continue;
            Vector3 pos = point.position;
            float depth = Mathf.Lerp(average, waterHeights[i], rocking) - pos.y;
            if (depth <= 0f) continue; // this corner is out of the water

            under++;
            // Heavier (water aboard) = the same lift needs a deeper hull: it settles at restDepth × (1 + ExtraWeight).
            float lift = liftPerPoint * Mathf.Min(depth, maxDepth) / (restDepth * (1f + Mathf.Max(0f, ExtraWeight)));
            float settle = -rb.GetPointVelocity(pos).y * verticalDamping / count; // resists bobbing up and down
            // Acceleration mode: the boat floats the same whatever Mass is set to.
            rb.AddForceAtPosition(Vector3.up * (lift + settle), pos, ForceMode.Acceleration);
        }

        SubmergedFraction = under / (float)count;
        if (under == 0) return;

        // Keel: water resists sideways sliding far more than forward motion.
        Vector3 local = transform.InverseTransformDirection(rb.linearVelocity);
        Vector3 drag = new Vector3(-local.x * sidewaysDrag, 0f, -local.z * forwardDrag) * SubmergedFraction;
        rb.AddRelativeForce(drag, ForceMode.Acceleration);
        rb.AddTorque(-rb.angularVelocity * (angularDamping * SubmergedFraction), ForceMode.Acceleration);
    }

    private void OnDrawGizmosSelected()
    {
        if (floatPoints == null) return;
        Gizmos.color = new Color(0.96f, 0.65f, 0.14f); // lantern amber
        foreach (Transform point in floatPoints)
            if (point != null) Gizmos.DrawWireSphere(point.position, 0.15f);
    }
}
