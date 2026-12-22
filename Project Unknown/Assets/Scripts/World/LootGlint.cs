// Lanternwake - LootGlint
// A washed-up item catches the light now and then: a quick bright twinkle on top of it every few seconds, so you can
// spot it on the sand from the boat. Looks only, on each PC (WorldItem adds it to washed-up items).
// Placeholder: a small glowing ball and a light; a proper sparkle VFX can replace Twinkle() later.
using UnityEngine;

public class LootGlint : MonoBehaviour
{
    private const float TwinkleSeconds = 0.4f;
    private static Mesh ball;
    private static Material bright;

    private Transform spark;
    private Light shine;
    private float nextAt, startedAt = -10f;

    private void Start()
    {
        if (ball == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            bright = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            bright.SetColor("_BaseColor", Color.white);
            bright.EnableKeyword("_EMISSION");
            bright.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.8f) * 8f);   // bright enough to bloom from afar
        }
        var go = new GameObject("Glint");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = ball;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = bright;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        spark = go.transform;
        spark.localScale = Vector3.zero;
        shine = go.AddComponent<Light>();
        shine.type = LightType.Point;
        shine.range = 3f;
        shine.color = new Color(1f, 0.93f, 0.8f);
        shine.shadows = LightShadows.None;
        shine.enabled = false;
        nextAt = Time.time + Random.Range(0.5f, 3f);
    }

    // Switched off when its item is reused for something that didn't wash up (WorldItem): the spark goes too.
    private void OnDisable() { if (spark != null) spark.gameObject.SetActive(false); }
    private void OnEnable() { if (spark != null) spark.gameObject.SetActive(true); }

    private void Update()
    {
        if (Time.time >= nextAt)
        {
            startedAt = Time.time;
            nextAt = Time.time + Random.Range(2.5f, 4.5f);
        }
        float t = (Time.time - startedAt) / TwinkleSeconds;
        float s = t >= 0f && t <= 1f ? Mathf.Sin(t * Mathf.PI) : 0f;
        if (s <= 0f) { spark.localScale = Vector3.zero; shine.enabled = false; return; }
        // Sits on top of the item, whichever way up it lies.
        Bounds b = default;
        bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r.transform == spark) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        spark.position = any ? new Vector3(b.center.x, b.max.y + 0.05f, b.center.z) : transform.position + Vector3.up * 0.3f;
        float worldScale = 0.14f * s;
        Vector3 parentScale = transform.lossyScale;
        spark.localScale = new Vector3(worldScale / Mathf.Max(0.001f, parentScale.x), worldScale / Mathf.Max(0.001f, parentScale.y),
                                       worldScale / Mathf.Max(0.001f, parentScale.z));
        shine.enabled = true;
        shine.intensity = 3f * s;
    }
}
