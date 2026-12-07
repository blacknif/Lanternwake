// Lanternwake - FrameRate
// Caps the game at 60 FPS so it doesn't run the graphics card flat out. Measured: uncapped, the GPU sat at 100 %
// (17 Nov); with V-Sync the build still ran at 150 FPS and 70 % GPU (18 Nov), because V-Sync follows the screen and
// the laptop's own panel refreshes at 120 Hz or more. A fixed cap works the same on every screen.
// FishNet also sets the frame rate itself the moment a game starts (ClientManager / ServerManager "Change Frame Rate",
// default: as fast as possible, 500), which quietly undid this cap in game (18 Nov). So RelayConnector hands FishNet
// the same cap through its own SetFrameRate.
// Settings → VIDEO sets Max FPS (30 / 60 / 120 / 144 / no cap) and V-Sync through SetCap / SetVSync. With V-Sync on
// the screen sets the pace and the cap is ignored.
using FishNet.Managing;
using UnityEngine;

public static class FrameRate
{
    public const int DefaultCap = 120;
    public const string MaxFpsPref = "Lanternwake.MaxFps", VSyncPref = "Lanternwake.VSync";
    public static readonly int[] Choices = { 30, 60, 120, 144, 0 };

    public static bool VSync => PlayerPrefs.GetInt(VSyncPref, 0) == 1;

    public static void SetCap(int fps) { PlayerPrefs.SetInt(MaxFpsPref, Mathf.Max(0, fps)); ApplyTo(FishNet.InstanceFinder.NetworkManager); }
    public static void SetVSync(bool on) { PlayerPrefs.SetInt(VSyncPref, on ? 1 : 0); ApplyTo(FishNet.InstanceFinder.NetworkManager); }

    /// <summary>The cap in frames per second (0 = none).</summary>
    public static int Cap => Mathf.Max(0, PlayerPrefs.GetInt(MaxFpsPref, DefaultCap));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;         // Unity ignores the cap below while V-Sync is on
        Application.targetFrameRate = Cap > 0 && !VSync ? Cap : -1;   // -1 = as fast as the GPU can (or the screen, V-Sync)
    }

    /// <summary>Gives FishNet the same cap, so starting or joining a game keeps it (FishNet's documented SetFrameRate).
    /// 0 = FishNet leaves the frame rate alone.</summary>
    public static void ApplyTo(NetworkManager networkManager)
    {
        Apply();
        if (networkManager == null) return;
        ushort cap = VSync ? (ushort)0 : (ushort)Mathf.Min(Cap, 500);   // 0 = FishNet leaves it to V-Sync
        networkManager.ClientManager.SetFrameRate(cap);
        networkManager.ServerManager.SetFrameRate(cap);
    }
}
