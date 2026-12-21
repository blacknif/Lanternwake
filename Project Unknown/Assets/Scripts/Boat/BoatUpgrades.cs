// Lanternwake - BoatUpgrades
// The crew's upgrades: Engine, Hull and Lantern for the boat, and the Harpoon Gun (everyone's), each Tier 1 (start) to 3. Bought in the shop (upgrade cards,
// ShopOffer), kept in the world save, the same for everyone. The host raises a tier; every PC reads it:
//   Engine  - top speed and pick-up (BoatEngine);
//   Hull    - a harder bump is needed to spring a leak, water comes in slower, T3 fewer leaks at once (BoatLeaks);
//   Lantern - how far the mast lantern keeps the Fog back around the boat (BoatLantern, FogLayer);
//   Harpoon - every Harpoon Gun's damage, rope length and reel speed (WeaponData.HitDamage / Rope / Reel), and brass
//             bands on it to show the tier (PlayerWeapons).
// The numbers for each tier are below (one place to tune them). A scene object "BoatUpgrades" (NetworkObject + this),
// made by Lanternwake → Economy → Add Boat Upgrades.
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum UpgradeLine { None, Engine, Hull, Lantern, Harpoon }   // add new lines at the end (cards store the number)

public class BoatUpgrades : NetworkBehaviour
{
    public const int MaxTier = 3;

    [Header("Engine (Tier 1, 2, 3)")]
    [Tooltip("Top speed and pick-up, times the BoatEngine's own numbers.")]
    [SerializeField] private float[] engineSpeed = { 1f, 1.2f, 1.4f };
    [Header("Hull (Tier 1, 2, 3)")]
    [Tooltip("Added to how hard a bump must be to spring a leak (m/s).")]
    [SerializeField] private float[] hullBumpBonus = { 0f, 1f, 2f };
    [Tooltip("Times how long one leak takes to fill the boat (slower water).")]
    [SerializeField] private float[] hullFillSlower = { 1f, 1.47f, 2f };
    [Tooltip("Taken off the most leaks the boat can have at once.")]
    [SerializeField] private int[] hullFewerLeaks = { 0, 0, 1 };
    [Header("Lantern (Tier 1, 2, 3)")]
    [Tooltip("How far the mast lantern keeps the Fog back around the boat (m). Doubled where the lighthouse is relit.")]
    [SerializeField] private float[] lanternClear = { 12f, 18f, 25f };
    [Header("Harpoon (Tier 1 = the Harpoon Gun's own numbers; Tier 2, 3)")]
    [Tooltip("Damage per harpoon at Tier 2 and Tier 3.")]
    [SerializeField] private float[] harpoonDamage = { 4f, 7f };
    [Tooltip("Rope length (m) at Tier 2 and Tier 3.")]
    [SerializeField] private float[] harpoonRope = { 30f, 35f };
    [Tooltip("Reel speed (m/s) at Tier 2 and Tier 3.")]
    [SerializeField] private float[] harpoonReel = { 6f, 7f };

    public static BoatUpgrades Instance { get; private set; }

