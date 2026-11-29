// Lanternwake - LanternFlare
// The look of the lantern's stun flare, on every PC: a quick burst of warm light and a few bright motes. Looks only.
// Placeholder: when a proper VFX exists, swap what Play() makes here; nothing else needs to change.
using UnityEngine;

public class LanternFlare : MonoBehaviour
{
    private Light burst;
    private float age;
    private const float Life = 0.45f;

    /// <summary>A flare at this point (the lantern).</summary>
    public static void Play(Vector3 at, Color colour, float range)
    {
        var go = new GameObject("LanternFlare");
        go.transform.position = at;
        var flare = go.AddComponent<LanternFlare>();
        flare.burst = go.AddComponent<Light>();
        flare.burst.type = LightType.Point;
        flare.burst.color = colour;
        flare.burst.range = range * 1.5f;
        flare.burst.shadows = LightShadows.None;
        FogWisps.Puff(at, 4);   // placeholder motes
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / Life;
        if (t >= 1f) { Destroy(gameObject); return; }
        burst.intensity = 9f * (1f - t) * (1f - t);   // bright at once, then fading fast
    }
}
