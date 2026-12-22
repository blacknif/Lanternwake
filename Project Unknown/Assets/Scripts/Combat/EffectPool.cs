// Lanternwake - EffectPool
// Reuses the small throwaway things guns make on every shot (the flying shot, the muzzle flash, spent cases and shells)
// instead of making and destroying them each time, so a lot of shooting doesn't cause little hitches (Jovan, 21 Dec).
// Unity's built-in ObjectPool, one per kind (the kind is the object's name). Spare ones wait switched off under an
// "Effect Pool" object that's kept between scenes; one timer list here puts back the ones that last a few seconds.
// Looks only, on each PC by itself: nothing here is networked.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

public class EffectPool : MonoBehaviour
{
    private const int MaxSpare = 64;   // per kind; more than this put back at once are destroyed instead

    private static readonly Dictionary<string, ObjectPool<GameObject>> pools = new Dictionary<string, ObjectPool<GameObject>>();
    private static readonly List<(GameObject go, float at)> timers = new List<(GameObject go, float at)>();
    private static Transform holder;

    // Play Mode starts without a domain reload in this project (Enter Play Mode Options), so these lists outlive a
    // session: forget the last session's pools, whose objects were destroyed when it stopped.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pools.Clear();
        timers.Clear();
        holder = null;
    }

    /// <summary>One of this kind, switched on at position/rotation (no parent, scale 1, in the open scene). make builds
    /// a new one when none is spare; it's only used the first time a kind is asked for, so keep one look per kind.</summary>
    public static GameObject Get(string kind, System.Func<GameObject> make, Vector3 position, Quaternion rotation)
    {
        EnsureHolder();
        if (!pools.TryGetValue(kind, out ObjectPool<GameObject> pool))
        {
            pool = new ObjectPool<GameObject>(() => { GameObject g = make(); g.name = kind; g.SetActive(false); return g; },
                                              actionOnDestroy: g => { if (g != null) Destroy(g); },
                                              collectionCheck: false, defaultCapacity: 8, maxSize: MaxSpare);
            pools.Add(kind, pool);
        }
        GameObject go;
        do go = pool.Get(); while (go == null);   // a spare one destroyed by something else: skip it
        Transform t = go.transform;
        t.SetParent(null, false);
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());   // out of the kept-between-scenes holder
        t.SetPositionAndRotation(position, rotation);
        t.localScale = Vector3.one;   // a shot that stuck in something scaled came back with an odd scale
        go.SetActive(true);
        return go;
    }

    /// <summary>Puts it back now (switched off, ready for the next Get). Something not from the pool is destroyed.</summary>
    public static void Release(GameObject go)
    {
        if (go == null) return;
        for (int i = timers.Count - 1; i >= 0; i--) if (timers[i].go == go) timers.RemoveAt(i);
        PutBack(go);
    }

    /// <summary>Puts it back after this many seconds (a stuck shot, a case on the deck).</summary>
    public static void ReleaseAfter(GameObject go, float seconds)
    {
        if (go == null) return;
        EnsureHolder();
        for (int i = timers.Count - 1; i >= 0; i--) if (timers[i].go == go) timers.RemoveAt(i);
        timers.Add((go, Time.time + seconds));
    }

    private static void PutBack(GameObject go)
    {
        if (go == null) return;   // went with what it was stuck in, or with the scene
        if (holder != null && go.transform.parent == holder && !go.activeSelf) return;   // already spare
        if (holder == null || !pools.TryGetValue(go.name, out ObjectPool<GameObject> pool)) { Destroy(go); return; }
        go.SetActive(false);
        go.transform.SetParent(holder, false);
        pool.Release(go);
    }

    private static void EnsureHolder()
    {
        if (holder != null) return;
        var go = new GameObject("Effect Pool");
        DontDestroyOnLoad(go);
        go.AddComponent<EffectPool>();
        holder = go.transform;
    }

    // The timers run here, on the holder (always on), so a case or shot is put back even when what it sits in is
    // switched off.
    private void Update()
    {
        float now = Time.time;
        for (int i = timers.Count - 1; i >= 0; i--)
        {
            if (timers[i].at > now) continue;
            GameObject go = timers[i].go;
            timers.RemoveAt(i);
            PutBack(go);
        }
    }
}
