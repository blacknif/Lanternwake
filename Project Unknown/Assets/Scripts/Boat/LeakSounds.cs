// Lanternwake - LeakSounds
// The leak sounds, made in code like the bell (no sound files, no licence): a wooden crack when the hull is holed, a
// soft gurgling trickle while water comes in, and a knock for each hammer blow. Swap in real recordings later.
using UnityEngine;

public static class LeakSounds
{
    private const int Rate = 44100;
    private static AudioClip crack, trickle, knock;

    /// <summary>A heavy thud with splintering wood (~0.7 s).</summary>
    public static AudioClip Crack => crack != null ? crack : crack = MakeCrack();
    /// <summary>Water coming in: soft, low, bubbling (2 s, loops).</summary>
    public static AudioClip Trickle => trickle != null ? trickle : trickle = MakeTrickle();
    /// <summary>One hammer blow on wood (~0.15 s).</summary>
    public static AudioClip Knock => knock != null ? knock : knock = MakeKnock();

    private static AudioClip MakeCrack()
    {
        int count = (int)(Rate * 0.7f);
        var s = new float[count];
        var rnd = new System.Random(11);
        float low = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * (70f - 30f * t) * t) * Mathf.Exp(-t * 9f);   // the bump, dropping in pitch
            float n = (float)rnd.NextDouble() * 2f - 1f;
            low += (n - low) * 0.25f;                                                            // duller noise: wood, not hiss
            // Splinters: a few short bursts of noise in the first third of a second.
            float splinter = 0f;
            for (int k = 0; k < 5; k++)
            {
                float at = 0.02f + k * 0.055f + 0.01f * k * k;
                if (t >= at) splinter += Mathf.Exp(-(t - at) * 60f) * (1f - k * 0.15f);
            }
            s[i] = thud * 0.8f + low * splinter * 0.9f;
        }
        return Finish("Leak Crack", s, 0.9f);
    }

    private static AudioClip MakeTrickle()
    {
        int count = Rate * 2;
        var s = new float[count];
        var rnd = new System.Random(23);
        float lp1 = 0f, lp2 = 0f, bubble = 0f, bubbleFreq = 300f, bubblePhase = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = (float)rnd.NextDouble() * 2f - 1f;
            lp1 += (n - lp1) * 0.08f;   // two gentle low-passes: a rush of water, no high hiss (no "buzz")
            lp2 += (lp1 - lp2) * 0.08f;
            // Now and then a little bubble: a short tone sliding up.
            if (rnd.NextDouble() < 12.0 / Rate) { bubble = 1f; bubbleFreq = 250f + (float)rnd.NextDouble() * 350f; }
            bubbleFreq *= 1.00004f;
            bubblePhase += 2f * Mathf.PI * bubbleFreq / Rate;
            bubble *= 0.9993f;
            s[i] = lp2 * 3.5f + Mathf.Sin(bubblePhase) * bubble * 0.25f;
        }
        // Fade the first and last 50 ms into each other so the loop has no click.
        int blend = Rate / 20;
        for (int i = 0; i < blend; i++)
        {
            float w = i / (float)blend;
            s[i] = s[i] * w + s[count - blend + i] * (1f - w);
        }
        System.Array.Resize(ref s, count - blend);
        return Finish("Leak Trickle", s, 0.5f);
    }

    private static AudioClip MakeKnock()
    {
        int count = (int)(Rate * 0.15f);
        var s = new float[count];
        var rnd = new System.Random(5);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 470f * t) * 0.35f;
            float click = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 400f);
            s[i] = body * Mathf.Exp(-t * 35f) + click * 0.5f;
        }
        return Finish("Hammer Knock", s, 0.8f);
    }

    // Scale to the wanted peak and make the clip (mono).
    private static AudioClip Finish(string name, float[] samples, float peak)
    {
        float max = 0.0001f;
        foreach (float v in samples) max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < samples.Length; i++) samples[i] *= peak / max;
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
