// Lanternwake - BottleNotes
// What the notes in washed-up bottles say: one per place (its chart name), written by the old keepers and sailors of the
// Shallows. The place itself goes on the chart, so a note only has to make it sound worth the trip, not give
// directions. A place with no note of its own (or none left to find) gets one of the spare notes.
using System.Collections.Generic;
using UnityEngine;

public static class BottleNotes
{
    private static readonly Dictionary<string, string> notes = new Dictionary<string, string>
    {
        { "Gull Wreck", "Ran the Gull up on the sandbar. Cargo's still aboard. Fetch it before the gulls do." },
        { "Saltjaw Wreck", "The Saltjaw broke her back on the reef, hold full to the hatches. Mind the rocks." },
        { "Pearl Shoals", "Pearls in the shoals, by the old diver's hut. Wade out at low tide, and bring a sack." },
        { "Drift Line", "We strung amber buoys along the current. Whatever the sea loses ends up there." },
        { "Eel Hollow", "Don't row into the ring of rocks. The eels nest in that lagoon. ...But what they guard!" },
    };

    private static readonly string[] spare =
    {
        "The ink's run. Just a smudge of a chart you already know.",
        "If you find this, keep the lights burning. - a keeper",
    };

    /// <summary>The note for this place, or a spare one ("" or unknown = nothing left to find).</summary>
    public static string For(string place)
    {
        if (!string.IsNullOrEmpty(place) && notes.TryGetValue(place, out string text)) return text;
        return spare[Random.Range(0, spare.Length)];
    }
}
