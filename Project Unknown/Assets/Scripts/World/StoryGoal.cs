// Lanternwake - StoryGoal
// Where the story stands and what the crew should head for next, worked out on every PC from things that are already
// synced (Old Snapjaw, the Shallows lighthouse, the Lens Stand), so guests know it too:
//   Stage 0 start → goal: Old Snapjaw's arena on Coral Steps
//   Stage 1 Snapjaw beaten → goal: the Shallows lighthouse (carry the Ember Heart there, then wake the lamp)
//   Stage 2 Shallows relit → goal: the Lens Stand at Driftwood Harbour (bring the Lens Shard home)
//   Stage 3 shard home → no goal yet (Mistwood comes after the Alpha)
// Bearing marks the goal on the map table from the start; relighting the Shallows teaches it Route Plotting: a
// dotted route on the map table and the goal on the radar too. Shop offers can wait for a stage (ShopOffer).
using UnityEngine;

public static class StoryGoal
{
    private static SnapjawBoss boss;
    private static Lighthouse shallows;
    private static float nextLook;

    private static void Find()
    {
        if (Time.unscaledTime < nextLook && (boss != null || shallows != null)) return;
        nextLook = Time.unscaledTime + 2f;
        boss = SnapjawBoss.All.Count > 0 ? SnapjawBoss.All[0] : null;
        shallows = Object.FindAnyObjectByType<Lighthouse>();
    }

    /// <summary>0 start · 1 Old Snapjaw beaten · 2 Shallows relit · 3 its Lens Shard is home.</summary>
    public static int Stage
    {
        get
        {
            Find();
            bool lit = shallows != null && shallows.Now == Lighthouse.Stage.Lit;
            if (lit && LensStand.Instance != null && LensStand.Instance.Placed >= 1) return 3;
            if (lit) return 2;
            if ((boss != null && boss.Now == SnapjawBoss.State.Beaten) || (shallows != null && shallows.Now == Lighthouse.Stage.HeartIn)) return 1;
            return 0;
        }
    }

    /// <summary>Bearing's Route Plotting (from the Shallows relit on): a dotted route and the goal on the radar.</summary>
    public static bool RoutePlotting => Stage >= 2;

    /// <summary>Where the crew should head now (false = nowhere yet).</summary>
    public static bool TryGetGoal(out Vector3 at)
    {
        at = default;
        Find();
        switch (Stage)
        {
            case 0:
                if (boss == null) return false;
                at = boss.ArenaCentre;
                return true;
            case 1:
                if (shallows == null) return false;
                at = shallows.transform.position;
                return true;
            case 2:
                if (LensStand.Instance == null) return false;
                at = LensStand.Instance.transform.position;
                return true;
            default:
                return false;
        }
    }
}
