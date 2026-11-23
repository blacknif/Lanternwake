// Lanternwake - RadarTarget
// Something the boat's radar can show: an island (on a terrain: its middle and size come from the terrain), the home
// harbour, and later wrecks and creatures. Places only show once they're on the crew's chart (CrewChart: Driftwood
// Harbour from the start, others bought as Locations in a shop). Lanternwake → Boat → Add Radar Next To Helm puts one
// on every island terrain.
using System.Collections.Generic;
using UnityEngine;

public class RadarTarget : MonoBehaviour
{
    public enum Kind { Island, Harbour, Wreck, Creature }

    [SerializeField] private Kind kind = Kind.Island;
    [Tooltip("Shown only once this place is on the crew's chart (the name a shop's Location card uses, e.g. Coral Steps). " +
             "Empty = always shown.")]
    [SerializeField] private string chartName;
    [Tooltip("Its size on the radar: radius in metres. 0 on a terrain = the island's own size; 0 otherwise = a small dot.")]
    [SerializeField, Min(0f)] private float radius;

    private static readonly List<RadarTarget> all = new List<RadarTarget>();
    public static IReadOnlyList<RadarTarget> All => all;

    private Vector3 centreOffset;   // from this object's position to the middle (a terrain's pivot is its corner)

    public Kind Type => kind;
    public string ChartName => chartName;   // also its name on the map table
    public float Radius => radius;
    public Vector3 Centre => transform.position + centreOffset;
    public bool Visible => string.IsNullOrEmpty(chartName) || (CrewChart.Instance != null && CrewChart.Instance.Knows(chartName));

    public Color Colour => kind switch
    {
        Kind.Harbour => new Color32(0xF5, 0xA6, 0x23, 0xFF),   // lantern amber: home
        Kind.Wreck => new Color32(0x9F, 0xB3, 0xC2, 0xFF),
        Kind.Creature => new Color32(0xE0, 0x50, 0x3F, 0xFF),
        _ => new Color32(0xE9, 0xD8, 0xA6, 0xFF),             // sand
    };

    private void Awake()
    {
        if (TryGetComponent(out Terrain terrain) && terrain.terrainData != null)
        {
            Vector3 size = terrain.terrainData.size;
            centreOffset = new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);   // Island Maker puts the island in the tile's middle
            if (radius <= 0f) radius = size.x * 0.31f;                       // ...about this big (its land radius)
        }
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);
}
