// Lanternwake - PlayerIdentity
// Each player's name and crew colour. Your PC sends what you chose in the main menu; the host checks it and hands out
// colours so no two players share one; SyncVars share the result with everyone (late joiners get it automatically).
// Paints the Keeper (KeeperLook) and fills the floating name tag (NameTag).
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Unity.Services.Authentication;
using UnityEngine;

public class PlayerIdentity : NetworkBehaviour
{
    [Tooltip("Player/Body/Keeper (KeeperLook) — painted in this player's crew colour.")]
    [SerializeField] private KeeperLook look;
    [Tooltip("The NameTag on this Player.")]
    [SerializeField] private NameTag nameTag;

    private const int MaxNameLength = 16;   // same as the main menu's name box

    private readonly SyncVar<string> playerName = new SyncVar<string>("Sailor");
    private readonly SyncVar<int> crewColour = new SyncVar<int>(-1);   // -1 until the host has decided
    private readonly SyncVar<string> serviceId = new SyncVar<string>("");   // their Unity sign-in PlayerId (= their voice's id)

    // Host only: every player currently in the game, to see which colours are taken.
    private static readonly List<PlayerIdentity> PlayersOnServer = new List<PlayerIdentity>();

    // Every PC: every player it can see (the voice chat's "who's talking" list).
    private static readonly List<PlayerIdentity> PlayersOnClient = new List<PlayerIdentity>();
    public static IReadOnlyList<PlayerIdentity> OnClients => PlayersOnClient;

    /// <summary>Host: every player in the game right now.</summary>
    public static IReadOnlyList<PlayerIdentity> OnServer => PlayersOnServer;
    /// <summary>Host: a player's name has arrived from their PC (WorldSave gives them back their saved hotbar).</summary>
    public static event System.Action<PlayerIdentity> NameArrived;
    /// <summary>Host: a player is leaving (WorldSave keeps their hotbar for when they come back).</summary>
    public static event System.Action<PlayerIdentity> Leaving;

    public string PlayerName => playerName.Value;
    public int CrewColour => CrewColours.Clamp(crewColour.Value);
    /// <summary>Their Unity sign-in PlayerId: VoiceChat knows who's talking by it.</summary>
    public string ServiceId => serviceId.Value;

    private void Awake()
    {
        // FishNet: subscribe to SyncVar changes in Awake, so the first values (on spawn) are caught too.
        playerName.OnChange += (_, _, _) => Show();
        crewColour.OnChange += (_, _, _) => Show();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        PlayersOnServer.Add(this);
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        Leaving?.Invoke(this);
        PlayersOnServer.Remove(this);   // their colour is free again
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        Show();
        if (!PlayersOnClient.Contains(this)) PlayersOnClient.Add(this);
        VoiceChat.SpeakingChanged += OnSpeakingChanged;
        if (base.IsOwner)
        {
            string id = "";
            try { if (AuthenticationService.Instance.IsSignedIn) id = AuthenticationService.Instance.PlayerId; }
            catch (System.Exception) { }   // services not started (an offline test): no voice to match anyway
            SendIdentityServerRpc(SessionInfo.PlayerName, SessionInfo.PreferredCrewColour, id);
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        PlayersOnClient.Remove(this);
        VoiceChat.SpeakingChanged -= OnSpeakingChanged;
    }

    // Their name tag shows when they talk.
    private void OnSpeakingChanged(string playerId, bool talking)
    {
        if (nameTag != null && playerId == serviceId.Value) nameTag.SetSpeaking(talking);
    }

    // Runs on the host. Never trust what a client sends: tidy the name and pick a free colour here.
    [ServerRpc]
    private void SendIdentityServerRpc(string wantedName, int wantedColour, string signInId)
    {
        serviceId.Value = signInId != null && signInId.Length <= 64 ? signInId : "";
        string clean = (wantedName ?? "").Trim();
        if (clean.Length == 0) clean = "Sailor";
        if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength);
        playerName.Value = clean;
        crewColour.Value = PickColour(wantedColour);
        NameArrived?.Invoke(this);
    }

    // Your pick if it's free; otherwise the next free colour after it. With no pick (-1) it starts at Default, so
    // players who didn't choose get Default, Yellow, Green, Red in join order.
    private int PickColour(int wanted)
    {
        var taken = new HashSet<int>();
        foreach (PlayerIdentity p in PlayersOnServer)
            if (p != this && p.crewColour.Value >= 0) taken.Add(p.crewColour.Value);

        int start = wanted >= 0 && wanted < CrewColours.Count ? wanted : CrewColours.Default;
        for (int i = 0; i < CrewColours.Count; i++)
        {
            int slot = (start + i) % CrewColours.Count;
            if (!taken.Contains(slot)) return slot;
        }
        return start;   // more players than colours: can't happen with the 4-player limit
    }

    private void Show()
    {
        int slot = CrewColours.Clamp(crewColour.Value);
        if (look != null) look.SetCrew(slot);
        if (nameTag != null) nameTag.Set(playerName.Value, CrewColours.Tag[slot]);
    }
}
