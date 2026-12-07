// Lanternwake - Door
// A door that swings open and shut: look at it and press E. It swings away from whoever opens it, so it never
// swings into your face. Put it on a structure's door child, whose pivot sits on the hinge (Lanternwake → World →
// Add Doors To Structures does it for every structure prefab). Not networked itself: DoorSync (the scene's "Doors"
// object) keeps every door's state for the whole crew. Doors aren't saved: they're all shut when a game loads.
using System.Collections.Generic;
using UnityEngine;

public class Door : MonoBehaviour, IInteractable
{
    [Tooltip("How far it swings open (degrees).")]
    [SerializeField, Range(30f, 170f)] private float openAngle = 100f;
    [Tooltip("Seconds to swing fully open or shut.")]
    [SerializeField, Min(0.05f)] private float swingSeconds = 0.4f;

    private static readonly Dictionary<string, Door> byId = new Dictionary<string, Door>();

    private Quaternion closed;
    private float angle;            // degrees from shut, right now
    private float freeEdge = -1f;   // which side of the hinge the handle edge is on (+1 = local +X)

    /// <summary>The same on every PC: its place in the scene's hierarchy.</summary>
    public string Id { get; private set; }
    public bool IsOpen => DoorSync.Instance != null && DoorSync.Instance.StateOf(Id) != 0;

    public static Door Find(string id) => id != null && byId.TryGetValue(id, out Door d) ? d : null;

    private void Awake()
    {
        closed = transform.localRotation;
        Id = PathOf(transform);
        // The handle edge is wherever the door's mesh (or collider) reaches from the hinge.
        if (TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh != null) freeEdge = mesh.sharedMesh.bounds.center.x >= 0f ? 1f : -1f;
        else if (TryGetComponent(out BoxCollider box)) freeEdge = box.center.x >= 0f ? 1f : -1f;
    }

    private void OnEnable() => byId[Id] = this;

    private void OnDisable()
    {
        if (byId.TryGetValue(Id, out Door d) && d == this) byId.Remove(Id);
    }

    // Names from the top of the scene, plus the sibling place below the top (two cabins side by side get different
    // ids). The top level's own place is left out: spawned players and items join the scene's top level.
    private static string PathOf(Transform t)
    {
        var sb = new System.Text.StringBuilder();
        for (; t != null; t = t.parent)
            sb.Insert(0, "/" + t.name + (t.parent != null ? "#" + t.GetSiblingIndex() : ""));
        return sb.ToString();
    }

    /// <summary>Host: which way to swing so it opens away from a player standing here (+1 or -1).</summary>
    public int SideFor(Vector3 player) => transform.InverseTransformPoint(player).z >= 0f ? 1 : -1;

    // Every PC: swing towards the synced state. A positive turn about Y moves a -X handle edge towards +Z, so the
    // turn's sign is the player's side times the handle's side: the door swings to the far side from them.
    private int shownSide = int.MinValue;

    private void Update()
    {
        int side = DoorSync.Instance != null ? DoorSync.Instance.StateOf(Id) : 0;
        if (DoorSync.Instance != null && side != shownSide)
        {
            if (shownSide != int.MinValue) Sfx.Play("door_open", transform.position, 0.7f, 18f, 0.08f);   // not on load
            shownSide = side;
        }
        float target = side * freeEdge * openAngle;
        if (Mathf.Approximately(angle, target)) return;
        angle = Mathf.MoveTowards(angle, target, openAngle / swingSeconds * Time.deltaTime);
        transform.localRotation = closed * Quaternion.Euler(0f, angle, 0f);
    }

    // ============ IInteractable (your own PC) ============
    public bool CanInteract(PlayerInteractor who) => DoorSync.Instance != null;
    public string GetPrompt(PlayerInteractor who) => DoorSync.Instance == null ? null : IsOpen ? "Close" : "Open";

    public void Interact(PlayerInteractor who)
    {
        if (DoorSync.Instance != null) DoorSync.Instance.ToggleServerRpc(Id);
    }
}
