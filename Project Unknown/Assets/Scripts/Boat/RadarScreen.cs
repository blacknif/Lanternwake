// Lanternwake - RadarScreen
// The boat's radar (week 6). Every PC draws its own from things it already knows, so nothing is sent: where the boat
// is and which way it points, the places on the crew's chart (RadarTarget + CrewChart), and the crewmates (their crew
// colour). The bow is always up. A sweep turns every few seconds; each dot lights up as the sweep passes and fades until
// the next pass. Range 100–1000 m (scroll at the helm while looking at it with Tab; it glides to the new range), shrinking
// to half in the open-sea Fog (FogLayer). The picture itself is the Radar Screen
// shader on this quad. Lanternwake → Boat → Add Radar Next To Helm builds a placeholder console with one.
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class RadarScreen : MonoBehaviour
{
    [Tooltip("The boat: the middle of the screen, and which way is up (its bow). Found from the parents if empty.")]
    [SerializeField] private Transform boat;
    [Tooltip("Optional: the little dish that turns with the sweep.")]
    [SerializeField] private Transform dish;
    [Tooltip("Closest and furthest range you can scroll to at the helm (Tab to look at it), in clear weather (m).")]
    [SerializeField] private float minRange = 100f, maxRange = 1000f;
    [Tooltip("The range it starts on (m).")]
    [SerializeField] private float startRange = 300f;
    [Tooltip("Each scroll notch multiplies or divides the range by this.")]
    [SerializeField, Range(1.05f, 2f)] private float zoomStep = 1.3f;
    [Tooltip("How quickly the screen glides to a new range (higher = snappier).")]
    [SerializeField, Range(1f, 20f)] private float zoomSpeed = 6f;
    [Tooltip("Optional: shows the range under the screen (\"300 m\").")]
    [SerializeField] private TextMeshPro rangeLabel;
    [Tooltip("Share of the range lost in the full Fog (0.5 = half).")]
    [SerializeField, Range(0f, 0.9f)] private float fogShrink = 0.5f;
    [Tooltip("Seconds for one turn of the sweep.")]
    [SerializeField, Min(0.5f)] private float sweepSeconds = 3f;
    [Tooltip("Size of the boat and crewmate dots (share of the screen's half-width).")]
    [SerializeField, Range(0.005f, 0.08f)] private float dotSize = 0.018f;
    [Tooltip("Islands are drawn this share of their real size (smaller = neater dots), and never bigger than Island Max.")]
    [SerializeField, Range(0.1f, 1f)] private float islandScale = 0.5f;
    [SerializeField, Range(0.02f, 0.4f)] private float islandMax = 0.14f;
    [Tooltip("How dim a dot gets just before the sweep comes round again (0 = gone, 1 = never fades).")]
    [SerializeField, Range(0f, 1f)] private float fadeTo = 0.2f;

    private const int MaxBlips = 24;   // the shader's limit
    private static readonly int SweepId = Shader.PropertyToID("_SweepAngle");
    private static readonly int CountId = Shader.PropertyToID("_BlipCount");
    private static readonly int BlipsId = Shader.PropertyToID("_Blips");
    private static readonly int ColoursId = Shader.PropertyToID("_BlipColours");
    private static readonly Color BoatColour = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
    private static readonly Color SensedColour = new Color32(0xF5, 0xA6, 0x23, 0xFF);

    private readonly Vector4[] blips = new Vector4[MaxBlips];
    private readonly Vector4[] colours = new Vector4[MaxBlips];
    private readonly List<PlayerIdentity> crew = new List<PlayerIdentity>();
    private MaterialPropertyBlock block;
    private Renderer screen;
    private FogLayer fog;
    private Quaternion dishRest;
    private float sweep, nextCrewScan;
    private int count;

    private void Awake()
    {
        screen = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        if (boat == null)
        {
            BoatDeck deck = GetComponentInParent<BoatDeck>();
            boat = deck != null ? deck.transform : transform.root;
        }
        if (dish != null) dishRest = dish.localRotation;
        WorldFonts.Use(rangeLabel);
    }

    /// <summary>Step the range: +1 = see further, -1 = closer in.</summary>
    public void Zoom(int step)
    {
        if (targetRange <= 0f) targetRange = startRange;
        targetRange = Mathf.Clamp(targetRange * Mathf.Pow(zoomStep, step), minRange, maxRange);
    }

    private float targetRange, shownRange;   // where the scroll wheel wants it, and where the screen is on its way
    private string shownLabel;

    // Glides towards the wanted range, evenly in "zoom" (so 100→200 feels like 500→1000), instead of jumping.
    private float Range()
    {
        if (targetRange <= 0f) targetRange = Mathf.Clamp(startRange, minRange, maxRange);
        if (shownRange <= 0f) shownRange = targetRange;
        float k = 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime);
        shownRange = Mathf.Exp(Mathf.Lerp(Mathf.Log(shownRange), Mathf.Log(targetRange), k));
        return shownRange;
    }

    private void LateUpdate()
    {
        sweep = Mathf.Repeat(sweep + Mathf.PI * 2f * Time.deltaTime / sweepSeconds, Mathf.PI * 2f);
        if (dish != null) dish.localRotation = dishRest * Quaternion.Euler(0f, sweep * Mathf.Rad2Deg, 0f);

        if (fog == null) fog = FindAnyObjectByType<FogLayer>();
        float seen = Range() * (1f - fogShrink * (fog != null ? fog.Amount : 0f));
        if (rangeLabel != null)
        {
            string label = $"{Mathf.Round(seen / 10f) * 10f:0} m";
            if (label != shownLabel) { shownLabel = label; rangeLabel.text = label; }
        }
        Quaternion heading = Quaternion.Euler(0f, boat.eulerAngles.y, 0f);   // bow up, ignoring the boat's rocking

        count = 0;
        Add(Vector2.zero, dotSize * 1.15f, BoatColour, 1f);   // you: the middle

        foreach (RadarTarget t in RadarTarget.All)
        {
            if (t == null || !t.Visible) continue;
            Vector2 p = OnScreen(t.Centre, heading, seen);
            float size = Mathf.Clamp(t.Radius * islandScale / seen, dotSize, islandMax);
            if (p.magnitude - size > 1f) continue;   // beyond the range
            Add(p, size, t.Colour, Brightness(p));
        }

        // Route Plotting (Bearing, from the Shallows relit on): the goal as a teal dot; beyond the range it sits on the
        // rim, pointing the way.
        if (StoryGoal.RoutePlotting && StoryGoal.TryGetGoal(out Vector3 goal))
        {
            Vector2 at = OnScreen(goal, heading, seen);
            if (at.magnitude > 0.92f) at = at.normalized * 0.92f;
            Add(at, dotSize * 0.9f, new Color32(0x4F, 0xC1, 0xB6, 0xFF), 1f);
        }

        // The newest place on the chart, for 2 minutes and until someone gets there: beyond the range, an amber arrow on
        // the rim pointing the way (in range, its own dot shows where it is).
        string newest = CrewChart.NewestPlace;
        if (CrewChart.Instance != null && newest != null && Time.time - CrewChart.NewestAt < NewPlaceArrowSeconds &&
            CrewChart.Instance.Unvisited(newest))
        {
            RadarTarget target = CrewChart.Target(newest);
            if (target != null)
            {
                Vector2 at = OnScreen(target.Centre, heading, seen);
                if (at.magnitude > 0.85f) Add(at.normalized * 0.87f, dotSize * 4f, SensedColour, 0.75f + 0.25f * Mathf.Sin(Time.time * 4f), Arrow);
            }
        }

        // Places Bearing has felt nearby: a softly pulsing amber "?" near each (on the rim when beyond the range).
        if (CrewChart.Instance != null)
            foreach (PointOfInterest place in PointOfInterest.All)
            {
                if (place == null || !place.Sensed) continue;
                Vector2 at = OnScreen(place.HintSpot, heading, seen);
                if (at.magnitude > 0.9f) at = at.normalized * 0.9f;
                Add(at, dotSize * 5f, SensedColour, 0.75f + 0.25f * Mathf.Sin(Time.time * 3f), Question);
            }

        if (Time.time >= nextCrewScan)   // crewmates come and go: look again every second
        {
            nextCrewScan = Time.time + 1f;
            crew.Clear();
            crew.AddRange(FindObjectsByType<PlayerIdentity>(FindObjectsSortMode.None));
        }
        PlayerInteractor me = PlayerInteractor.Local;
        foreach (PlayerIdentity p in crew)
        {
            if (p == null || (me != null && p.NetworkObject == me.NetworkObject)) continue;   // not yourself
            Vector2 at = OnScreen(p.transform.position, heading, seen);
            if (at.magnitude > 1f) continue;
            Add(at, dotSize, CrewColours.Swatch[p.CrewColour], Brightness(at));
        }

        for (int i = count; i < MaxBlips; i++) blips[i] = Vector4.zero;
        screen.GetPropertyBlock(block);
        block.SetFloat(SweepId, sweep);
        block.SetFloat(CountId, count);
        block.SetVectorArray(BlipsId, blips);
        block.SetVectorArray(ColoursId, colours);
        screen.SetPropertyBlock(block);
    }

    // World position → the screen (-1..1, bow up), relative to the boat.
    private Vector2 OnScreen(Vector3 world, Quaternion heading, float seen)
    {
        Vector3 local = Quaternion.Inverse(heading) * (world - boat.position);
        return new Vector2(local.x, local.z) / seen;
    }

    // Bright as the sweep passes, then fading until it comes round again.
    private float Brightness(Vector2 p)
    {
        float angle = Mathf.Atan2(p.x, p.y);   // 0 = up, clockwise (the sweep's way round)
        float behind = Mathf.Repeat(sweep - angle, Mathf.PI * 2f);
        return Mathf.Lerp(1f, fadeTo, behind / (Mathf.PI * 2f));
    }

    // shape 1 = a dot, 2 = a "?" (size = its height), 3 = an arrow: the shader reads it from the colour's 4th number.
    private const float Dot = 1f, Question = 2f, Arrow = 3f;   // 3 = a triangle pointing out from the middle
    private const float NewPlaceArrowSeconds = 120f;

    private void Add(Vector2 p, float size, Color colour, float brightness, float shape = Dot)
    {
        if (count >= MaxBlips) return;
        blips[count] = new Vector4(p.x, p.y, size, brightness);
        Color linear = colour.linear;   // passed as plain numbers, so convert from sRGB ourselves (the project is Linear)
        colours[count] = new Vector4(linear.r, linear.g, linear.b, shape);
        count++;
    }
}
