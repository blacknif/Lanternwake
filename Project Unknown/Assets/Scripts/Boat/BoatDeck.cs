// Lanternwake - BoatDeck
// Marks a boat as something players can walk on. Players standing on any of its colliders ride along with it
// (PlayerMovement makes them its child), and anyone who falls overboard is put back on deck here.
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

public class BoatDeck : MonoBehaviour
{
    [Tooltip("Where players who fell overboard are put back, in the boat's local space. Pick open deck, not inside the wheelhouse.")]
    [SerializeField] private Vector3 respawnLocalPosition = new Vector3(0f, 0.6f, 0f);

    private static readonly List<BoatDeck> all = new List<BoatDeck>();
    /// <summary>Every boat in the scene (the crew map fills in around each).</summary>
    public static IReadOnlyList<BoatDeck> All => all;

    // What riders are parented to: the FIRST NetworkBehaviour on the boat, because FishNet's NetworkTransform
    // ("Synchronize Parent") looks the parent up that way. BoatHelm parents the helmsman to the same one.
    public NetworkBehaviour ParentTarget { get; private set; }

    public Vector3 RespawnPosition => transform.TransformPoint(respawnLocalPosition);

    /// <summary>The boat's Rigidbody (host: real physics; guests: moved by its NetworkTransform).</summary>
    public Rigidbody Body { get; private set; }

    private readonly List<Collider> hull = new List<Collider>();

    /// <summary>The boat's own solid colliders — not riders' capsules or cargo stuck to the deck (those have their own bodies).</summary>
    public IReadOnlyList<Collider> HullColliders
    {
        get
        {
            if (hull.Count == 0)
                foreach (Collider c in GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && c.attachedRigidbody == Body) hull.Add(c);
            return hull;
        }
    }

    /// <summary>How fast the deck is moving at this point (m/s).</summary>
    public Vector3 PointVelocity(Vector3 worldPoint) => Body != null ? Body.GetPointVelocity(worldPoint) : Vector3.zero;

    private void Awake()
    {
        ParentTarget = GetComponent<NetworkBehaviour>();
        Body = GetComponent<Rigidbody>();
    }
    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // The closest boat to a point (for putting someone back on board). Null if there are no boats.
    public static BoatDeck Nearest(Vector3 position)
    {
        BoatDeck best = null;
        float bestDistance = float.MaxValue;
        foreach (BoatDeck deck in all)
        {
            float d = (deck.transform.position - position).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = deck; }
        }
        return best;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.31f, 0.76f, 0.71f); // teal: where overboard players come back
        Vector3 p = transform.TransformPoint(respawnLocalPosition);
        Gizmos.DrawWireCube(p + transform.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f));   // the 1.6 m Keeper's capsule
    }
}
