// Lanternwake - Sfx
// Sound effects by name: a file dropped in Assets/Resources/Audio/Effects plays wherever the game asks for that name,
// with no Inspector steps. Variations are numbered (step_wood_1, step_wood_2…) and one is picked at random. A name
// with no file is silent, so the game works while sounds are still being collected (the list: lanternwake-sound-list.md).
// One-off sounds use a small pool of 3D sources; loops (engine, waves, reel) get their own source from Loop().
// Everything goes through SoundMix → Settings → AUDIO → Effects. UI clicks / hovers: AttachUi(root).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

public static class Sfx
{
    private const string Folder = "Audio/Effects";
    private const int PoolSize = 24;
    private const int MaxCopies = 3;   // of one sound at once (the oldest copy makes way)

    // Unity drops the highest numbers first when too many sounds play (0 = never, default 128).
    private static int PriorityOf(string name) =>
        name.StartsWith("snapjaw") ? 20 :
        name == "shot" ? 30 :
        name.StartsWith("creature") || name.StartsWith("eel") || name.StartsWith("crab") || name.StartsWith("harpoon") ? 60 :
        name.StartsWith("step") || name == "swim" || name == "boat_creak" ? 220 :
        name.StartsWith("ui") ? 40 : 128;

    private static readonly string[] playing = new string[PoolSize];   // the sound name each pool source last played

    private static Dictionary<string, List<AudioClip>> clips;
    private static AudioSource[] pool;
    private static int next;

    /// <summary>A clip for this name (a random variation), or null if there's no file yet.</summary>
    public static AudioClip Clip(string name)
    {
        if (clips == null) LoadAll();
        return clips.TryGetValue(name, out List<AudioClip> list) && list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
    }

    public static bool Has(string name) => Clip(name) != null;

    // Every clip in the folder once, grouped by name without its "_<number>" ending.
    private static void LoadAll()
    {
        clips = new Dictionary<string, List<AudioClip>>();
        foreach (AudioClip c in Resources.LoadAll<AudioClip>(Folder))
        {
            string key = Regex.Replace(c.name, @"_\d+$", "");
            if (!clips.TryGetValue(key, out List<AudioClip> list)) clips[key] = list = new List<AudioClip>();
            list.Add(c);
        }
    }

    /// <summary>A one-off sound in the world: heard fully within a few metres, gone at range.</summary>
    public static void Play(string name, Vector3 at, float volume = 1f, float range = 30f, float pitchJitter = 0.05f)
    {
        PlayClip(Clip(name), name, at, volume, range, pitchJitter);
    }

    /// <summary>The same for a clip made in code. name = what it counts as (only a few of one sound play at once).</summary>
    public static void PlayClip(AudioClip clip, string name, Vector3 at, float volume = 1f, float range = 30f, float pitchJitter = 0.05f)
    {
        if (clip == null) return;
        AudioSource s = Next(name);
        s.transform.position = at;
        s.spatialBlend = 1f;
        s.maxDistance = Mathf.Max(s.minDistance + 1f, range);
        s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        s.clip = clip;
        s.volume = volume;
        s.Play();
    }

    /// <summary>A sound with no place (UI, coins): the same everywhere.</summary>
    public static void Play2D(string name, float volume = 1f)
    {
        AudioClip clip = Clip(name);
        if (clip == null) return;
        AudioSource s = Next(name);
        s.spatialBlend = 0f;
        s.pitch = 1f;
        s.clip = clip;
        s.volume = volume;
        s.Play();
    }

    /// <summary>A looping sound on this object (volume starts at 0: set it each frame). Null if there's no file.</summary>
    public static AudioSource Loop(string name, Transform parent, float range = 30f, SoundChannel channel = SoundChannel.Effects)
    {
        AudioClip clip = Clip(name);
        if (clip == null || parent == null) return null;
        var go = new GameObject("Loop " + name);
        go.transform.SetParent(parent, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = range > 0f ? 1f : 0f;   // range 0 = all around you
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 2f;
        s.maxDistance = Mathf.Max(3f, range);
        s.dopplerLevel = 0f;
        s.volume = 0f;
        s.time = Random.Range(0f, clip.length);
        s.Play();
        SoundMix.Route(s, channel);
        s.priority = PriorityOf(name);
        return s;
    }

    // A pool source for this sound: if 3 copies already play, the oldest of them; else a finished one; else the oldest.
    private static AudioSource Next(string name)
    {
        AudioSource s = PickSource(name);
        int i = System.Array.IndexOf(pool, s);
        playing[i] = name;
        s.priority = PriorityOf(name);
        return s;
    }

    private static AudioSource PickSource(string name)
    {
        if (pool == null || pool[0] == null)
        {
            var holder = new GameObject("Sfx") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(holder);
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Sfx " + i);
                go.transform.SetParent(holder.transform, false);
                AudioSource s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 3f;
                s.dopplerLevel = 0f;
                SoundMix.Route(s, SoundChannel.Effects);
                pool[i] = s;
            }
        }
        int copies = 0, oldestCopy = -1;
        for (int i = 0; i < PoolSize; i++)
            if (pool[i].isPlaying && playing[i] == name)
            {
                copies++;
                if (oldestCopy < 0 || pool[i].time > pool[oldestCopy].time) oldestCopy = i;
            }
        if (copies >= MaxCopies) return pool[oldestCopy];

        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource s = pool[(next + i) % PoolSize];
            if (!s.isPlaying) { next = (next + i + 1) % PoolSize; return s; }
        }
        AudioSource oldest = pool[next];
        next = (next + 1) % PoolSize;
        return oldest;
    }

    // ============ UI ============
    private static readonly EventCallback<ClickEvent> onClick = e =>
    {
        Button b = ButtonOf(e.target as VisualElement);
        if (b != null && b.enabledInHierarchy) Play2D("ui_click", 0.6f);
    };
    private static Button hovered;
    private static readonly EventCallback<PointerOverEvent> onOver = e =>
    {
        Button b = ButtonOf(e.target as VisualElement);
        if (b == hovered) return;
        hovered = b;
        if (b != null && b.enabledInHierarchy) Play2D("ui_hover", 0.3f);
    };

    /// <summary>Click and hover sounds for every button under this root (safe to call again on a UI reload).</summary>
    public static void AttachUi(VisualElement root)
    {
        if (root == null) return;
        root.UnregisterCallback(onClick);
        root.UnregisterCallback(onOver);
        root.RegisterCallback(onClick);
        root.RegisterCallback(onOver);
    }

    private static Button ButtonOf(VisualElement e)
    {
        for (; e != null; e = e.parent) if (e is Button b) return b;
        return null;
    }
}
