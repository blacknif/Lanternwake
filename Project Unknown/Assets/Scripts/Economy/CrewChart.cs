// Lanternwake - CrewChart
// The places the crew knows about, the same for everyone. The radar (week 6 step 3) shows a blip for each and the map
// table marks them; buying a Location in a shop adds one. The host keeps the list (late joiners get it on joining);
// Driftwood Harbour is known from the start. The world save stores it.
// Sensed places: hidden places Bearing has felt nearby (PointOfInterest), shown as an amber "?" on the radar and map
// table until found. Saved too.
// New places (any added during play: a note, Bearing, a shop chart, a relit lighthouse) are "unvisited" until someone
// sails or swims close: their mark pulses on the map table, and for a couple of minutes the radar points to the newest.
// Until someone leans over the map table, it glows amber (Unread). The very first time, Bearing says where the chart is.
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
    private readonly SyncList<string> sensed = new SyncList<string>();
    private readonly SyncList<string> unvisited = new SyncList<string>();
    private readonly SyncVar<bool> unread = new SyncVar<bool>();

    private const string FirstChartFlag = "bearing:chart_first";
    private float nextVisitCheck;

    /// <summary>Any PC: a place was added since anyone last leaned over the map table (it glows).</summary>
    public bool Unread => unread.Value;
    /// <summary>Any PC: the newest place added while you were playing, and when (Time.time); null if none yet.</summary>
    public static string NewestPlace { get; private set; }
    public static float NewestAt { get; private set; }

    /// <summary>Added to the chart but nobody has been there yet: its mark pulses on the map table.</summary>
    public bool Unvisited(string place) => Has(unvisited, place);

    /// <summary>Any PC: the list changed (a place was bought, or a late joiner just received it).</summary>
    public event Action Changed;

    public IReadOnlyList<string> Known => known;
    public IReadOnlyList<string> Sensed => sensed;
    public IReadOnlyList<string> UnvisitedPlaces => unvisited;

    public bool Knows(string place) => Has(known, place);

    /// <summary>Bearing has felt this place nearby (and it isn't found yet): an amber "?" on the radar and map.</summary>
    public bool Senses(string place) => Has(sensed, place) && !Knows(place);

    private static bool Has(SyncList<string> list, string place)
    {
        if (string.IsNullOrEmpty(place)) return false;
        foreach (string p in list)
            if (string.Equals(p, place, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private void Awake()
    {
        known.OnChange += (_, _, _, _, _) => Changed?.Invoke();
        sensed.OnChange += (_, _, _, _, _) => Changed?.Invoke();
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
        if (!Has(unvisited, place)) unvisited.Add(place);
        unread.Value = true;
        NewPlaceObserversRpc(place);
        // The first place ever added: Bearing tells the crew where to look (once per save).
        WorldSave save = WorldSave.Instance;
        if (save != null && !save.HasFlag(FirstChartFlag) && Bearing.Instance != null)
        {
            save.SetFlag(FirstChartFlag);
            Bearing.Instance.Say("chart_first", important: true);
        }
        return true;
    }

    [ObserversRpc]
    private void NewPlaceObserversRpc(string place)
    {
        NewestPlace = place;
        NewestAt = Time.time;
    }

    /// <summary>Any PC: someone leaned over the map table, so it stops glowing.</summary>
    public void MarkRead()
    {
        if (unread.Value) MarkReadServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    private void MarkReadServerRpc() => unread.Value = false;

    // Host: twice a second, has anyone reached a new place yet? (Close = within its radar size plus 40 m, at least 80.)
    private void Update()
    {
        if (!IsServerStarted || unvisited.Count == 0 || Time.time < nextVisitCheck) return;
        nextVisitCheck = Time.time + 0.5f;
        for (int i = unvisited.Count - 1; i >= 0; i--)
        {
            RadarTarget target = Target(unvisited[i]);
            if (target == null) { unvisited.RemoveAt(i); continue; }   // nowhere to go (no such place in this scene)
            float reach = Mathf.Max(80f, target.Radius + 40f);
            if (SomeoneNear(target.Centre, reach)) unvisited.RemoveAt(i);
        }
    }

    /// <summary>The radar target with this chart name, or null.</summary>
    public static RadarTarget Target(string place)
    {
        foreach (RadarTarget t in RadarTarget.All)
            if (t != null && string.Equals(t.ChartName, place, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private bool SomeoneNear(Vector3 centre, float reach)
    {
        foreach (BoatDeck deck in BoatDeck.All)
            if (deck != null && Flat(deck.transform.position - centre) < reach) return true;
        foreach (FishNet.Connection.NetworkConnection c in ServerManager.Clients.Values)
            if (c.FirstObject != null && Flat(c.FirstObject.transform.position - centre) < reach) return true;
        return false;
    }

    private static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

    /// <summary>Host only: add a place and show its name to the whole crew (a point of interest just found).</summary>
    public void RevealAndShow(string place)
    {
        if (Reveal(place)) FoundObserversRpc(place);
    }

    [ObserversRpc]
    private void FoundObserversRpc(string place) => GameHud.ShowToast(place);   // just the name: the map shows the rest

    /// <summary>Host only: Bearing feels a hidden place nearby. It gets its "?" and he says so (once per place).</summary>
    public void Sense(string place)
    {
        if (!IsServerStarted || string.IsNullOrEmpty(place) || Knows(place) || Has(sensed, place)) return;
        sensed.Add(place);
        if (Bearing.Instance != null) Bearing.Instance.Say(BearingLines.Pick("sense"), important: true);
    }

    /// <summary>Host only: the places from a loaded world save (WorldSave). The start places are always kept.</summary>
    public void LoadSave(IEnumerable<string> places, IEnumerable<string> sensedPlaces = null, IEnumerable<string> unvisitedPlaces = null)
    {
        if (!IsServerStarted) return;
        unvisited.Clear();
        if (unvisitedPlaces != null)
            foreach (string place in unvisitedPlaces) if (!string.IsNullOrEmpty(place) && !Has(unvisited, place)) unvisited.Add(place);
        sensed.Clear();
        if (sensedPlaces != null)
            foreach (string place in sensedPlaces) if (!string.IsNullOrEmpty(place) && !Has(sensed, place)) sensed.Add(place);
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
