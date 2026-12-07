// Lanternwake - SoundMix
// The game's sound channels and their volume sliders (Settings → AUDIO): Effects, Music, Bearing (his voice) and
// Ambience (COZY's weather sounds: wind, rain, birds…). Master is AudioListener.volume on top of all of them.
// Each AudioSource is put on a channel with Route(); a small ChannelVolume beside it scales whatever volume its own
// script (or COZY) gives it, so those scripts don't need to know about the sliders. One-off sounds at a point use
// PlayAt. COZY's weather sounds are found and routed by themselves (they're made at runtime).
// Underwater (your camera under the waves) effects, ambience and Bearing go muffled (a low-pass filter on each source,
// 0.3 s to change); music, and crewmates' voice chat (Vivox, outside Unity's audio), stay clear.
// While Bearing talks, music and ambience duck to 60 % so he's always heard. Priorities: music and Bearing are never
// the ones Unity drops when too many sounds play at once; then creatures, then the rest, footsteps and creaks last.
// Why not an AudioMixer: its groups and exposed volumes can only be set up by hand in the Editor; this needs no setup.
using DistantLands.Cozy;
using UnityEngine;

public enum SoundChannel { Effects, Music, Bearing, Ambience }

public static class SoundMix
{
    public static float Volume(SoundChannel c) => c switch
    {
        SoundChannel.Music => GameSettings.MusicVolume * Mathf.Lerp(1f, DuckLevel, duck),
        SoundChannel.Bearing => GameSettings.BearingVolume,
        SoundChannel.Ambience => GameSettings.AmbienceVolume * Mathf.Lerp(1f, DuckLevel, duck),
        _ => GameSettings.EffectsVolume,
    };

    private const float DuckLevel = 0.6f;
    private const float MuffledCutoff = 700f, ClearCutoff = 22000f;   // Hz
    private static float duck, muffle, duckUntil;

    /// <summary>0 = clear, 1 = fully underwater.</summary>
    public static float Muffle => muffle;
    /// <summary>The low-pass cutoff for sources that get muffled.</summary>
    public static float Cutoff => Mathf.Lerp(ClearCutoff, MuffledCutoff, Mathf.Sqrt(muffle));

    /// <summary>Bearing is speaking for this long: music and ambience duck under him.</summary>
    public static void DuckFor(float seconds) => duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);

    /// <summary>Unity's priority (0 = never dropped … 256 = first dropped) for a channel's sources.</summary>
    public static int Priority(SoundChannel c) => c switch
    {
        SoundChannel.Music => 0,
        SoundChannel.Bearing => 8,
        SoundChannel.Ambience => 96,
        _ => 128,
    };

    private static void Tick(float dt)
    {
        duck = Mathf.MoveTowards(duck, Time.unscaledTime < duckUntil ? 1f : 0f, dt * 2f);   // 0.5 s down / up
        muffle = Mathf.MoveTowards(muffle, UnderwaterView.CameraUnderwater ? 1f : 0f, dt / 0.3f);
    }

    /// <summary>Put this source on a channel (its volume follows that slider from now on).</summary>
    public static void Route(AudioSource source, SoundChannel channel)
    {
        if (source == null) return;
        foreach (ChannelVolume existing in source.GetComponents<ChannelVolume>())
            if (existing.Source == source) { existing.Channel = channel; return; }
        source.gameObject.AddComponent<ChannelVolume>().Init(source, channel);
    }

    /// <summary>A one-off sound at a point in the world (instead of AudioSource.PlayClipAtPoint).</summary>
    public static void PlayAt(AudioClip clip, Vector3 at, SoundChannel channel = SoundChannel.Effects, float volume = 1f)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, at, volume * Volume(channel));
    }

    // COZY makes its weather sounds when the weather needs them: put each one on the Ambience channel when it appears.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (Object.FindAnyObjectByType<CozySoundRouter>() != null) return;
        var go = new GameObject("CozySoundRouter") { hideFlags = HideFlags.HideInHierarchy };
        Object.DontDestroyOnLoad(go);
        go.AddComponent<CozySoundRouter>();
    }

    private class CozySoundRouter : MonoBehaviour
    {
        private float next;

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            CozyWeather weather = CozyWeather.instance;
            if (weather == null || weather.audioFXParent == null) return;
            foreach (AudioSource a in weather.audioFXParent.GetComponentsInChildren<AudioSource>(true))
                if (a.GetComponent<ChannelVolume>() == null) Route(a, SoundChannel.Ambience);
        }
    }
}

/// <summary>Scales one AudioSource by its channel's slider. Remembers the volume its owner last set (the "base") and
/// writes base × slider; when the owner (or COZY) sets a new volume, that becomes the new base.</summary>
public class ChannelVolume : MonoBehaviour
{
    public AudioSource Source { get; private set; }
    public SoundChannel Channel { get; set; }
    /// <summary>One more multiplier on top of the slider (SeaAmbience: birds only near land, quieter underwater).</summary>
    public float Extra { get; set; } = 1f;
    /// <summary>The volume its owner last set, before the slider.</summary>
    public float BaseVolume => baseVolume;

    private float baseVolume, written = -1f;
    private AudioLowPassFilter lowPass;   // underwater muffle (not on music)

    public void Init(AudioSource source, SoundChannel channel)
    {
        Source = source;
        Channel = channel;
        baseVolume = source.volume;
        source.priority = SoundMix.Priority(channel);
        Apply();
    }

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (Source == null) { Destroy(this); return; }
        if (!Mathf.Approximately(Source.volume, written)) baseVolume = Source.volume;   // its owner set a new volume
        written = baseVolume * SoundMix.Volume(Channel) * Extra;
        Source.volume = written;

        // The filter only exists (and costs anything) once you've been underwater; off again when clear.
        if (Channel == SoundChannel.Music) return;
        bool muffled = SoundMix.Muffle > 0.001f;
        if (muffled && lowPass == null && !Source.TryGetComponent(out lowPass)) lowPass = Source.gameObject.AddComponent<AudioLowPassFilter>();
        if (lowPass == null) return;
        lowPass.enabled = muffled;
        if (muffled) lowPass.cutoffFrequency = SoundMix.Cutoff;
    }
}
