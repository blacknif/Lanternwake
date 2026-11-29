// Lanternwake - SessionInfo: small shared notes that survive scene changes (join code, solo, messages for the menu).
using System;

public static class SessionInfo
{
    public static string JoinCode;
    public static bool IsSolo;
    public static bool CodeHidden;
    public static string PlayerName = "Sailor";
    public static int SaveSlot = -1;              // world-save slot the host picked (0–2); -1 = WorldSave's fallback slot
    public static int PreferredCrewColour = -1;   // CrewColours slot picked in the menu; -1 = no pick (host uses join order)

    public static event Action<string> MessageChanged;
    public static string PendingMessage { get; private set; }

    public static void SetMessage(string message) { PendingMessage = message; MessageChanged?.Invoke(message); }
    public static string ConsumeMessage() { string m = PendingMessage; PendingMessage = null; return m; }
}
