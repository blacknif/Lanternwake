// Lanternwake - MapTable
// The chart table in the wheelhouse (week 6). Its paper shows the crew's map (CrewMap): the sea the boat has sailed
// fills in, islands appear with their coastlines and hills, places on the crew's chart are named, docks are marked,
// and the boat (an amber arrow pointing where it's heading) and crewmates away from it (dots in their colour) are
// drawn on top. North is the top of the paper, which points to the bow. E: lean over it (your view goes straight down
// onto the paper, the hotbar and your item go away); E again steps back.
// Every PC draws its own picture into a texture on the paper (the Sea Chart shader), lit like the rest of the boat, so
// the little lamp above it matters at night. Nothing here is sent: only CrewMap's explored points travel.
// A place added since anyone last leaned over it makes the table glow amber (a soft pulsing light above the paper), and
// places nobody has been to yet pulse on the paper.
// Lanternwake → Boat → Add Map Table builds a placeholder table with one.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class MapTable : MonoBehaviour, IInteractable
{
    [Tooltip("The paper: a quad lying face up on the table, its top edge towards the bow. Its scale is the paper size.")]
    [SerializeField] private Renderer paper;
    [Tooltip("Draws the map picture (material made from Lanternwake/Sea Chart).")]
    [SerializeField] private Material chartMaterial;
    [Tooltip("The boat (its arrow on the map). Found from the parents if empty.")]
    [SerializeField] private Transform boat;
    [Tooltip("The map picture, pixels across.")]
    [SerializeField] private int pictureSize = 1024;
    [Tooltip("Only redraw while your camera is this close (m): nobody sees the details from further away.")]
    [SerializeField, Min(1f)] private float redrawDistance = 15f;
    [Tooltip("Leaning over: the paper fills this share of the screen's height.")]
    [SerializeField, Range(0.5f, 1f)] private float viewFill = 0.9f;
    [Tooltip("Crewmates further than this from the boat get a dot (closer ones are aboard, under the boat's arrow).")]
    [SerializeField, Min(0f)] private float crewAwayDistance = 25f;

    private const int MaxMarks = 16;   // the shader's limit
    private static readonly int LandId = Shader.PropertyToID("_LandTex");
    private static readonly int ExploredId = Shader.PropertyToID("_ExploredTex");
    private static readonly int RectId = Shader.PropertyToID("_MapRect");
    private static readonly int BoatId = Shader.PropertyToID("_BoatMark");
    private static readonly int MarkCountId = Shader.PropertyToID("_MarkCount");
    private static readonly int MarksId = Shader.PropertyToID("_Marks");
    private static readonly int MarkColoursId = Shader.PropertyToID("_MarkColours");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly Color Ink = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private static readonly Color DockColour = new Color32(0xF5, 0xA6, 0x23, 0xFF);
    private static readonly Color GoalColour = new Color32(0x4F, 0xC1, 0xB6, 0xFF), Paper = new Color32(0xF4, 0xEF, 0xE4, 0xFF);

    private RenderTexture picture;
    private CommandBuffer draw;
    private MaterialPropertyBlock props;
    private readonly Vector4[] marks = new Vector4[MaxMarks];
    private readonly Vector4[] markColours = new Vector4[MaxMarks];
    private int markCount;
    private readonly List<PlayerIdentity> crew = new List<PlayerIdentity>();
    private float nextCrewScan, nextLabels;
    private bool drawnOnce;

    // Place names on the paper (TextMeshPro just above it, the same way up as the map).
    private Transform labelRoot;
    private readonly Dictionary<RadarTarget, TextMeshPro> labels = new Dictionary<RadarTarget, TextMeshPro>();

    // Reading it (your own PC only).
    private PlayerInteractor reader;
    private int startFrame, stopFrame = -1;

    private float PaperSize => paper != null ? paper.transform.lossyScale.x : 0.5f;

    private void Awake()
    {
        if (boat == null)
        {
            BoatDeck deck = GetComponentInParent<BoatDeck>();
            boat = deck != null ? deck.transform : transform.root;
        }
        props = new MaterialPropertyBlock();
    }

    private void OnDisable()
    {
        if (reader != null) StopReading();
    }

    private void OnDestroy()
    {
        if (picture != null) { picture.Release(); Destroy(picture); }
        draw?.Release();
    }

    // ============ IInteractable (your own PC) ============
    public bool CanInteract(PlayerInteractor who) => reader == null;
    public string GetPrompt(PlayerInteractor who) => "Read map";

    public void Interact(PlayerInteractor who)
    {
        // Not the frame you stepped back with E: the same E press would sit you straight back down.
        if (reader != null || who == null || Time.frameCount == stopFrame || paper == null) return;
        reader = who;
        if (CrewChart.Instance != null) CrewChart.Instance.MarkRead();
        startFrame = Time.frameCount;   // the E that leaned you over mustn't also step you back
        who.Busy = true;
        GameHud.SetPrompt(null, false);
        GameHud.SetHotbarHidden(true);
        who.Movement.SetMovementLocked(true, atHelm: false);   // stand still; the boat still carries you
        who.Movement.SetViewFocus(paper.transform, ViewDistance(who));
    }

    private void StopReading()
    {
        PlayerInteractor who = reader;
        reader = null;
        stopFrame = Time.frameCount;
        if (who == null) return;
        who.Movement.SetViewFocus(null, 0f);
        who.Movement.SetMovementLocked(false);
        who.Busy = false;
        GameHud.SetHotbarHidden(false);
    }

    // How far above the paper your view goes so the paper fills View Fill of the screen's height.
    private float ViewDistance(PlayerInteractor who)
    {
        Camera cam = who.GetComponentInChildren<Camera>(true);
        float fov = cam != null ? cam.fieldOfView : 60f;
        return PaperSize * 0.5f / viewFill / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
    }

    private Light glow;

    // Something new on the chart: a soft amber light over the paper, breathing, until someone looks.
    private void UpdateGlow()
    {
        bool want = CrewChart.Instance != null && CrewChart.Instance.Unread && paper != null;
        if (want && glow == null)
        {
            var go = new GameObject("NewPlaceGlow");
            go.transform.SetParent(paper.transform.parent, false);
            go.transform.position = paper.transform.position + Vector3.up * 0.45f;
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = DockColour;
            glow.range = 2.5f;
            glow.shadows = LightShadows.None;
        }
        if (glow == null) return;
        glow.enabled = want;
        if (want) glow.intensity = 1.2f + 0.8f * Mathf.Sin(Time.time * 2.5f);
    }

    private void Update()
    {
        UpdateGlow();
        if (reader == null) return;
        if (reader.Movement == null) { reader = null; return; }
        Keyboard kb = Keyboard.current;
        bool stepBack = kb != null && Keybinds.Pressed(Bind.Interact) && Time.frameCount > startFrame && !reader.Movement.InUIMode;
        bool tooFar = (reader.transform.position - transform.position).sqrMagnitude > 9f;   // something moved you away
        if (stepBack || tooFar) StopReading();
    }

    // ============ The picture (every PC) ============
    private void LateUpdate()
    {
        if (paper == null || chartMaterial == null) return;
        Camera cam = Camera.main;
        bool near = cam != null && (cam.transform.position - paper.transform.position).sqrMagnitude < redrawDistance * redrawDistance;
        if (drawnOnce && !near && reader == null) return;
        CrewMap map = CrewMap.Instance;
        if (map == null) return;   // not in a game yet
        EnsurePicture();

        GatherMarks(map);
        if (Time.time >= nextLabels) { nextLabels = Time.time + 0.5f; UpdateLabels(map); }

        Vector2 at = map.ToMap(boat.position);
        Vector3 f = Vector3.ProjectOnPlane(boat.forward, Vector3.up);
        Vector2 heading = f.sqrMagnitude > 1e-4f ? new Vector2(f.x, f.z).normalized : Vector2.up;   // map x = east, y = north

        props.SetTexture(LandId, map.LandTexture);
        props.SetTexture(ExploredId, map.ExploredTexture);
        props.SetVector(RectId, map.Rect);
        props.SetVector(BoatId, new Vector4(at.x, at.y, heading.x, heading.y));
        props.SetFloat(MarkCountId, markCount);
        props.SetVectorArray(MarksId, marks);
        props.SetVectorArray(MarkColoursId, markColours);

        draw.Clear();
        draw.SetRenderTarget(picture);
        draw.DrawProcedural(Matrix4x4.identity, chartMaterial, 0, MeshTopology.Triangles, 3, 1, props);   // one full-screen triangle
        draw.GenerateMips(picture);
        Graphics.ExecuteCommandBuffer(draw);
        drawnOnce = true;
    }

    private void EnsurePicture()
    {
        if (picture != null) return;
        picture = new RenderTexture(pictureSize, pictureSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "Map Table", useMipMap = true, autoGenerateMips = false,
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
        };
        picture.Create();
        draw = new CommandBuffer { name = "Map Table" };
        Material paperMat = paper.material;   // this paper's own copy, showing this PC's picture
        paperMat.SetTexture(BaseMapId, picture);
        paperMat.SetTexture(MainTexId, picture);
    }

    // Docks you've seen (amber), then crewmates away from the boat (their colour).
    private void GatherMarks(CrewMap map)
    {
        markCount = 0;
        float unit = 1f / map.Size;   // map units per metre
        foreach (Dock dock in Dock.All)
            if (dock != null && map.ExploredAt(dock.transform.position) > 0.5f)
                AddMark(map.ToMap(dock.transform.position), Mathf.Max(0.006f, 12f * unit), DockColour, 1f);

        // Bearing's goal: a teal target where the crew should head next; once it has Route Plotting (the Shallows
        // relit), a dotted teal route from the boat to it too.
        if (StoryGoal.TryGetGoal(out Vector3 goal))
        {
            Vector2 to = map.ToMap(goal), from = map.ToMap(boat.position);
            if (StoryGoal.RoutePlotting)
            {
                const int Dots = 7;
                float gap = Vector2.Distance(from, to);
                for (int i = 1; i <= Dots && gap > 0.04f; i++)
                    AddMark(Vector2.Lerp(from, to, i / (Dots + 1f)), 0.0045f, GoalColour, 0f);
            }
            AddMark(to, 0.018f, GoalColour, 0f);
            AddMark(to, 0.007f, Paper, 0f);
        }

        // New places nobody has been to yet: an amber dot breathing under the name.
        if (CrewChart.Instance != null)
            foreach (RadarTarget t in RadarTarget.All)
                if (t != null && t.Visible && CrewChart.Instance.Unvisited(t.ChartName))
                    AddMark(map.ToMap(t.Centre), 0.016f + 0.008f * Mathf.Sin(Time.time * 3f), DockColour, 0f);

        // Places Bearing has felt nearby: an amber "?" near each, until it's found.
        foreach (PointOfInterest place in PointOfInterest.All)
            if (place != null && place.Sensed) AddMark(map.ToMap(place.HintSpot), 0.045f, DockColour, 2f);

        if (Time.time >= nextCrewScan)   // crewmates come and go: look again every second
        {
            nextCrewScan = Time.time + 1f;
            crew.Clear();
            crew.AddRange(FindObjectsByType<PlayerIdentity>(FindObjectsSortMode.None));
        }
        foreach (PlayerIdentity p in crew)
        {
            if (p == null || (p.transform.position - boat.position).sqrMagnitude < crewAwayDistance * crewAwayDistance) continue;
            AddMark(map.ToMap(p.transform.position), 0.008f, CrewColours.Swatch[p.CrewColour], 0f);
        }
        for (int i = markCount; i < MaxMarks; i++) marks[i] = Vector4.zero;
    }

    // kind 0 = round dot, 1 = small square (a dock), 2 = a "?" (a place Bearing felt; size = its height).
    private void AddMark(Vector2 at, float size, Color colour, float kind)
    {
        if (markCount >= MaxMarks) return;
        marks[markCount] = new Vector4(at.x, at.y, size, kind);
        Color linear = colour.linear;   // passed as plain numbers, so convert from sRGB ourselves (the project is Linear)
        markColours[markCount] = new Vector4(linear.r, linear.g, linear.b, 1f);
        markCount++;
    }

    // ============ Place names ============
    private void UpdateLabels(CrewMap map)
    {
        if (labelRoot == null)
        {
            // Beside the paper (not under it: the paper's scale would squash the text), lying the same way.
            labelRoot = new GameObject("MapLabels").transform;
            labelRoot.SetParent(paper.transform.parent, false);
            labelRoot.localPosition = paper.transform.localPosition;
            labelRoot.localRotation = paper.transform.localRotation;
            MakeLabel("N", new Vector2(0.11f, 0.205f), 0.022f);   // over the compass rose the shader draws
        }
        foreach (RadarTarget t in RadarTarget.All)
        {
            if (t == null || t.Type == RadarTarget.Kind.Creature) continue;   // islands, the harbour, wrecks
            bool show = t.Visible && !string.IsNullOrEmpty(t.ChartName);
            labels.TryGetValue(t, out TextMeshPro label);
            if (!show) { if (label != null) label.gameObject.SetActive(false); continue; }
            Vector2 at = map.ToMap(t.Centre) - new Vector2(0f, t.Radius * 1.05f / map.Size);   // just south of the island
            at = new Vector2(Mathf.Clamp(at.x, 0.12f, 0.88f), Mathf.Clamp(at.y, 0.06f, 0.94f));
            if (label == null) labels[t] = label = MakeLabel(t.ChartName.ToUpperInvariant(), at, 0.016f);
            label.gameObject.SetActive(true);
            label.transform.localPosition = new Vector3((at.x - 0.5f) * PaperSize, (at.y - 0.5f) * PaperSize, -0.0015f);
        }
    }

    private TextMeshPro MakeLabel(string text, Vector2 at, float height)
    {
        var go = new GameObject("Label " + text);
        go.transform.SetParent(labelRoot, false);
        go.transform.localPosition = new Vector3((at.x - 0.5f) * PaperSize, (at.y - 0.5f) * PaperSize, -0.0015f);   // just above the paper
        var label = go.AddComponent<TextMeshPro>();   // faces along -Z, like the paper quad: readable from above
        WorldFonts.Use(label);
        label.rectTransform.sizeDelta = new Vector2(PaperSize * 0.4f, height);
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.02f;
        label.fontSizeMax = 0.3f;
        label.color = new Color(Ink.r, Ink.g, Ink.b, 0.85f);
        label.text = text;
        return label;
    }
}
