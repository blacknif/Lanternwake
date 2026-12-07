// Lanternwake - DoorSync
// Every door's state, the same for the whole crew: shut, or open towards one side. One "Doors" object in the Game
// scene with a NetworkObject (Lanternwake → World → Add Doors To Structures makes it), so the doors themselves need
// no NetworkObject and any structure you place just works. The host checks the player is close enough.
// Not saved: every door is shut when a game loads.
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class DoorSync : NetworkBehaviour
{
    public static DoorSync Instance { get; private set; }

    [Tooltip("How close (m) a player must be to a door's hinge to open or shut it (checked on the host).")]
    [SerializeField] private float useDistance = 4f;

    // Door id → the side it swung to (+1 / -1). A shut door isn't in the list.
    private readonly SyncDictionary<string, int> open = new SyncDictionary<string, int>();

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>0 = shut, otherwise the side it swung to.</summary>
    public int StateOf(string id) => id != null && open.TryGetValue(id, out int side) ? side : 0;

    [ServerRpc(RequireOwnership = false)]
    public void ToggleServerRpc(string id, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        Door door = Door.Find(id);
        if (player == null || door == null) return;
        if (Vector3.Distance(player.transform.position, door.transform.position) > useDistance) return;
        if (open.ContainsKey(id)) open.Remove(id);
        else open[id] = door.SideFor(player.transform.position);
    }
}
