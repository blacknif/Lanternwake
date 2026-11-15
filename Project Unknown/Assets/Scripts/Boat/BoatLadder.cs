// Lanternwake - BoatLadder
// The way back aboard after a swim: look at the ladder from the water and press E. PlayerMovement then climbs you
// up the outside of the hull, over the rail and onto the deck. Put this on an empty child of the Boat whose
// position is the TOP of the ladder (where it hooks over the rail) and whose blue arrow (+Z) points into the boat.
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class BoatLadder : MonoBehaviour, IInteractable
{
    [Tooltip("How far behind the ladder your body is while you climb (m). Close enough that the Keeper's hands reach the rungs; " +
             "your capsule is switched off while climbing, so it can't snag.")]
    [SerializeField] private float standOff = 0.35f;   // the Tripo ladder: rails stick out 0.23 m
    [Tooltip("How high your feet go above the rail before you step over it (m).")]
    [SerializeField] private float overHeight = 0.15f;
    [Tooltip("How far past the top of the ladder your feet go (still at rail height) before you step down onto the deck (m). " +
             "Just enough to clear the rail, so your feet are back on the deck quickly.")]
    [SerializeField] private float stepOver = 0.35f;
    [Tooltip("Where you end up, in this object's space: on the deck, inside the rail.")]
    [SerializeField] private Vector3 exitLocal = new Vector3(0f, -0.31f, 1.1f);   // port-side ladder: rim 0.32 m above the deck

    private BoatDeck deck;
    public BoatDeck Deck => deck != null ? deck : (deck = GetComponentInParent<BoatDeck>());

    // The look-ray target. A trigger, so it never bumps swimmers or changes the boat's physics.
    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, -1.2f, -0.25f);
        box.size = new Vector3(0.9f, 2.8f, 0.8f);
    }

    private void Awake() => GetComponent<BoxCollider>().isTrigger = true;

    // ============ IInteractable (runs on the player's own PC) ============
    public bool CanInteract(PlayerInteractor who) => who.Movement.IsSwimming && Deck != null;
    public string GetPrompt(PlayerInteractor who) => who.Movement.IsSwimming ? "Climb aboard" : null;
    public void Interact(PlayerInteractor who) => who.Movement.StartClimb(this);

    // Waypoints in the BOAT's space (the boat root is the climber's parent). The first two are "on the ladder"
    // (PlayerMovement.IsOnLadder: climbing animation); the rest are stepping over the rail and walking in.
    public Vector3[] ClimbPathBoatLocal(Vector3 climberWorldPosition)
    {
        Transform boat = Deck.transform;
        float startY = Mathf.Min(transform.InverseTransformPoint(climberWorldPosition).y, -0.6f);
        Vector3 BoatLocal(Vector3 ladderLocal) => boat.InverseTransformPoint(transform.TransformPoint(ladderLocal));
        return new[]
        {
            BoatLocal(new Vector3(0f, startY, -standOff)),                       // line up behind the ladder
            BoatLocal(new Vector3(0f, overHeight, -standOff)),                   // climb until your feet clear the rail
            BoatLocal(new Vector3(0f, overHeight, stepOver)),                    // step over the rail (short)
            BoatLocal(new Vector3(0f, exitLocal.y, Mathf.Min(stepOver + 0.2f, exitLocal.z))),   // step down onto the deck
            BoatLocal(exitLocal),                                                // walk in, feet on the deck
        };
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.31f, 0.76f, 0.71f);   // teal: the climb path and where you step off
        Vector3 a = transform.TransformPoint(new Vector3(0f, -2.2f, -standOff));
        Vector3 b = transform.TransformPoint(new Vector3(0f, overHeight, -standOff));
        Vector3 c = transform.TransformPoint(new Vector3(0f, overHeight, stepOver));
        Vector3 e = transform.TransformPoint(new Vector3(0f, exitLocal.y, Mathf.Min(stepOver + 0.2f, exitLocal.z)));
        Vector3 d = transform.TransformPoint(exitLocal);
        Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, e); Gizmos.DrawLine(e, d);
        Gizmos.DrawWireCube(d + transform.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f));
    }
}
