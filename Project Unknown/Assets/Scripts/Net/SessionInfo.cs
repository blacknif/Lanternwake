// Lanternwake - SessionInfo: small shared notes that survive scene changes (join code, solo, messages for the menu).
using System;

public static class SessionInfo
{
    public static string JoinCode;
    public static bool IsSolo;
    public static bool CodeHidden;
    public static string PlayerName = "Sailor";

    public static event Action<string> MessageChanged;
    public static string PendingMessage { get; private set; }

    public static void SetMessage(string message) { PendingMessage = message; MessageChanged?.Invoke(message); }
    public static string ConsumeMessage() { string m = PendingMessage; PendingMessage = null; return m; }
}
