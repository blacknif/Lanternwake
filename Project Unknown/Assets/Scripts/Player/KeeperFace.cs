// Lanternwake - KeeperFace
// Brings the Keeper's face to life using the expressions VRoid built into the model: natural blinking now, the
// mouth following the voice later (week 7). Purely cosmetic: every PC animates its own copy, nothing goes over the network.
using UniVRM10;
using UnityEngine;

public class KeeperFace : MonoBehaviour
{
    [Header("Blinking")]
    [Tooltip("Seconds between blinks: a random time between these two.")]
    [SerializeField] private Vector2 blinkInterval = new Vector2(2f, 6f);
    [Tooltip("Chance (0–1) that a blink is a quick double blink.")]
    [SerializeField, Range(0f, 1f)] private float doubleBlinkChance = 0.15f;
    [Tooltip("How long the eyes take to close and to open again (seconds).")]
    [SerializeField] private float closeTime = 0.06f, openTime = 0.1f;
    [Tooltip("How long the eyes stay shut (seconds).")]
    [SerializeField] private float shutTime = 0.04f;

    private Vrm10Instance vrm;
    private float nextBlinkAt, blinkStartedAt = -1f;
    private int blinksLeft;

    private void Awake()
    {
        vrm = GetComponent<Vrm10Instance>();
        ScheduleNextBlink();
    }

    private void Update()
    {
        if (vrm == null) return;

        if (blinkStartedAt < 0f && Time.time >= nextBlinkAt)
        {
            blinkStartedAt = Time.time;
            blinksLeft = Random.value < doubleBlinkChance ? 2 : 1;
        }

        float weight = 0f;
        if (blinkStartedAt >= 0f)
        {
            float t = Time.time - blinkStartedAt;
            float total = closeTime + shutTime + openTime;
            if (t < closeTime) weight = t / closeTime;                                  // closing
            else if (t < closeTime + shutTime) weight = 1f;                             // shut
            else if (t < total) weight = 1f - (t - closeTime - shutTime) / openTime;   // opening
            else if (--blinksLeft > 0) blinkStartedAt = Time.time + 0.08f;              // short pause, then the second blink
            else { blinkStartedAt = -1f; ScheduleNextBlink(); }
        }

        // UniVRM applies expression weights in its LateUpdate, after this.
        vrm.Runtime.Expression.SetWeight(ExpressionKey.Blink, Mathf.Clamp01(weight));
    }

    // Each Keeper gets its own random timing, so a crew standing together doesn't blink in unison.
    private void ScheduleNextBlink() => nextBlinkAt = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
}
