// Lanternwake - RelayConnector (lives on the NetworkManager, survives scene changes)
// Signs in to Unity Services, hosts or joins a voyage through Unity Relay with a join code, and handles leaving.
// FishNet's DefaultScene component then moves everyone between MainMenu (offline) and Game (online).
// Solo needs no internet: no sign-in, no Relay, no voice. The host listens only on this PC (127.0.0.1), so nobody
// else can join; the world saves are the same slots as hosted voyages.
using System.Threading.Tasks;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

public class RelayConnector : MonoBehaviour
{
    public static RelayConnector Instance { get; private set; }
    /// <summary>The host is about to end the voyage (Leave): last chance to save.</summary>
    public static event System.Action BeforeLeave;

    [SerializeField] private NetworkManager networkManager;
    [SerializeField] private int maxGuests = 3;          // host + 3 friends = 4 players
    private const string ConnectionType = "dtls";       // encrypted UDP

    private bool leaving, wasConnected;

    /// <summary>Thrown when hosting or joining needs the internet and there isn't any (the menu shows "Offline").</summary>
    public class OfflineException : System.Exception { public OfflineException() : base("No internet connection.") { } }

    private void Start()
    {
        // Duplicate NetworkManagers (from reloading MainMenu) are destroyed by FishNet before Start, so this is the real one.
        Instance = this;
        if (networkManager == null) networkManager = GetComponent<NetworkManager>();
        networkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        FrameRate.ApplyTo(networkManager);   // FishNet would otherwise lift the 60 FPS cap when a game starts
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (networkManager != null && networkManager.ClientManager != null)
            networkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
    }

    private bool IsBusy => networkManager.IsServerStarted || networkManager.IsClientStarted;
    private UnityTransport Transport => networkManager.TransportManager.GetTransport<UnityTransport>();

    private async Task SignInAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
        {
#if UNITY_EDITOR
            // Editor/virtual test players each need their own profile, or they share one player ID.
            AuthenticationService.Instance.SwitchProfile("tester" + Random.Range(0, 99999));
#endif
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    /// Host a voyage through Relay (friends join with the code), or Solo: a game on this PC only, no internet needed.
    public async Task HostAsync(bool solo)
    {
        if (IsBusy) return;
        if (solo) { StartSolo(); return; }
        if (Application.internetReachability == NetworkReachability.NotReachable) throw new OfflineException();
        await SignInAsync();
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxGuests);
        string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

        SessionInfo.JoinCode = code; SessionInfo.IsSolo = solo; SessionInfo.CodeHidden = false;
        Transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        leaving = false;
        networkManager.ServerManager.StartConnection();   // host = server...
        networkManager.ClientManager.StartConnection();   // ...and a player
        if (!solo) VoiceChat.JoinVoyage(code, SessionInfo.PlayerName);   // crewmates talk; nobody to hear solo
    }

    public async Task JoinAsync(string code)
    {
        if (IsBusy) return;
        if (Application.internetReachability == NetworkReachability.NotReachable) throw new OfflineException();
        code = code.Trim().ToUpperInvariant();
        await SignInAsync();
        JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);

        SessionInfo.JoinCode = code; SessionInfo.IsSolo = false; SessionInfo.CodeHidden = false;
        Transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        leaving = false;
        networkManager.ClientManager.StartConnection();
        VoiceChat.JoinVoyage(code, SessionInfo.PlayerName);
    }

    // Solo: host and player on this PC over the loopback address. A random port, so a second test copy (Multiplayer
    // Play Mode) can run its own solo game at the same time.
    private void StartSolo()
    {
        SessionInfo.JoinCode = ""; SessionInfo.IsSolo = true; SessionInfo.CodeHidden = false;
        Transport.SetConnectionData("127.0.0.1", (ushort)Random.Range(20000, 40000), "127.0.0.1");
        leaving = false;
        networkManager.ServerManager.StartConnection();
        networkManager.ClientManager.StartConnection();
    }

    /// Leave the voyage. If you're the host, this ends it for everyone.
    public void Leave()
    {
        if (networkManager.IsServerStarted) BeforeLeave?.Invoke();   // the host's world save, while the world still exists
        leaving = true;
        VoiceChat.LeaveVoyage();
        if (networkManager.IsServerStarted) networkManager.ServerManager.StopConnection(true);
        if (networkManager.IsClientStarted) networkManager.ClientManager.StopConnection();
    }

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            wasConnected = true;
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            VoiceChat.LeaveVoyage();
            if (!leaving)
                SessionInfo.SetMessage(wasConnected ? "Disconnected" : "Couldn't connect");   // few words (Chu, 24 Nov)
            wasConnected = false; leaving = false;
        }
    }
}
