// Lanternwake - PlayerFootsteps
// Footsteps, swim strokes and splashes for every player, worked out on each PC from how the player moves (no network
// messages): a step every stride while on the ground, its sound from what's underfoot (terrain sand / grass / rock,
// anything else, like the deck, the dock and floors, is wood), strokes while swimming, a splash on landing in the sea.
// Movement is measured relative to what you stand on, so standing on a sailing boat makes no steps.
// PlayerMovement adds it to every player. Sounds by name through Sfx (step_wood, step_sand, step_grass, step_rock,
// swim, splash_small, splash_big).
using UnityEngine;

public class PlayerFootsteps : MonoBehaviour
{
    private const float Stride = 1.9f, SwimStride = 2.4f;
    private const float StepVolume = 0.45f, StepRange = 16f;

    private Transform ground;          // what we stood on last frame (null = nothing / water)
    private Vector3 groundLocal;       // our position in its space
    private float walked;
    private bool wasInWater;
    private Vector3 lastPos;
    private float fallSpeed;

    private void Start() => lastPos = transform.position;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 pos = transform.position;
        fallSpeed = Mathf.Lerp(fallSpeed, (pos.y - lastPos.y) / dt, 0.5f);
        lastPos = pos;

        // In the sea? Feet a body's length under the waves = swimming.
        float depth = Ocean.Instance != null ? Ocean.Instance.GetHeight(pos) - pos.y : -10f;
        bool inWater = depth > 1.0f;
        if (inWater && !wasInWater)
            Sfx.Play(fallSpeed < -4f ? "splash_big" : "splash_small", pos + Vector3.up * 1f, 0.7f, 25f);
        wasInWater = inWater;

        Transform under = null;
        RaycastHit hit = default;
        if (!inWater && Physics.Raycast(pos + Vector3.up * 0.4f, Vector3.down, out hit, 0.7f, ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore))
            under = hit.transform;

        // Distance moved over what we stand on (a moving deck doesn't count as walking).
        float moved = 0f;
        if (under != null && under == ground) moved = Flat(pos - under.TransformPoint(groundLocal)).magnitude;
        else if (inWater && ground == null) moved = Flat(pos - previousWater).magnitude;
        ground = under;
        if (under != null) groundLocal = under.InverseTransformPoint(pos);
        previousWater = pos;
        if (moved > 1.5f) moved = 0f;   // a teleport or a respawn, not a step

        if (under == null && !inWater) { walked = Stride * 0.6f; return; }   // in the air: the landing comes soon after
        walked += moved;
        if (inWater)
        {
            if (walked >= SwimStride) { walked = 0f; Sfx.Play("swim", pos + Vector3.up * 1.2f, 0.4f, 14f); }
        }
        else if (walked >= Stride)
        {
            walked = 0f;
            Sfx.Play("step_" + Surface(hit), hit.point, StepVolume, StepRange, 0.08f);
        }
    }

    private Vector3 previousWater;

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // What's underfoot: the terrain's strongest layer at that spot (by its name), or wood for anything built.
    private static string Surface(RaycastHit hit)
    {
        if (!(hit.collider is TerrainCollider)) return "wood";
        Terrain t = hit.collider.GetComponent<Terrain>();
        TerrainData d = t != null ? t.terrainData : null;
        if (d == null || d.alphamapLayers == 0) return "sand";
        Vector3 local = hit.point - t.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / d.size.x * d.alphamapWidth), 0, d.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / d.size.z * d.alphamapHeight), 0, d.alphamapHeight - 1);
        float[,,] mix = d.GetAlphamaps(x, z, 1, 1);
        int best = 0;
        for (int i = 1; i < d.alphamapLayers; i++) if (mix[0, 0, i] > mix[0, 0, best]) best = i;
        string name = d.terrainLayers != null && best < d.terrainLayers.Length && d.terrainLayers[best] != null
            ? d.terrainLayers[best].name.ToLowerInvariant() : "";
        return name.Contains("grass") ? "grass" : name.Contains("rock") ? "rock" : "sand";   // sand, seabed, anything else
    }
}
