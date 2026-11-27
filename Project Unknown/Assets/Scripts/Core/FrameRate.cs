// Lanternwake - FrameRate
// Caps the game at 60 FPS so it doesn't run the graphics card flat out. Measured: uncapped, the GPU sat at 100 %
// (17 Nov); with V-Sync the build still ran at 150 FPS and 70 % GPU (18 Nov), because V-Sync follows the screen and
// the laptop's own panel refreshes at 120 Hz or more. A fixed cap works the same on every screen.
// FishNet also sets the frame rate itself the moment a game starts (ClientManager / ServerManager "Change Frame Rate",
// default: as fast as possible, 500), which quietly undid this cap in game (18 Nov). So RelayConnector hands FishNet
// the same cap through its own SetFrameRate.
// A Max FPS choice (30 / 60 / 120 / unlimited) comes with the settings menu: it will write the PlayerPrefs key below
// (0 = no cap) and call ApplyTo again.
using FishNet.Managing;
using UnityEngine;

public static class FrameRate
{
    public const int DefaultCap = 120;
    public const string MaxFpsPref = "Lanternwake.MaxFps";

    /// <summary>The cap in frames per second (0 = none).</summary>
    public static int Cap => Mathf.Max(0, PlayerPrefs.GetInt(MaxFpsPref, DefaultCap));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        QualitySettings.vSyncCount = 0;                     // Unity ignores the cap below while V-Sync is on
        Application.targetFrameRate = Cap > 0 ? Cap : -1;   // -1 = as fast as the GPU can
    }

    /// <summary>Gives FishNet the same cap, so starting or joining a game keeps it (FishNet's documented SetFrameRate).
    /// 0 = FishNet leaves the frame rate alone.</summary>
    public static void ApplyTo(NetworkManager networkManager)
    {
        Apply();
        if (networkManager == null) return;
        ushort cap = (ushort)Mathf.Min(Cap, 500);
        networkManager.ClientManager.SetFrameRate(cap);
        networkManager.ServerManager.SetFrameRate(cap);
    }
}
