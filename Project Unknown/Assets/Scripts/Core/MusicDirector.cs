// Lanternwake - MusicDirector
// What music plays, and when. Not wall-to-wall: a cozy game breathes better with gaps, and the wind and waves fill them.
//  - Main menu: music_menu on a loop.
//  - In the game: a track now and then (the first 20–40 s after you arrive), then 2–5 minutes of just the sea.
//    Day picks from the Day list, night (COZY's clock) from the Night list; never one of the last few again.
//  - Old Snapjaw awake and you within 45 m of his arena: music_boss, fading back out after the fight.
//  - A lighthouse relit in front of you: sting_relight once, over a hush of everything else.
// Tracks load by file name from Assets/Resources/Audio/Music (a missing one is skipped); volume through SoundMix →
// Settings → AUDIO → Music. Starts itself, keeps going between scenes.
using System.Collections.Generic;
using DistantLands.Cozy;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MusicDirector : MonoBehaviour
{
    private const string Folder = "Audio/Music/";

    // Sorted by feel from their names; move a track between the lists to change when it plays.
    private static readonly string[] Day =
    {
        "music_sailing", "Chickens In The Meadow", "Cuddle Clouds", "Ducks In A Pond", "Fabric Of Life", "Far Far Away",
        "Gentle Breeze", "Golden Gleam", "Pineapple Under The Sea", "Sheep", "Sunlight Through Leaves", "Wanderer's Tale",
        "What Clouds Are Made Of", "Wildflowers By The River",
    };
    private static readonly string[] Night =
    {
        "music_night", "Drifting Memories", "Floating Dream", "Forgotten Biomes", "Polar Lights", "Strange Worlds",
        "Whispering Woods",
    };

    private const float BossRange = 45f;          // metres from the arena edge
    private const float TrackVolume = 0.8f, BossVolume = 0.9f;

    private enum Mode { None, Menu, World, Boss }

    private AudioSource a, b, sting;              // two for cross-fades, one for the relight sting
    private AudioSource current;
    private Mode mode;
    private float nextTrackAt = -1f, checkAt;
    private readonly Queue<string> recent = new Queue<string>();
    private readonly Dictionary<Lighthouse, Lighthouse.Stage> seen = new Dictionary<Lighthouse, Lighthouse.Stage>();
    private float lighthouseCheckAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindAnyObjectByType<MusicDirector>() != null) return;
        var go = new GameObject("MusicDirector") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<MusicDirector>();
    }

    private void Awake()
    {
        a = MakeSource("Music A");
        b = MakeSource("Music B");
        sting = MakeSource("Music Sting");
    }

    private AudioSource MakeSource(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.ignoreListenerPause = true;
        SoundMix.Route(s, SoundChannel.Music);
        return s;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.unscaledTime >= checkAt)
        {
            checkAt = Time.unscaledTime + 0.5f;
            Mode want = Wanted();
            if (want != mode) Switch(want);
        }
        if (mode == Mode.World) WorldTick();
        WatchLighthouses();

        // Fades: the current track up to its level (lower under the sting), every other one down to silence.
        bool stingOn = sting.isPlaying;
        float level = mode == Mode.Boss ? BossVolume : TrackVolume;
        float fadeIn = mode == Mode.Boss ? 0.7f : 0.35f;   // per second
        Fade(a, current == a ? (stingOn ? level * 0.2f : level) : 0f, current == a ? fadeIn : 0.25f, dt);
        Fade(b, current == b ? (stingOn ? level * 0.2f : level) : 0f, current == b ? fadeIn : 0.25f, dt);
    }

    private static void Fade(AudioSource s, float target, float speed, float dt)
    {
        ChannelVolume cv = s.GetComponent<ChannelVolume>();
        float now = cv != null ? cv.BaseVolume : s.volume;
        s.volume = Mathf.MoveTowards(now, target, speed * dt);
        if (s.volume <= 0.001f && target <= 0f && s.isPlaying) s.Stop();
    }

    private Mode Wanted()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu") return Mode.Menu;
        if (CozyWeather.instance == null || Camera.main == null) return Mode.None;
        Vector3 me = Camera.main.transform.position;
        foreach (SnapjawBoss boss in SnapjawBoss.All)
        {
            if (boss == null) continue;
            SnapjawBoss.State s = boss.Now;
            bool fighting = s != SnapjawBoss.State.Asleep && s != SnapjawBoss.State.Beaten && s != SnapjawBoss.State.Resetting;
            // (his arena centre is only known on the host; he never strays more than its radius from it)
            if (fighting && Vector3.Distance(me, boss.transform.position) < boss.ArenaRadius * 2f + BossRange) return Mode.Boss;
        }
        return Mode.World;
    }

    private void Switch(Mode to)
    {
        Mode from = mode;
        mode = to;
        if (to == Mode.Menu) StartTrack("music_menu", loop: true);
        else if (to == Mode.Boss) StartTrack("music_boss", loop: true);
        else
        {
            current = null;   // fade out whatever was on
            // Arriving in the world: the first tune soon; after a fight: a breather first.
            if (to == Mode.World) nextTrackAt = Time.unscaledTime + (from == Mode.Boss ? Random.Range(60f, 120f) : Random.Range(20f, 40f));
        }
    }

    // Between tunes: wait, then pick one for the time of day. When it ends, wait 2–5 minutes.
    private void WorldTick()
    {
        if (current != null && current.isPlaying) return;
        if (current != null) { current = null; nextTrackAt = Time.unscaledTime + Random.Range(120f, 300f); }
        if (nextTrackAt < 0f || Time.unscaledTime < nextTrackAt) return;
        nextTrackAt = -1f;
        string pick = Pick(IsNight() ? Night : Day);
        if (pick == null || !StartTrack(pick, loop: false)) nextTrackAt = Time.unscaledTime + 60f;
    }

    private static bool IsNight()
    {
        CozyWeather w = CozyWeather.instance;
        if (w == null || w.timeModule == null) return false;
        float t = w.timeModule.modifiedDayPercentage;   // 0 midnight, 0.5 noon
        return t < 0.27f || t > 0.78f;
    }

    private string Pick(string[] list)
    {
        var options = new List<string>();
        foreach (string n in list) if (!recent.Contains(n)) options.Add(n);
        if (options.Count == 0) options.AddRange(list);
        string pick = options[Random.Range(0, options.Count)];
        recent.Enqueue(pick);
        while (recent.Count > Mathf.Min(4, list.Length - 1)) recent.Dequeue();
        return pick;
    }

    // Cross-fade to this track on whichever source is free.
    private bool StartTrack(string name, bool loop)
    {
        AudioClip clip = Resources.Load<AudioClip>(Folder + name);
        if (clip == null) { current = null; return false; }
        if (current != null && current.clip == clip && current.isPlaying) return true;
        AudioSource next = current == a ? b : a;
        next.Stop();
        next.clip = clip;
        next.loop = loop;
        next.volume = 0f;
        next.Play();
        current = next;
        return true;
    }

    // A lighthouse going from "heart in" to lit on this PC (not one that's already lit when the save loads).
    private void WatchLighthouses()
    {
        if (Time.unscaledTime < lighthouseCheckAt) return;
        lighthouseCheckAt = Time.unscaledTime + 0.5f;
        foreach (Lighthouse l in FindObjectsByType<Lighthouse>(FindObjectsSortMode.None))
        {
            Lighthouse.Stage now = l.Now;
            if (seen.TryGetValue(l, out Lighthouse.Stage before) && before == Lighthouse.Stage.HeartIn && now == Lighthouse.Stage.Lit)
            {
                AudioClip clip = Resources.Load<AudioClip>(Folder + "sting_relight");
                if (clip != null) { sting.Stop(); sting.clip = clip; sting.volume = 1f; sting.Play(); }
            }
            seen[l] = now;
        }
    }
}
