// Lanternwake - SeaColours
// The sea changes colour by region: the Shallows' blue is the sea's own material, and each region below fades it to its own
// colours as you sail in (Jovan, 24 Dec: Mistwood = calm misty green, later the Deepwater = stormy grey-blue). The river,
// the lake and the view underwater change with it, so they still melt together at the river's mouth.
// Looks only and worked out on every PC from where its own camera is, so nothing is sent over the network.
// Ocean adds this by itself. To tune it: add it to the Ocean yourself, then change the colours during Play.
using System.Collections.Generic;
using UnityEngine;

public class SeaColours : MonoBehaviour
{
    [System.Serializable]
    public class Region
    {
        [Tooltip("The object in the scene that marks the middle of this region.")]
        public string middle;
        [Tooltip("The sea has fully changed this close to the middle (m)...")]
        [Min(0f)] public float full;
        [Tooltip("...and starts to change this far out (m).")]
        [Min(1f)] public float start;
        [Tooltip("The water where it is thin, over sand. The see-through amount stays the sea's own.")]
        [ColorUsage(false, true)] public Color shallow;
        [Tooltip("The water where it is deep.")]
        [ColorUsage(false, true)] public Color deep;
        [Tooltip("The tops of the waves.")]
        public Color waveTop;
        [Tooltip("Underwater: the colour everything is tinted with.")]
        public Color underTint;
        [Tooltip("Underwater: the murk you can't see through.")]
        public Color underMurk;

        [System.NonSerialized] public Transform found;
        [System.NonSerialized] public float amount;
    }

    [SerializeField] private List<Region> regions = new List<Region>
    {
        new Region
        {
            middle = "Mistwood Land", full = 750f, start = 1500f,      // the island reaches about 500 m out; 750 m is 50 s of sailing
            shallow = new Color(0.10f, 0.52f, 0.40f), deep = new Color(0.012f, 0.150f, 0.140f), waveTop = new Color(0.45f, 0.82f, 0.68f),
            underTint = new Color(0.58f, 0.84f, 0.72f), underMurk = new Color(0.07f, 0.25f, 0.21f),
        },
    };

    private static readonly int ShallowId = Shader.PropertyToID("_Color_Shallow");
    private static readonly int DeepId = Shader.PropertyToID("_Color_Deep");
    private static readonly int WaveTopId = Shader.PropertyToID("_Wave_Top_Color");

    // A material of our own for each water (the sea, the lake and river), so the ones on disk are never changed.
    private class Water { public Material asset, own; }
    private readonly List<Water> waters = new List<Water>();
    private static SeaColours instance;
    private float lookAgain;
    private float shown = -1f;

    private void Awake() => instance = this;

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        foreach (Water w in waters) if (w.own != null) Destroy(w.own);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= lookAgain) { lookAgain = Time.unscaledTime + 3f; Find(); }
        Camera cam = Camera.main;
        if (cam == null) return;
        float total = 0f;
        foreach (Region r in regions)
        {
            r.amount = 0f;
            if (r.found == null) continue;
            Vector3 away = cam.transform.position - r.found.position;
            away.y = 0f;
            r.amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Max(r.start, r.full + 1f), r.full, away.magnitude));
            total += r.amount;
        }
        if (total == 0f && shown == 0f) return;     // still in the Shallows' own colours
        shown = total;
        foreach (Water w in waters)
        {
            w.own.SetColor(ShallowId, Mix(w.asset.GetColor(ShallowId), r => r.shallow));
            w.own.SetColor(DeepId, Mix(w.asset.GetColor(DeepId), r => r.deep));
            w.own.SetColor(WaveTopId, Mix(w.asset.GetColor(WaveTopId), r => r.waveTop));
        }
    }

    /// <summary>The colour everything underwater is tinted with where your camera is.</summary>
    public static Color UnderTint(Color own) => instance != null ? instance.Mix(own, r => r.underTint) : own;

    /// <summary>The murk underwater where your camera is.</summary>
    public static Color UnderMurk(Color own) => instance != null ? instance.Mix(own, r => r.underMurk) : own;

    private Color Mix(Color own, System.Func<Region, Color> of)
    {
        Color c = own;
        foreach (Region r in regions) if (r.amount > 0f) c = Color.Lerp(c, of(r), r.amount);
        c.a = own.a;
        return c;
    }

    // Looked for again every few seconds, because a region can be switched on after the game starts.
    private void Find()
    {
        foreach (Region r in regions)
            if (r.found == null) { GameObject g = GameObject.Find(r.middle); if (g != null) r.found = g.transform; }
        foreach (OceanSurface sea in FindObjectsByType<OceanSurface>(FindObjectsInactive.Exclude)) Take(sea.GetComponent<MeshRenderer>());
        foreach (MeshIsland island in MeshIsland.All)
            if (island != null) foreach (MeshRenderer r in island.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name == "MW_Water") Take(r);
    }

    private void Take(MeshRenderer r)
    {
        if (r == null) return;
        Material[] all = r.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < all.Length; i++)
        {
            Material m = all[i];
            if (m == null || !m.HasProperty(ShallowId) || waters.Exists(w => w.own == m)) continue;
            Water water = waters.Find(w => w.asset == m);
            if (water == null) waters.Add(water = new Water { asset = m, own = new Material(m) { name = m.name + " (this region)" } });
            all[i] = water.own;
            changed = true;
        }
        if (changed) { r.sharedMaterials = all; shown = -1f; }
    }
}
