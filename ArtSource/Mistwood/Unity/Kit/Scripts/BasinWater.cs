// Lanternwake - BasinWater
// Marks the water in a well, a trough or the fountain, so StillWaters can draw a real mirror picture for it when you stand
// beside it. MistwoodBuilder puts it on. Looks only, nothing is networked.
using System.Collections.Generic;
using UnityEngine;

public class BasinWater : MonoBehaviour
{
    private static readonly List<BasinWater> all = new List<BasinWater>();
    /// <summary>Every basin that is switched on right now.</summary>
    public static IReadOnlyList<BasinWater> All => all;

    public Renderer Surface { get; private set; }
    /// <summary>The height of the water (world space). The fountain has two: the wide lower one counts.</summary>
    public float Level => Surface.bounds.min.y;

    private void OnEnable()
    {
        Surface = GetComponent<Renderer>();
        if (Surface != null) all.Add(this);
    }

    private void OnDisable() => all.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() => all.Clear();
}
