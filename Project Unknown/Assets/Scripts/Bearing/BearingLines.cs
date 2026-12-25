// Lanternwake - BearingLines
// Everything Bearing can say: Assets/Resources/Bearing/BearingLines.json (id + text), and its voice for each line,
// Assets/Resources/Bearing/Voice/<id>.wav (made with Kokoro af_heart by ArtSource/Tools/bearing_voice_kokoro.py from the same file).
// A line without a voice file just shows its subtitle. Ids that share a start ("leak_1", "leak_2") are versions of
// one line: Pick("leak") chooses one, never the same twice in a row.
// Bearing's voice (GDD): warm, a little lost, sure the light can come back; short lines; no game words ("quest",
// "level"). Its memories return as lighthouses are relit, so it knows little at the start.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BearingLines
{
    [Serializable] private class Line { public string id = null; public string text = null; }
    [Serializable] private class LineFile { public Line[] lines = null; }

    private static Dictionary<string, string> texts;
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, string> lastPicked = new Dictionary<string, string>();

    private static void Load()
    {
        if (texts != null) return;
        texts = new Dictionary<string, string>();
        TextAsset file = Resources.Load<TextAsset>("Bearing/BearingLines");
        if (file == null) { Debug.LogWarning("[Bearing] Resources/Bearing/BearingLines.json is missing."); return; }
        LineFile data = JsonUtility.FromJson<LineFile>(file.text);
        if (data?.lines == null) return;
        foreach (Line l in data.lines) if (l != null && !string.IsNullOrEmpty(l.id)) texts[l.id] = l.text ?? "";
    }

    /// <summary>The words of a line (null if there's no such line).</summary>
    public static string Text(string id)
    {
        Load();
        return id != null && texts.TryGetValue(id, out string t) ? t : null;
    }

    /// <summary>Its voice, if made (null = subtitles only).</summary>
    public static AudioClip Voice(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!clips.TryGetValue(id, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>("Bearing/Voice/" + id);
            clips[id] = clip;
        }
        return clip;
    }

    /// <summary>One version of a line: "leak" → leak_1 or leak_2 (or "leak" itself if that's the only one).</summary>
    public static string Pick(string group)
    {
        Load();
        var found = new List<string>();
        foreach (string id in texts.Keys)
            if (id == group || (id.StartsWith(group + "_") && char.IsDigit(id[id.Length - 1]) && id.Length == group.Length + 2))
                found.Add(id);
        if (found.Count == 0) return null;
        lastPicked.TryGetValue(group, out string last);
        if (found.Count > 1) found.Remove(last);
        string pick = found[UnityEngine.Random.Range(0, found.Count)];
        lastPicked[group] = pick;
        return pick;
    }

    /// <summary>Host: the hint for whatever the crew should do next (pressing E on Bearing).</summary>
    public static string Hint()
    {
        int stage = WorldSave.Instance != null ? WorldSave.Instance.StoryStage : 0;
        Lighthouse shallows = Lighthouse.Of("Shallows");
        Lighthouse.Stage lamp = shallows != null ? shallows.Now : Lighthouse.Stage.Dark;
        bool shardHome = LensStand.Instance == null || LensStand.Instance.Placed >= 1;
        string group =
            (lamp == Lighthouse.Stage.Lit || stage >= 2) && !shardHome ? "hint_shard" :
            lamp == Lighthouse.Stage.Lit || stage >= 2 ? "hint_lit" :
            lamp == Lighthouse.Stage.HeartIn ? "hint_lamp" :
            stage >= 1 ? "hint_heart" :
            SnapjawSummoning.Instance != null && SnapjawSummoning.Instance.AllIn ? "hint_summon" :
            SnapjawSummoning.Instance != null && UnityEngine.Random.value < 0.5f ? "hint_keys" :
            "hint_start";
        return Pick(group);
    }
}
