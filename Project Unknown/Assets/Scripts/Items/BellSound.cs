// Lanternwake - BellSound
// A hand-bell ring made in code, so the bell works without a sound file (no download, no licence). Replace it any time
// by putting a real recording in the Bell item's Use Sound.
using UnityEngine;

public static class BellSound
{
    private static AudioClip clip;

    /// <summary>The ring, made the first time it's needed (~2 s, mono).</summary>
    public static AudioClip Clip => clip != null ? clip : clip = Make();

    // A struck bell = a few tones at "bell" ratios (not a neat harmonic series), the high ones dying faster,
    // a click of noise for the strike, and two slightly different fundamentals beating for a shimmer.
    private static AudioClip Make()
    {
        const int rate = 44100;
        const float length = 2.2f, fundamental = 1046f;   // about C6: a small hand bell
        (float ratio, float amplitude, float decay)[] tones =
        {
            (1f, 1f, 1.4f), (1.0019f, 0.35f, 1.4f),       // the beating pair
            (2f, 0.3f, 0.9f), (2.76f, 0.45f, 0.7f), (5.4f, 0.22f, 0.35f), (8.93f, 0.1f, 0.2f),
        };
        int count = (int)(rate * length);
        var samples = new float[count];
        var noise = new System.Random(7);
        float peak = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)rate, s = 0f;
            foreach ((float ratio, float amplitude, float decay) in tones)
                s += amplitude * Mathf.Exp(-t / decay) * Mathf.Sin(2f * Mathf.PI * fundamental * ratio * t);
            if (t < 0.004f) s += ((float)noise.NextDouble() * 2f - 1f) * 0.6f * (1f - t / 0.004f);   // the strike
            s *= Mathf.Min(1f, t / 0.002f);                                                            // no click at the start
            s *= Mathf.Min(1f, (length - t) / 0.05f);                                                  // nor at the end
            samples[i] = s;
            peak = Mathf.Max(peak, Mathf.Abs(s));
        }
        for (int i = 0; i < count; i++) samples[i] *= 0.7f / Mathf.Max(peak, 1e-4f);
        AudioClip made = AudioClip.Create("Bell (made in code)", count, 1, rate, false);
        made.SetData(samples, 0);
        return made;
    }
}
