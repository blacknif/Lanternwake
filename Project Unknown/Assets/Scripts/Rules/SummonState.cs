// Lanternwake - SummonState
// The rules for summoning Old Snapjaw, in plain C# (unit-tested in Assets/Tests/EditMode): four key items, any one on
// any of the four coral pillars; once all four are in, one fight at a time can begin. Losing keeps the keys on the
// pillars (the crew wakes him again when ready); beating him ends it for good. SnapjawSummoning runs it on the host and
// keeps it in the world save as story flags ("summon:p0:k2" = key 2 on pillar 0, "summon:defeated").
using System;
using System.Collections.Generic;

public sealed class SummonState
{
    public const int Pillars = 4;
    public const string DefeatedFlag = "summon:defeated";

    private readonly int[] keyOnPillar = { -1, -1, -1, -1 };

    /// <summary>A fight is on (summoned and not yet lost or won).</summary>
    public bool Active { get; private set; }
    public bool Defeated { get; private set; }

    public static string PlacedFlag(int pillar, int key) => $"summon:p{pillar}:k{key}";

    /// <summary>Which key sits on a pillar (-1 = empty).</summary>
    public int KeyOnPillar(int pillar) => pillar >= 0 && pillar < Pillars ? keyOnPillar[pillar] : -1;

    public bool IsKeyPlaced(int key) => Array.IndexOf(keyOnPillar, key) >= 0;

    public int Filled
    {
        get { int n = 0; foreach (int k in keyOnPillar) if (k >= 0) n++; return n; }
    }

    public bool AllPlaced => Filled == Pillars;

    /// <summary>Puts a key on a pillar. False if the pillar is taken, the key is already on another pillar, either
    /// number is out of range, or he's already beaten.</summary>
    public bool Place(int pillar, int key)
    {
        if (Defeated || pillar < 0 || pillar >= Pillars || key < 0 || key >= Pillars) return false;
        if (keyOnPillar[pillar] >= 0 || IsKeyPlaced(key)) return false;
        keyOnPillar[pillar] = key;
        return true;
    }

    /// <summary>True once when the fight may start (all four in, no fight on, not beaten).</summary>
    public bool TryBeginFight()
    {
        if (!AllPlaced || Active || Defeated) return false;
        Active = true;
        return true;
    }

    /// <summary>The crew lost (he dug back in): the keys stay, and he can be woken again.</summary>
    public void OnFightLost() => Active = false;

    public void OnDefeated()
    {
        Active = false;
        Defeated = true;
    }

    /// <summary>What to keep in the save.</summary>
    public IEnumerable<string> ToFlags()
    {
        for (int p = 0; p < Pillars; p++)
            if (keyOnPillar[p] >= 0) yield return PlacedFlag(p, keyOnPillar[p]);
        if (Defeated) yield return DefeatedFlag;
    }

    /// <summary>Rebuilds it from the save (hasFlag = the world save's flag check). A fight is never saved as on.</summary>
    public static SummonState FromFlags(Func<string, bool> hasFlag)
    {
        var s = new SummonState();
        for (int p = 0; p < Pillars; p++)
            for (int k = 0; k < Pillars; k++)
                if (hasFlag(PlacedFlag(p, k))) s.Place(p, k);
        if (hasFlag(DefeatedFlag)) s.Defeated = true;
        return s;
    }
}
