// Lanternwake - WeaponSounds
// The gunshot and a blade's swish. A file named "gunshot" / "swish" in Assets/Resources/Audio/Effects is used if there
// is one; until then each is made here from noise (a crack, thump and rumble; a quick airy whoosh), so no weapon is silent.
using UnityEngine;

public static class WeaponSounds
{
    private static AudioClip made, madeSwish;

    /// <summary>The gunshot to play (the file if there is one, else the made-up one).</summary>
    public static AudioClip Shot => Sfx.Has("gunshot") ? Sfx.Clip("gunshot") : Made();

    private static AudioClip Made()
    {
        if (made != null) return made;
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        var data = new float[n];
        var rng = new System.Random(7);   // the same shot every time
        float low = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * 0.08f;                                   // muffled noise for the rumble
            float crack = noise * Mathf.Exp(-t * 60f);                     // the sharp start
            float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 16f);
            float rumble = low * 3f * Mathf.Exp(-t * 6f);
            data[i] = Mathf.Clamp(0.9f * crack + 0.7f * thump + 0.5f * rumble, -1f, 1f) * Mathf.Min(1f, t * 2000f);   // no click at 0
        }
        made = AudioClip.Create("gunshot (made)", n, 1, rate, false);
        made.SetData(data, 0);
        return made;
    }

    /// <summary>A blade cutting the air (the file if there is one, else the made-up one).</summary>
    public static AudioClip Swish => Sfx.Has("swish") ? Sfx.Clip("swish") : MadeSwish();

    private static AudioClip MadeSwish()
    {
        if (madeSwish != null) return madeSwish;
        const int rate = 44100;
        int n = (int)(rate * 0.22f);
        var data = new float[n];
        var rng = new System.Random(11);
        float band = 0f, slow = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            band += (noise - band) * 0.35f;     // airy hiss...
            slow += (band - slow) * 0.05f;      // ...minus its low rumble
            float shape = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));   // swells, then falls away
            data[i] = (band - slow) * 1.6f * shape * shape;
        }
        madeSwish = AudioClip.Create("swish (made)", n, 1, rate, false);
        madeSwish.SetData(data, 0);
        return madeSwish;
    }
}
