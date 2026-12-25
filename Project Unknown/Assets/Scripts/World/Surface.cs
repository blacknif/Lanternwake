// Lanternwake - Surface
// What something is made of, for bullet impacts and footsteps. Worked out by itself: terrain by the paint at that spot,
// ground made in Blender by its own list (MeshIsland), living things as creatures, everything else by the words in its name or material. If it guesses wrong, put this
// component on the object (or its parent) and pick the right Kind.
using UnityEngine;

public enum SurfaceKind { Rock, Wood, Sand, Grass, Water, Creature }

public class Surface : MonoBehaviour
{
    [Tooltip("What this object and everything under it is made of.")]
    [SerializeField] private SurfaceKind kind = SurfaceKind.Wood;

    private static readonly string[] RockWords = { "rock", "stone", "coral", "cliff", "boulder", "pillar" };
    private static readonly string[] SandWords = { "sand" };
    private static readonly string[] WoodWords = { "wood", "plank", "dock", "crate", "barrel", "shop", "store", "wreck", "door",
                                                   "sign", "post", "bollard", "chest", "palm", "tree", "trunk", "mast", "hut" };

    /// <summary>What was hit.</summary>
    public static SurfaceKind Of(RaycastHit hit)
    {
        Surface set = hit.collider.GetComponentInParent<Surface>();
        if (set != null) return set.kind;
        if (hit.collider is TerrainCollider) return OfTerrain(hit);
        if (IsIslandGround(hit, out MeshIsland isle)) return isle.KindAt(hit.point);
        if (hit.collider.GetComponentInParent<IDamageable>() != null) return SurfaceKind.Creature;

        // Its own name and material first, then the two objects above it (a collider is often a plain "Mesh" child).
        Transform t = hit.collider.transform;
        if (hit.collider.TryGetComponent(out Renderer look) && look.sharedMaterial != null && Guess(look.sharedMaterial.name, out SurfaceKind kind)) return kind;
        for (int up = 0; up < 3 && t != null; up++, t = t.parent)
            if (Guess(t.name, out kind)) return kind;
        return SurfaceKind.Rock;
    }

    /// <summary>Is this the ground of an island made in Blender? (Its tiles sit under an object called Ground.)</summary>
    public static bool IsIslandGround(RaycastHit hit, out MeshIsland isle)
    {
        isle = null;
        Transform t = hit.collider.transform.parent;
        return t != null && t.name == "Ground" && t.parent != null && t.parent.TryGetComponent(out isle);
    }

    /// <summary>The terrain's strongest paint at that spot, by the layer's name. Sand for seabed and anything else.</summary>
    public static SurfaceKind OfTerrain(RaycastHit hit)
    {
        Terrain t = hit.collider.GetComponent<Terrain>();
        TerrainData d = t != null ? t.terrainData : null;
        if (d == null || d.alphamapLayers == 0) return SurfaceKind.Sand;
        Vector3 local = hit.point - t.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / d.size.x * d.alphamapWidth), 0, d.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / d.size.z * d.alphamapHeight), 0, d.alphamapHeight - 1);
        float[,,] mix = d.GetAlphamaps(x, z, 1, 1);
        int best = 0;
        for (int i = 1; i < d.alphamapLayers; i++) if (mix[0, 0, i] > mix[0, 0, best]) best = i;
        string name = d.terrainLayers != null && best < d.terrainLayers.Length && d.terrainLayers[best] != null
            ? d.terrainLayers[best].name.ToLowerInvariant() : "";
        return name.Contains("grass") ? SurfaceKind.Grass : name.Contains("rock") ? SurfaceKind.Rock : SurfaceKind.Sand;
    }

    private static bool Guess(string name, out SurfaceKind kind)
    {
        kind = SurfaceKind.Rock;
        if (Has(name, RockWords)) return true;
        kind = SurfaceKind.Sand;
        if (Has(name, SandWords)) return true;
        kind = SurfaceKind.Wood;
        return Has(name, WoodWords);
    }

    private static bool Has(string name, string[] words)
    {
        foreach (string w in words) if (name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}
