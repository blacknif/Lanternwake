// Lanternwake - LensStand
// The stand in Driftwood Harbour where the crew brings each Lens Shard home: three empty cradles, one for each regional
// lighthouse. Carry a shard to it and press E; the next cradle fills and glows. All three bring the First Light (later).
// Saved as story flags "lens:1".."lens:3". The host decides; everyone sees it through one SyncVar.
// Lanternwake → World → Add Lens Stand At Scene View builds a placeholder.
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class LensStand : NetworkBehaviour, IInteractable
{
    public const int Slots = 3;

    [Tooltip("The Lens Shard item (Lanternwake → World → Create Lens Shard Item).")]
    [SerializeField] private ItemData lensShard;
    [Tooltip("The shard shown in each cradle once placed (found as Slot1/Shard, Slot2/Shard, Slot3/Shard if empty).")]
    [SerializeField] private GameObject[] shards = new GameObject[0];
    [Tooltip("Host check: how close you must be to place a shard (m).")]
    [SerializeField, Min(1f)] private float useDistance = 4f;

    public static LensStand Instance { get; private set; }

    private readonly SyncVar<byte> placed = new SyncVar<byte>();
    private bool checkedSave;
    private float flashUntil;
    private MaterialPropertyBlock block;

    /// <summary>How many shards sit in the stand (0-3), the same on every PC.</summary>
    public int Placed => placed.Value;

    private void Awake()
    {
        Instance = this;
        block = new MaterialPropertyBlock();
        if (shards == null || shards.Length == 0)
        {
            shards = new GameObject[Slots];
            for (int i = 0; i < Slots; i++) shards[i] = transform.Find($"Slot{i + 1}/Shard")?.gameObject;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (IsServerInitialized && !checkedSave && (WorldSave.Instance == null || WorldSave.IsLoaded))
        {
            checkedSave = true;
            int n = 0;
            while (n < Slots && WorldSave.Instance != null && WorldSave.Instance.HasFlag("lens:" + (n + 1))) n++;
            placed.Value = (byte)n;
        }
        // Every PC: the filled cradles, with a soft pulse (and a bright one just after placing).
        float pulse = 1.6f + 0.4f * Mathf.Sin(Time.time * 2f) + (Time.time < flashUntil ? 4f : 0f);
        for (int i = 0; i < shards.Length; i++)
        {
            if (shards[i] == null) continue;
            bool show = i < placed.Value;
            if (shards[i].activeSelf != show) shards[i].SetActive(show);
            if (!show) continue;
            foreach (Renderer r in shards[i].GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", new Color(0.31f, 0.76f, 0.71f) * pulse);
                r.SetPropertyBlock(block);
            }
        }
    }

    // ============ The E prompt (your own PC) ============
    public bool CanInteract(PlayerInteractor who) => Carrying(who) && placed.Value < Slots;
    public string GetPrompt(PlayerInteractor who) => Carrying(who) && placed.Value < Slots ? "Place the Lens Shard" : null;
    public void Interact(PlayerInteractor who) => PlaceServerRpc();

    private bool Carrying(PlayerInteractor who) =>
        who != null && who.Inventory != null && who.Inventory.CarryingHeavy && lensShard != null && who.Inventory.HeldItem == lensShard;

    [ServerRpc(RequireOwnership = false)]
    private void PlaceServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (player == null || placed.Value >= Slots) return;
        if (Vector3.Distance(player.transform.position, transform.position) > useDistance) return;
        if (!player.TryGetComponent(out PlayerInventory inventory) || !inventory.TakeCarried(lensShard)) return;
        placed.Value++;
        if (WorldSave.Instance != null) { WorldSave.Instance.SetFlag("lens:" + placed.Value); WorldSave.Instance.SaveNow(); }
        PlacedObserversRpc();
        Debug.Log($"[LensStand] Lens Shard {placed.Value} of {Slots} placed.", this);
    }

    [ObserversRpc(RunLocally = true)]
    private void PlacedObserversRpc()
    {
        flashUntil = Time.time + 1.2f;
        LanternFlare.Play(transform.position + Vector3.up * 1.4f, new Color(0.31f, 0.76f, 0.71f), 6f);
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: Place A Shard (test)")]
    private void PlaceForTesting()
    {
        if (!IsServerInitialized || placed.Value >= Slots) return;
        placed.Value++;
        if (WorldSave.Instance != null) WorldSave.Instance.SetFlag("lens:" + placed.Value);
        PlacedObserversRpc();
    }

    [ContextMenu("Host: Empty The Stand (test)")]
    private void EmptyForTesting()
    {
        if (!IsServerInitialized) return;
        if (WorldSave.Instance != null) for (int i = 1; i <= Slots; i++) WorldSave.Instance.ClearFlag("lens:" + i);
        placed.Value = 0;
    }
}