    private readonly SyncVar<byte> engine = new SyncVar<byte>(1);
    private readonly SyncVar<byte> hull = new SyncVar<byte>(1);
    private readonly SyncVar<byte> lantern = new SyncVar<byte>(1);
    private readonly SyncVar<byte> harpoon = new SyncVar<byte>(1);
    private List<string> pendingLoad;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (pendingLoad != null) { Apply(pendingLoad); pendingLoad = null; }
    }

    // ============ Reading (every PC) ============
    /// <summary>The crew's tier on this line (1 with no upgrades object in the scene).</summary>
    public static int Tier(UpgradeLine line)
    {
        if (Instance == null) return 1;
        return line switch
        {
            UpgradeLine.Engine => Instance.engine.Value,
            UpgradeLine.Hull => Instance.hull.Value,
            UpgradeLine.Lantern => Instance.lantern.Value,
            UpgradeLine.Harpoon => Instance.harpoon.Value,
            _ => 1,
        };
    }

    public static float EngineScale => Pick(Instance?.engineSpeed, UpgradeLine.Engine, 1f);
    public static float HullBumpBonus => Pick(Instance?.hullBumpBonus, UpgradeLine.Hull, 0f);
    public static float HullFillScale => Pick(Instance?.hullFillSlower, UpgradeLine.Hull, 1f);
    public static int HullFewerLeaks => Instance == null || Instance.hullFewerLeaks == null || Instance.hullFewerLeaks.Length == 0 ? 0
        : Instance.hullFewerLeaks[Mathf.Clamp(Tier(UpgradeLine.Hull) - 1, 0, Instance.hullFewerLeaks.Length - 1)];
    public static float LanternClear => Pick(Instance?.lanternClear, UpgradeLine.Lantern, 12f);
    /// <summary>A harpoon's damage / rope / reel speed at the crew's Harpoon tier (own = the gun's Tier 1 number).</summary>
    public static float HarpoonDamage(float own) => Upgraded(Instance?.harpoonDamage, own);
    public static float HarpoonRope(float own) => Upgraded(Instance?.harpoonRope, own);
    public static float HarpoonReel(float own) => Upgraded(Instance?.harpoonReel, own);

    // Tier 1 keeps the weapon's own number; Tier 2 and 3 take the table's (it holds only those two).
    private static float Upgraded(float[] tiers2And3, float own)
    {
        int tier = Tier(UpgradeLine.Harpoon);
        if (tier <= 1 || tiers2And3 == null || tiers2And3.Length == 0) return own;
        return Mathf.Max(own, tiers2And3[Mathf.Clamp(tier - 2, 0, tiers2And3.Length - 1)]);
    }

    private static float Pick(float[] table, UpgradeLine line, float fallback)
    {
        if (table == null || table.Length == 0) return fallback;
        return table[Mathf.Clamp(Tier(line) - 1, 0, table.Length - 1)];
    }

    /// <summary>"Engine II" etc. (a tier past 3 shows as III).</summary>
    public static string Label(UpgradeLine line, int tier) => $"{line} {(tier <= 1 ? "I" : tier == 2 ? "II" : "III")}";

    // ============ Host ============
    /// <summary>Host: one tier up on this line (false if already at Tier 3).</summary>
    public bool Raise(UpgradeLine line)
    {
        if (!IsServerInitialized) return false;
        SyncVar<byte> v = line == UpgradeLine.Engine ? engine : line == UpgradeLine.Hull ? hull : line == UpgradeLine.Lantern ? lantern
                        : line == UpgradeLine.Harpoon ? harpoon : null;
        if (v == null || v.Value >= MaxTier) return false;
        v.Value++;
        return true;
    }

    /// <summary>Host: the tiers from a loaded save ("engine:2", ...). Waits if the network isn't up yet.</summary>
    public void LoadSave(List<string> saved)
    {
        if (saved == null) return;
        if (IsServerInitialized) Apply(saved);
        else pendingLoad = new List<string>(saved);
    }

    private void Apply(List<string> saved)
    {
        foreach (string s in saved)
        {
            string[] parts = s.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int t)) continue;
            byte tier = (byte)Mathf.Clamp(t, 1, MaxTier);
            switch (parts[0])
            {
                case "engine": engine.Value = tier; break;
                case "hull": hull.Value = tier; break;
                case "lantern": lantern.Value = tier; break;
                case "harpoon": harpoon.Value = tier; break;
            }
        }
    }

    /// <summary>Host: what to write in the save.</summary>
    public List<string> SaveList() => new List<string>
    {
        "engine:" + engine.Value, "hull:" + hull.Value, "lantern:" + lantern.Value, "harpoon:" + harpoon.Value,
    };

#if UNITY_EDITOR
    [ContextMenu("Test: Raise Engine")] private void TestEngine() => Raise(UpgradeLine.Engine);
    [ContextMenu("Test: Raise Hull")] private void TestHull() => Raise(UpgradeLine.Hull);
    [ContextMenu("Test: Raise Lantern")] private void TestLantern() => Raise(UpgradeLine.Lantern);
    [ContextMenu("Test: Raise Harpoon")] private void TestHarpoon() => Raise(UpgradeLine.Harpoon);
    [ContextMenu("Test: Back To Tier 1")]
    private void TestReset()
    {
        if (!IsServerInitialized) return;
        engine.Value = 1; hull.Value = 1; lantern.Value = 1; harpoon.Value = 1;
    }
#endif
}
