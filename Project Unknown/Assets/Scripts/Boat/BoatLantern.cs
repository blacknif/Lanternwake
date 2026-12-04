// Lanternwake - BoatLantern
// The lantern on the boat's mast: always lit, it glows warm and keeps the Fog back around the boat (FogLayer asks it
// how far). Its Lantern upgrade tier (BoatUpgrades) sets how far; the glow grows with it. Runs on every PC (no
// networking of its own). Lanternwake → Economy → Add Boat Upgrades puts it on the Boat's Lantern_T1.
using UnityEngine;

public class BoatLantern : MonoBehaviour
{
    [Tooltip("Where the flame sits, from this object (m). The light hangs here.")]
    [SerializeField] private Vector3 flameOffset = new Vector3(0f, -0.15f, 0f);
    [SerializeField] private Color colour = new Color(1f, 0.72f, 0.4f);
    [Tooltip("Light range at Tier 1 (m); each tier adds a third.")]
    [SerializeField, Min(1f)] private float lightRange = 12f;
    [SerializeField, Min(0f)] private float lightIntensity = 3f;

    public static BoatLantern Instance { get; private set; }

    private Light glow;
    private int shownTier = -1;

    /// <summary>Where the flame is (world).</summary>
    public Vector3 FlamePosition => transform.TransformPoint(flameOffset);

    private void OnEnable()
    {
        Instance = this;
        if (glow == null)
        {
            var go = new GameObject("BoatLanternLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = flameOffset;
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = colour;
            glow.shadows = LightShadows.None;   // a moving point-light shadow on the whole deck costs a lot
        }
        glow.enabled = true;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
        if (glow != null) glow.enabled = false;
    }

    private void Update()
    {
        int tier = BoatUpgrades.Tier(UpgradeLine.Lantern);
        if (tier == shownTier || glow == null) return;
        shownTier = tier;
        glow.range = lightRange * (1f + (tier - 1) / 3f);
        glow.intensity = lightIntensity * (1f + (tier - 1) * 0.25f);
    }
}
