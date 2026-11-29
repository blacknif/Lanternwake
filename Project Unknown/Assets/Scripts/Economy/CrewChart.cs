// Lanternwake - CrewChart
// The places the crew knows about, the same for everyone. The radar (week 6 step 3) shows a blip for each and the map
// table marks them; buying a Location in a shop adds one. The host keeps the list (late joiners get it on joining);
// Driftwood Harbour is known from the start. The week 7 world save will store it.
// Lanternwake → Economy → Build Shop At Scene View creates the scene object "CrewChart" if it's missing.
using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class CrewChart : NetworkBehaviour
{
    // The chart in this game (null outside a session).
    public static CrewChart Instance { get; private set; }

    [Tooltip("Places every new game starts knowing.")]
    [SerializeField] private string[] knownAtStart = { "Driftwood Harbour" };

    private readonly SyncList<string> known = new SyncList<string>();

    /// <summary>Any PC: the list changed (a place was bought, or a late joiner just received it).</summary>
    public event Action Changed;

    public IReadOnlyList<string> Known => known;

    public bool Knows(string place)
    {
        if (string.IsNullOrEmpty(place)) return false;
        foreach (string p in known)
            if (string.Equals(p, place, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private void Awake() => known.OnChange += (_, _, _, _, _) => Changed?.Invoke();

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

    public override void OnStartServer()
    {
        base.OnStartServer();
        foreach (string place in knownAtStart)
            if (!Knows(place)) known.Add(place);
    }

    /// <summary>Host only: add a place to the crew's chart. False if it was already known.</summary>
    public bool Reveal(string place)
    {
        if (!IsServerStarted || string.IsNullOrEmpty(place) || Knows(place)) return false;
        known.Add(place);
        return true;
    }

    /// <summary>Host only: the places from a loaded world save (WorldSave). The start places are always kept.</summary>
    public void LoadSave(IEnumerable<string> places)
    {
        if (!IsServerStarted) return;
        known.Clear();
        foreach (string place in knownAtStart) if (!Knows(place)) known.Add(place);
        if (places == null) return;
        foreach (string place in places) if (!string.IsNullOrEmpty(place) && !Knows(place)) known.Add(place);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
