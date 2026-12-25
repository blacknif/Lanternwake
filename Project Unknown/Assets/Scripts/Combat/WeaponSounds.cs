// Lanternwake - WeaponSounds
// The gunshot, a blade's swish and a parry's clang. A file named "gunshot" / "swish" / "parry" in Assets/Resources/Audio/Effects is used if there
// is one; until then each is made here from noise (a crack, thump and rumble; a quick airy whoosh), so no weapon is silent.
using UnityEngine;

public static class WeaponSounds
{
    private static AudioClip made, madeSwish, madeClang, madeBlast;
    private static readonly AudioClip[] madeClicks = new AudioClip[3];

    /// <summary>The gunshot to play (the file if there is one, else the made-up one).</summary>
    public static AudioClip Shot => Sfx.Has("gunshot") ? Sfx.Clip("gunshot") : Made();

    /// <summary>A shotgun's blast (a "shotgun" file if there is one, else a made-up one: deeper and longer than the gunshot).</summary>
    public static AudioClip Blast => Sfx.Has("shotgun") ? Sfx.Clip("shotgun") : MadeBlast();

    /// <summary>This gun's own shot: a file "shot_revolver" / "shot_rifle" / "shot_shotgun", else the shared one.</summary>
    public static AudioClip ShotOf(WeaponData w)
    {
        AudioClip own = Sfx.Clip(w.pellets > 1 ? "shot_shotgun" : w.leverAction ? "shot_rifle" : "shot_revolver");
        return own != null ? own : w.pellets > 1 ? Blast : Shot;
    }

    /// <summary>One of a gun's small moving parts, by file name ("gun_cock", "lever_down"…). Without a file: one of the
    /// made-up knocks (fallback, see Click), or nothing at all (-1).</summary>
    public static AudioClip Part(string file, int fallback = -1)
    {
        AudioClip clip = Sfx.Clip(file);
        return clip != null ? clip : fallback >= 0 ? Click(fallback) : null;
    }

