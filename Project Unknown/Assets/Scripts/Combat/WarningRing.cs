// Lanternwake - WarningRing
// A glowing ring lying on the ground: where an attack is about to land (Old Snapjaw's slam and burst, in amber) or a
// sand ripple / shockwave. It follows the shape of the ground. Looks only, on each PC.
// Placeholder: a proper ground decal / VFX can replace what Show() draws; nothing else needs to change.
using UnityEngine;

public class WarningRing : MonoBehaviour
{
    private const int Points = 48;
    private static readonly RaycastHit[] hits = new RaycastHit[8];

    private LineRenderer line;
    private Material mat;
    private Transform ignore;
    private readonly Vector3[] points = new Vector3[Points];

    /// <summary>A hidden ring. `ignore` = the creature drawing it (the ground under it is what counts, not its body).</summary>
    public static WarningRing Make(string name, Transform ignore)
    {
        var go = new GameObject(name);
        var ring = go.AddComponent<WarningRing>();
        ring.ignore = ignore;
        ring.line = go.AddComponent<LineRenderer>();
        ring.line.useWorldSpace = true;
        ring.line.loop = true;
        ring.line.positionCount = Points;
        ring.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.line.receiveShadows = false;
        ring.line.alignment = LineAlignment.TransformZ;   // lies flat (the object faces down)
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        // Black and glowing: the same colour in daylight, at night and in the fog.
        ring.mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ring.mat.SetColor("_BaseColor", Color.black);
        ring.mat.EnableKeyword("_EMISSION");
        ring.line.sharedMaterial = ring.mat;
        ring.line.enabled = false;
        return ring;
    }

    public void Show(Vector3 centre, float radius, Color colour, float width)
    {
        if (radius < 0.05f) { Hide(); return; }
        line.enabled = true;
        line.widthMultiplier = width;
        mat.SetColor("_EmissionColor", colour);
        for (int i = 0; i < Points; i++)
        {
            float a = i / (float)Points * Mathf.PI * 2f;
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            p.y = GroundY(p, centre.y);
            points[i] = p + Vector3.up * 0.06f;
        }
        line.SetPositions(points);
    }

    public void Hide()
    {
        if (line.enabled) line.enabled = false;
    }

    // The ground at this point (not players, items, or the creature itself); its own height if there's none.
    private float GroundY(Vector3 p, float fallback)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, fallback + 3f, p.z), Vector3.down, hits, 8f, HarpoonFlight.Mask,
                                        QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = fallback;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].distance >= best) continue;
            if (ignore != null && hits[i].collider.transform.IsChildOf(ignore)) continue;
            if (hits[i].collider.GetComponentInParent<Creature>() != null) continue;
            if (hits[i].collider.GetComponentInParent<CoralPillar>() != null) continue;   // the ring runs round their feet
            best = hits[i].distance;
            y = hits[i].point.y;
        }
        return y;
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}
