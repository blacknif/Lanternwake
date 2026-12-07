// Lanternwake - CrewPurse
// The crew's one shared Sea Glass purse. The host keeps the number and every PC shows it on the HUD. Selling adds to
// it (SellZone), shops spend from it (week 6 step 2), and the week 7 world save will store it.
// Lanternwake → Economy → Add Sell Zone To Selected Dock creates the scene object "CrewPurse" if it's missing.
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class CrewPurse : NetworkBehaviour
{
    // The purse in this game (null outside a session).
    public static CrewPurse Instance { get; private set; }

    private readonly SyncVar<int> seaGlass = new SyncVar<int>();

    public int SeaGlass => seaGlass.Value;

    private void Awake() => seaGlass.OnChange += OnSeaGlassChanged;

    private void OnDestroy()
    {
        seaGlass.OnChange -= OnSeaGlassChanged;
        if (Instance == this) Instance = null;
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        Instance = this;
    }

    public override void OnStopNetwork()
    {
        base.OnStopNetwork();
        if (Instance == this) Instance = null;
    }

    private float coinsFrom = float.MaxValue;

    public override void OnStartClient()
    {
        base.OnStartClient();
        coinsFrom = Time.time + 3f;   // the amount arriving on join / load isn't a sale
        GameHud.SetPurse(seaGlass.Value);   // a late joiner gets the crew's current amount here
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        GameHud.SetPurse(-1);
    }

    private void OnSeaGlassChanged(int prev, int next, bool asServer)
    {
        // The host hears this twice (server side, then its own client side). Showing the same number twice is
        // harmless; a host-only server with no client of its own has no HUD to update.
        if (asServer && !IsClientStarted) return;
        GameHud.SetPurse(next);
        if (!asServer && next != prev && Time.time > coinsFrom) Sfx.Play2D("coins", 0.5f);   // a sale or a purchase
        // Test log (crewmates only): proves the host's number arrived. Remove once two-player selling is confirmed.
        if (!asServer && !IsServerStarted) Debug.Log($"[CrewPurse] Crew Sea Glass is now {next} (from the host).");
    }

    /// <summary>Host only: add Sea Glass (a sale, a reward).</summary>
    public void Add(int amount)
    {
        if (!IsServerStarted || amount <= 0) return;
        seaGlass.Value += amount;
    }

    /// <summary>Host only: take `cost` if the crew has that much. False = not enough, and nothing is taken.</summary>
    public bool TrySpend(int cost)
    {
        if (!IsServerStarted || cost < 0 || seaGlass.Value < cost) return false;
        seaGlass.Value -= cost;
        return true;
    }

    /// <summary>Host only: the amount from a loaded world save (WorldSave).</summary>
    public void LoadSave(int amount)
    {
        if (IsServerStarted) seaGlass.Value = Mathf.Max(0, amount);
    }

    // Test tool (Play, as the host): right-click the component's header.
    [ContextMenu("Host: +100 Sea Glass (test)")]
    private void AddTestSeaGlass()
    {
        if (IsServerStarted) Add(100);
        else Debug.LogWarning("[CrewPurse] Only the host can add Sea Glass, and only in Play.", this);
    }
}