    private static AudioClip MadeBlast()
    {
        if (madeBlast != null) return madeBlast;
        const int rate = 44100;
        int n = (int)(rate * 0.9f);
        var data = new float[n];
        var rng = new System.Random(13);
        float low = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * 0.05f;
            float crack = noise * Mathf.Exp(-t * 35f);
            float thump = Mathf.Sin(2f * Mathf.PI * 48f * t) * Mathf.Exp(-t * 10f);
            float rumble = low * 4f * Mathf.Exp(-t * 4f);
            data[i] = Mathf.Clamp(0.9f * crack + 0.9f * thump + 0.6f * rumble, -1f, 1f) * Mathf.Min(1f, t * 2000f);
        }
        madeBlast = AudioClip.Create("shotgun (made)", n, 1, rate, false);
        madeBlast.SetData(data, 0);
        return madeBlast;
    }

    /// <summary>The break-open gun's mechanics: 0 = breaking open, 1 = a shell pushed in, 2 = snapped shut. Files
    /// "shotgun_open" / "shell_in" / "shotgun_close" if there are any.</summary>
    public static AudioClip Click(int kind)
    {
        string file = kind == 0 ? "shotgun_open" : kind == 1 ? "shell_in" : "shotgun_close";
        if (Sfx.Has(file)) return Sfx.Clip(file);
        kind = Mathf.Clamp(kind, 0, 2);
        if (madeClicks[kind] != null) return madeClicks[kind];
        // A short knock of metal: a quick tone and a tick of noise. Lower and longer to open, sharp to shut.
        float tone = kind == 0 ? 900f : kind == 1 ? 1400f : 2100f, length = kind == 0 ? 0.18f : 0.1f, decay = kind == 0 ? 30f : 55f;
        const int rate = 44100;
        int n = (int)(rate * length);
        var data = new float[n];
        var rng = new System.Random(31 + kind);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float tick = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 250f);
            data[i] = Mathf.Clamp(0.5f * Mathf.Sin(2f * Mathf.PI * tone * t) * Mathf.Exp(-t * decay) + 0.6f * tick, -1f, 1f);
        }
        madeClicks[kind] = AudioClip.Create($"click {kind} (made)", n, 1, rate, false);
        madeClicks[kind].SetData(data, 0);
        return madeClicks[kind];
    }

    private static readonly AudioClip[] madeImpacts = new AudioClip[4];

    /// <summary>A bullet landing: a file "impact_rock" / "impact_wood" / "impact_sand" / "impact_grass" / "impact_water"
    /// if there is one, else a made-up crack, thunk or thud (water: the small splash).</summary>
    public static AudioClip Impact(SurfaceKind kind)
    {
        string file = kind == SurfaceKind.Wood ? "impact_wood" : kind == SurfaceKind.Sand ? "impact_sand"
                    : kind == SurfaceKind.Grass ? "impact_grass" : kind == SurfaceKind.Water ? "impact_water" : "impact_rock";
        if (Sfx.Has(file)) return Sfx.Clip(file);
        if (kind == SurfaceKind.Water) return Sfx.Clip("splash_small");
        int i = kind == SurfaceKind.Wood ? 1 : kind == SurfaceKind.Sand ? 2 : kind == SurfaceKind.Grass ? 3 : 0;
        if (madeImpacts[i] != null) return madeImpacts[i];
        // A knock (a tone dying away) and a burst of noise: bright for rock, hollow for wood, muffled for the ground.
        float tone = i == 0 ? 1900f : i == 1 ? 240f : 95f, ring = i == 0 ? 45f : i == 1 ? 28f : 35f;
        float bright = i == 0 ? 0.9f : i == 1 ? 0.3f : i == 2 ? 0.12f : 0.07f, hiss = i == 0 ? 70f : i == 1 ? 60f : 25f;
        float knock = i == 0 ? 0.25f : i == 1 ? 0.7f : 0.45f, gain = i < 2 ? 0.7f : 1.8f;
        const int rate = 44100;
        int n = (int)(rate * 0.2f);
        var data = new float[n];
        var rng = new System.Random(41 + i);
        float soft = 0f;
        for (int k = 0; k < n; k++)
        {
            float t = k / (float)rate;
            soft += ((float)(rng.NextDouble() * 2.0 - 1.0) - soft) * bright;
            float s = knock * Mathf.Sin(2f * Mathf.PI * tone * t) * Mathf.Exp(-t * ring) + gain * soft * Mathf.Exp(-t * hiss);
            data[k] = Mathf.Clamp(s, -1f, 1f) * Mathf.Min(1f, t * 3000f) * Mathf.Min(1f, (n - k) / 400f);   // no click at either end
        }
        madeImpacts[i] = AudioClip.Create($"{file} (made)", n, 1, rate, false);
        madeImpacts[i].SetData(data, 0);
        return madeImpacts[i];
    }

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

    /// <summary>This blade's own whoosh: "swish_knife" / "swish_cutlass" / "swish_axe", else the shared one.</summary>
    public static AudioClip SwishOf(WeaponData w)
    {
        AudioClip own = w == null ? null : Sfx.Clip(w.IsCharged ? "swish_axe" : w.canParry ? "swish_cutlass" : "swish_knife");
        return own != null ? own : Swish;
    }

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

    /// <summary>Steel knocking a hit aside (the file if there is one, else the made-up one).</summary>
    public static AudioClip Clang => Sfx.Has("parry") ? Sfx.Clip("parry") : MadeClang();

    // A ringing strike: a few out-of-tune tones (that's what makes metal sound like metal) dying away at different
    // speeds, on top of a short burst of noise for the hit itself.
    private static AudioClip MadeClang()
    {
        if (madeClang != null) return madeClang;
        const int rate = 44100;
        int n = (int)(rate * 0.7f);
        var data = new float[n];
        var rng = new System.Random(23);
        float[] freq = { 1180f, 2730f, 4120f, 5390f };
        float[] decay = { 6f, 9f, 14f, 20f };
        float[] level = { 0.5f, 0.35f, 0.25f, 0.15f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float ring = 0f;
            for (int k = 0; k < freq.Length; k++) ring += level[k] * Mathf.Sin(2f * Mathf.PI * freq[k] * t) * Mathf.Exp(-t * decay[k]);
            float hit = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
            data[i] = Mathf.Clamp(ring + 0.6f * hit, -1f, 1f) * Mathf.Min(1f, t * 3000f);
        }
        madeClang = AudioClip.Create("parry (made)", n, 1, rate, false);
        madeClang.SetData(data, 0);
        return madeClang;
    }
}
