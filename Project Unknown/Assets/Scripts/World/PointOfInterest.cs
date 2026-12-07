// Lanternwake - PointOfInterest
// A place worth sailing to (a wreck, shoals, a buoy line): hidden on the radar and map table until the crew finds it.
// It's found when the boat or anyone sails within Find Distance, or when Bearing points it out after sales. Found =
// its RadarTarget's chart name goes on the crew's chart (CrewChart), which the world save already keeps. A bottle's
// note can reveal it too (LootBeach / PlayerInventory). Closer than Sense Distance (but not found), Bearing feels it:
// he says so and an amber "?" goes on the radar and map table, near the place but not right on it (HintSpot).
// Lanternwake → World → Add Shallows Points Of Interest makes the five Shallows places.
using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using UnityEngine;

[RequireComponent(typeof(RadarTarget))]
public class PointOfInterest : MonoBehaviour
{
    [Tooltip("The crew finds it by coming this close to its middle (m, flat distance), by boat or swimming.")]
    [SerializeField, Min(1f)] private float findDistance = 80f;
    [Tooltip("Bearing feels it from this close (m, flat distance): he says so and a \"?\" marks the area.")]
    [SerializeField, Min(1f)] private float senseDistance = 200f;

    private static readonly List<PointOfInterest> all = new List<PointOfInterest>();
    public static IReadOnlyList<PointOfInterest> All => all;

    private RadarTarget target;
    private float nextCheck;

    public string PlaceName => target != null ? target.ChartName : name;
    public Vector3 Centre => target != null ? target.Centre : transform.position;
    public bool Found => CrewChart.Instance != null && CrewChart.Instance.Knows(PlaceName);
    public bool Sensed => CrewChart.Instance != null && CrewChart.Instance.Senses(PlaceName);

    /// <summary>Where its "?" goes: half its find distance from the middle, the same way round every game (from its
    /// name), so the crew still has to look.</summary>
    public Vector3 HintSpot
    {
        get
        {
            int h = 17;
            foreach (char c in PlaceName) h = h * 31 + c;   // not string.GetHashCode: that can change between runs
            float angle = (h & 0xFFFF) / 65535f * 360f;
            return Centre + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (findDistance * 0.5f);
        }
    }

    private void Awake() => target = GetComponent<RadarTarget>();
    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // Host: twice a second, is any boat or crewmate close? (Not networked itself: the chart is.)
    private void Update()
    {
        if (!InstanceFinder.IsServerStarted || CrewChart.Instance == null || Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;
        if (Found) return;
        float closest = float.MaxValue;
        foreach (BoatDeck deck in BoatDeck.All)
            if (deck != null) closest = Mathf.Min(closest, FlatDistance(deck.transform.position));
        foreach (NetworkConnection c in InstanceFinder.ServerManager.Clients.Values)
            if (c.FirstObject != null) closest = Mathf.Min(closest, FlatDistance(c.FirstObject.transform.position));
        if (closest < findDistance) CrewChart.Instance.RevealAndShow(PlaceName);
        else if (closest < senseDistance) CrewChart.Instance.Sense(PlaceName);
    }

    private float FlatDistance(Vector3 p)
    {
        Vector3 d = p - Centre;
        return Mathf.Sqrt(d.x * d.x + d.z * d.z);
    }

    /// <summary>The closest place the crew hasn't found yet (null when all are found).</summary>
    public static PointOfInterest NearestUnfound(Vector3 from)
    {
        PointOfInterest best = null;
        float bestDistance = float.MaxValue;
        foreach (PointOfInterest p in all)
        {
            if (p == null || p.Found) continue;
            float d = (p.Centre - from).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = p; }
        }
        return best;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.96f, 0.65f, 0.14f, 0.5f);
        Vector3 c = Application.isPlaying ? Centre : transform.position;
        foreach (float r in new[] { findDistance, senseDistance })
            for (int i = 0; i < 48; i++)
            {
                Vector3 a = c + Quaternion.Euler(0f, i * 7.5f, 0f) * Vector3.forward * r;
                Vector3 b = c + Quaternion.Euler(0f, (i + 1) * 7.5f, 0f) * Vector3.forward * r;
                Gizmos.DrawLine(a, b);
            }
    }
}
