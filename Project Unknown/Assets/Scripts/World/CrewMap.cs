// Lanternwake - CrewMap
// The sea the crew has explored, the same for everyone (week 6, the map table). The host drops a "seen" point wherever
// the boat sails into new water (one every 40 m); every PC paints a 150 m circle round each point into its own explored
// picture, plus the island of every place on the crew's chart (CrewChart), so a chart bought in a shop shows at once.
// Only the points travel over the network (8 bytes each; a late joiner gets the whole list on joining), never the
// picture. Each PC also bakes a height picture of the islands from the terrains once (the same scene everywhere, so
// nothing to send). MapTable draws both. Lives on the "CrewChart" scene object (Lanternwake → Boat → Add Map Table adds
// it). The week 7 world save will store the points.
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class CrewMap : NetworkBehaviour
{
    // The map in this game (null outside a session).
    public static CrewMap Instance { get; private set; }

    [Tooltip("The middle of the map (world X, Z). Add Map Table sets it to the middle of Driftwood Harbour.")]
    [SerializeField] private Vector2 centre;
    [Tooltip("The map covers a square this many metres across.")]
    [SerializeField, Min(100f)] private float size = 2000f;
    [Tooltip("How far around the boat the map fills in (m).")]
    [SerializeField, Min(10f)] private float revealRadius = 150f;
    [Tooltip("The host drops a new point once the boat is this far from the last one (m). Smaller = smoother edge, more points.")]
    [SerializeField, Min(5f)] private float revealStep = 40f;
    [Tooltip("A place on the crew's chart fills in this many times its island's size.")]
    [SerializeField, Min(1f)] private float chartPadding = 1.5f;
    [Tooltip("Explored picture, pixels across (soft-edged, so it needn't be fine: 512 = 4 m a pixel on a 2 km map).")]
    [SerializeField] private int exploredResolution = 512;
    [Tooltip("Island height picture, pixels across (1024 = 2 m a pixel on a 2 km map).")]
    [SerializeField] private int landResolution = 1024;

    // The land picture stores heights above sea level: 0..1 covers this range (m). Island Maker terrains run from
    // 22 m under the sea to at most 28 m above it.
    public const float LandMin = -24f, LandRange = 56f;
    private const float EdgeSoftness = 25f;   // the explored edge fades over this many metres
    private const int PaintPerFrame = 40;     // a late joiner paints a long voyage over a few frames, not in one hitch

    private readonly SyncList<Vector2> seen = new SyncList<Vector2>();

    private byte[] explored;
    private Texture2D exploredTex, landTex;
    private int painted;
    private bool exploredDirty;
    private readonly HashSet<RadarTarget> chartsPainted = new HashSet<RadarTarget>();
    private readonly Dictionary<BoatDeck, Vector2> lastCheck = new Dictionary<BoatDeck, Vector2>();
    private float nextDrop, nextChartCheck;

    public float Size => size;
    /// <summary>For the chart shader: the map's south-west corner (x, z), its size, and 1 / size.</summary>
    public Vector4 Rect => new Vector4(centre.x - size * 0.5f, centre.y - size * 0.5f, size, 1f / size);
    public Texture ExploredTexture { get { EnsureTextures(); return exploredTex; } }
    public Texture LandTexture { get { EnsureTextures(); return landTex; } }

    /// <summary>A world point on the map: 0..1 from the south-west corner (x = east, y = north).</summary>
    public Vector2 ToMap(Vector3 world) => new Vector2((world.x - centre.x) / size + 0.5f, (world.z - centre.y) / size + 0.5f);

    /// <summary>How explored a world point is on this PC: 0 = never seen, 1 = seen.</summary>
    public float ExploredAt(Vector3 world) => ExploredAt(new Vector2(world.x, world.z));

    private float ExploredAt(Vector2 worldXZ)
    {
        if (explored == null) return 0f;
        int res = exploredResolution;
        int x = Mathf.FloorToInt(((worldXZ.x - centre.x) / size + 0.5f) * res);
        int y = Mathf.FloorToInt(((worldXZ.y - centre.y) / size + 0.5f) * res);
        if (x < 0 || y < 0 || x >= res || y >= res) return 0f;
        return explored[y * res + x] / 255f;
    }

    private bool repaintPending;

    // A cleared list (a world save loading) means start the picture again, even if the new points arrive in the
    // same update as the clear.
    private void Awake() => seen.OnChange += (op, _, _, _, _) => { if (op == SyncListOperation.Clear) repaintPending = true; };

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        Instance = this;
    }

    /// <summary>Host only: the explored points for the world save.</summary>
    public List<Vector2> SavePoints() => new List<Vector2>(seen);

    /// <summary>Host: fill in a whole area of the map at once (a relit lighthouse shows its region): seen points
    /// over a box this many metres across (X, Z), round this centre. Already-seen water adds nothing.</summary>
    public void RevealArea(Vector3 centre, Vector2 across)
    {
        if (!IsServerStarted) return;
        float step = revealRadius * 1.2f;
        int added = 0;
        for (float x = -across.x * 0.5f; x <= across.x * 0.5f + 0.01f; x += step)
            for (float z = -across.y * 0.5f; z <= across.y * 0.5f + 0.01f; z += step)
            {
                var at = new Vector2(centre.x + x, centre.z + z);
                if (AlreadySeen(at)) continue;
                seen.Add(at);
                added++;
            }
        Debug.Log($"[CrewMap] Revealed an area {across.x:0} × {across.y:0} m ({added} new points).", this);
    }

    /// <summary>Host only: the explored points from a loaded world save (WorldSave).</summary>
    public void LoadSave(List<Vector2> points)
    {
        if (!IsServerInitialized) return;
        seen.Clear();
        lastCheck.Clear();
        if (points != null) foreach (Vector2 p in points) seen.Add(p);
    }

    public override void OnStopNetwork()
    {
        base.OnStopNetwork();
        if (Instance == this) Instance = null;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (exploredTex != null) Destroy(exploredTex);
        if (landTex != null) Destroy(landTex);
    }

    private void Update()
    {
        if (IsServerInitialized && Time.time >= nextDrop)
        {
            nextDrop = Time.time + 0.5f;
            DropPoints();
        }
        if (!IsClientInitialized && !IsServerInitialized) return;

        // Every PC: paint the points that arrived since last time, and any place newly on the crew's chart.
        if ((repaintPending || seen.Count < painted) && explored != null) Repaint();   // the list was cleared (a world load)
        repaintPending = false;
        int budget = PaintPerFrame;
        while (painted < seen.Count && budget-- > 0)
            PaintCircle(seen[painted++], revealRadius);
        if (Time.time >= nextChartCheck)
        {
            nextChartCheck = Time.time + 1f;
            PaintCharts();
        }
    }

    private void LateUpdate()
    {
        if (!exploredDirty || exploredTex == null) return;
        exploredDirty = false;
        exploredTex.SetPixelData(explored, 0);
        exploredTex.Apply(false, false);
    }

    // ============ Host: where has the boat been? ============
    private void DropPoints()
    {
        foreach (BoatDeck deck in BoatDeck.All)
        {
            if (deck == null) continue;
            Vector3 p = deck.transform.position;
            var at = new Vector2(p.x, p.z);
            if (lastCheck.TryGetValue(deck, out Vector2 last) && (at - last).sqrMagnitude < revealStep * revealStep) continue;
            lastCheck[deck] = at;
            if (!AlreadySeen(at)) seen.Add(at);   // sailing round known water adds nothing
        }
    }

    // True if a circle here would add nothing: its middle, halfway out and near its edge are all seen already.
    private bool AlreadySeen(Vector2 at)
    {
        EnsureTextures();
        if (ExploredAt(at) < 0.98f) return false;
        float[] rings = { revealRadius * 0.5f, revealRadius - EdgeSoftness };
        foreach (float r in rings)
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                if (ExploredAt(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r) < 0.98f) return false;
            }
        return true;
    }

    // ============ Every PC: the pictures ============
    private void EnsureTextures()
    {
        if (explored == null)
        {
            explored = new byte[exploredResolution * exploredResolution];
            exploredTex = new Texture2D(exploredResolution, exploredResolution, TextureFormat.R8, false, true)
            {
                name = "Crew Map Explored", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            exploredDirty = true;
        }
        if (landTex == null) BakeLand();
    }

    private void Repaint()
    {
        System.Array.Clear(explored, 0, explored.Length);
        painted = 0;
        chartsPainted.Clear();
        exploredDirty = true;
    }

    // Places on the crew's chart: their whole island shows, explored or not.
    private void PaintCharts()
    {
        foreach (RadarTarget t in RadarTarget.All)
        {
            if (t == null || chartsPainted.Contains(t) || !t.Visible) continue;
            if (t.Type != RadarTarget.Kind.Island && t.Type != RadarTarget.Kind.Harbour) continue;
            chartsPainted.Add(t);
            Vector3 c = t.Centre;
            PaintCircle(new Vector2(c.x, c.z), Mathf.Max(t.Radius * chartPadding, 30f));
        }
    }

    // A soft-edged disc of "seen" (each pixel keeps the brightest it has been, so the order things arrive never matters).
    private void PaintCircle(Vector2 world, float radius)
    {
        EnsureTextures();
        int res = exploredResolution;
        float perMetre = res / size;
        float cx = (world.x - centre.x + size * 0.5f) * perMetre, cy = (world.y - centre.y + size * 0.5f) * perMetre;
        float r = radius * perMetre, soft = Mathf.Max(1f, EdgeSoftness * perMetre);
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt(cx + r));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(res - 1, Mathf.CeilToInt(cy + r));
        for (int y = y0; y <= y1; y++)
        {
            float dy = y + 0.5f - cy;
            int row = y * res;
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx;
                float v = (r - Mathf.Sqrt(dx * dx + dy * dy)) / soft;
                if (v <= 0f) continue;
                byte b = v >= 1f ? (byte)255 : (byte)(v * 255f);
                if (b > explored[row + x]) explored[row + x] = b;
            }
        }
        exploredDirty = true;
    }

    // The islands' heights, read from every terrain in the scene: deep sea everywhere else.
    private void BakeLand()
    {
        int res = landResolution;
        var data = new byte[res * res];   // 0 = LandMin: the deep sea
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        float west = centre.x - size * 0.5f, south = centre.y - size * 0.5f, step = size / res;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position, ts = t.terrainData.size;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt((tp.x - west) / step)), ix1 = Mathf.Min(res - 1, Mathf.CeilToInt((tp.x + ts.x - west) / step));
            int iz0 = Mathf.Max(0, Mathf.FloorToInt((tp.z - south) / step)), iz1 = Mathf.Min(res - 1, Mathf.CeilToInt((tp.z + ts.z - south) / step));
            for (int iz = iz0; iz <= iz1; iz++)
            {
                float wz = south + (iz + 0.5f) * step;
                if (wz < tp.z || wz > tp.z + ts.z) continue;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float wx = west + (ix + 0.5f) * step;
                    if (wx < tp.x || wx > tp.x + ts.x) continue;
                    float h = t.SampleHeight(new Vector3(wx, 0f, wz)) + tp.y - sea;   // SampleHeight is from the terrain's own base
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01((h - LandMin) / LandRange) * 255f);
                    int i = iz * res + ix;
                    if (b > data[i]) data[i] = b;
                }
            }
        }
        // Islands made in Blender (Mistwood onwards) aren't terrains: they know their own heights.
        foreach (MeshIsland isle in MeshIsland.All)
        {
            Rect a = isle.Area;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt((a.xMin - west) / step)), ix1 = Mathf.Min(res - 1, Mathf.CeilToInt((a.xMax - west) / step));
            int iz0 = Mathf.Max(0, Mathf.FloorToInt((a.yMin - south) / step)), iz1 = Mathf.Min(res - 1, Mathf.CeilToInt((a.yMax - south) / step));
            for (int iz = iz0; iz <= iz1; iz++)
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    if (!isle.TryHeight(west + (ix + 0.5f) * step, south + (iz + 0.5f) * step, out float h)) continue;
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01((h - sea - LandMin) / LandRange) * 255f);
                    if (b > data[iz * res + ix]) data[iz * res + ix] = b;
                }
        }
        landTex = new Texture2D(res, res, TextureFormat.R8, false, true)
        {
            name = "Crew Map Land", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
        };
        landTex.SetPixelData(data, 0);
        landTex.Apply(false, true);   // never changes: drop the CPU copy
    }
}
