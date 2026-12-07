// Lanternwake - VoiceChat
// Proximity voice between crewmates through Vivox (Unity Gaming Services, the same project as Relay). When you host
// or join a crew (not sailing solo) your PC joins one positional voice channel for that voyage, named after its join
// code: you hear crewmates at full volume up close, fading with distance, gone past 40 m (the Handheld Radio, later,
// will reach further). Open mic; M mutes you (a small "mic off" sign on the HUD). A crewmate's name tag shows when
// they're talking (PlayerIdentity matches Vivox's PlayerId with their sign-in ID), and the HUD lists who's talking
// bottom-left (you too, so you know your mic picks you up). Every PC does its own voice:
// nothing goes through FishNet. Made by RelayConnector on demand, survives scene changes.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

public class VoiceChat : MonoBehaviour
{
    // Vivox distance units = metres here.
    private const int AudibleDistance = 40;        // past this you can't hear them at all
    private const int ConversationalDistance = 3;  // full volume inside this
    private const float FadeStrength = 1f;
    private const float PositionInterval = 0.2f;   // how often your position is sent (s)

    private static VoiceChat instance;
    private static bool quitting;
    private static bool initialized;
    private static string wantedChannel, joinedChannel;

    /// <summary>Your mic is muted (M).</summary>
    public static bool Muted { get; private set; }
    /// <summary>Any PC: someone in the channel started or stopped talking (their sign-in PlayerId, talking).</summary>
    public static event Action<string, bool> SpeakingChanged;

    private static readonly Dictionary<string, bool> speaking = new Dictionary<string, bool>();
    private float nextPosition, nextList;
    private readonly List<string> talkingNames = new List<string>();
    private readonly List<Color> talkingColours = new List<Color>();

    /// <summary>Is this player (sign-in PlayerId) talking right now?</summary>
    public static bool IsSpeaking(string playerId) =>
        !string.IsNullOrEmpty(playerId) && speaking.TryGetValue(playerId, out bool on) && on;

    // ============ Joining and leaving (RelayConnector calls these) ============
    /// <summary>Join this voyage's voice channel (after hosting or joining by code). Never throws: no voice is not a reason
    /// to stop the game.</summary>
    public static async void JoinVoyage(string joinCode, string displayName)
    {
        if (string.IsNullOrEmpty(joinCode)) return;
        Ensure();
        wantedChannel = "lw" + joinCode.Trim().ToLowerInvariant();
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!initialized)
            {
                await VivoxService.Instance.InitializeAsync();
                initialized = true;
                Subscribe();
            }
            if (!VivoxService.Instance.IsLoggedIn)
                await VivoxService.Instance.LoginAsync(new LoginOptions
                {
                    DisplayName = string.IsNullOrEmpty(displayName) ? "Sailor" : displayName,
                    ParticipantUpdateFrequency = ParticipantPropertyUpdateFrequency.FivePerSecond,
                });
            if (wantedChannel == null) return;   // left again while logging in
            await VivoxService.Instance.JoinPositionalChannelAsync(wantedChannel, ChatCapability.AudioOnly,
                new Channel3DProperties(AudibleDistance, ConversationalDistance, FadeStrength, AudioFadeModel.InverseByDistance));
            ApplyMute();
            ApplySettings();
            Debug.Log($"[Voice] In the crew's voice channel ({wantedChannel}).");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Voice] Couldn't start voice chat: {e.Message}");
        }
    }

    /// <summary>Leave the voice channel (leaving the voyage, or disconnected).</summary>
    public static async void LeaveVoyage()
    {
        wantedChannel = null;
        joinedChannel = null;
        speaking.Clear();
        // Quitting: Vivox shuts itself down (leaving then only logs "SDK was uninitialized").
        if (quitting || !initialized || !VivoxService.Instance.IsLoggedIn) return;
        try
        {
            await VivoxService.Instance.LeaveAllChannelsAsync();
            await VivoxService.Instance.LogoutAsync();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Voice] Leaving voice chat: {e.Message}");
        }
    }

    private static void Ensure()
    {
        if (instance != null) return;
        Application.quitting += () => quitting = true;
        var go = new GameObject("VoiceChat");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<VoiceChat>();
        GameSettings.Changed += ApplySettings;
    }

    // ============ Settings (GameSettings: voice volume, master volume, microphone) ============
    /// <summary>Voice chat is running (in a crew), so the microphone list is known.</summary>
    public static bool Ready => initialized && !quitting && VivoxService.Instance.IsLoggedIn;

    // Vivox lists Windows' default devices as entries of their own; the settings show them as one "Default" choice.
    private const string VivoxDefault = "Default System Device";
    private static bool IsVivoxSpecial(string name) => name.StartsWith("Default ") || name == "No Device";

    /// <summary>The microphones plugged in (without the default entry): Vivox's list while voice chat runs, else
    /// Windows' own (so you can pick one in the main menu, before joining a crew).</summary>
    public static List<string> Microphones()
    {
        var names = new List<string>();
        if (Ready)
        {
            foreach (VivoxInputDevice d in VivoxService.Instance.AvailableInputDevices)
                if (!IsVivoxSpecial(d.DeviceName)) names.Add(d.DeviceName);
        }
        else names.AddRange(Microphone.devices);
        return names;
    }

    /// <summary>Two names for the same microphone? Windows and Vivox may word them a little differently (one cut
    /// short), so a name that starts the other counts too.</summary>
    public static bool SameMic(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The saved microphone if it's plugged in, else null (= the default one is used).</summary>
    public static string ChosenMicrophone()
    {
        string saved = GameSettings.Microphone;
        if (string.IsNullOrEmpty(saved)) return null;
        foreach (string m in Microphones()) if (SameMic(m, saved)) return m;
        return null;
    }

    /// <summary>The microphone in use right now, or "" if unknown.</summary>
    public static string ActiveMicrophone => Ready && VivoxService.Instance.ActiveInputDevice != null
        ? VivoxService.Instance.ActiveInputDevice.DeviceName : "";

    private static VivoxInputDevice FindDevice(string name)
    {
        foreach (VivoxInputDevice d in VivoxService.Instance.AvailableInputDevices)
            if (d.DeviceName == name) return d;
        foreach (VivoxInputDevice d in VivoxService.Instance.AvailableInputDevices)
            if (!IsVivoxSpecial(d.DeviceName) && SameMic(d.DeviceName, name)) return d;
        return null;
    }

    // Vivox's own volume scale is -50..+50 with 0 = normal; the slider's 0 maps to -50 (nearly silent), 1 to normal.
    // Master volume counts too: Vivox plays outside Unity's AudioListener, so it wouldn't follow it on its own.
    private static async void ApplySettings()
    {
        if (!Ready) return;
        try
        {
            VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-50f, 0f, GameSettings.VoiceVolume * GameSettings.MasterVolume)));
            // The saved mic if it's plugged in; otherwise (Default, or unplugged) Windows' default one. Runs again when
            // a mic is plugged in or out, so an unplugged mic falls back and comes back by itself.
            string wanted = GameSettings.Microphone;
            VivoxInputDevice device = string.IsNullOrEmpty(wanted) ? null : FindDevice(wanted);
            bool fallback = device == null && !string.IsNullOrEmpty(wanted);
            if (device == null) device = FindDevice(VivoxDefault);
            if (device == null || device.DeviceName == ActiveMicrophone) return;
            if (fallback) Debug.Log($"[Voice] \"{wanted}\" isn't plugged in: using the default mic.");
            await VivoxService.Instance.SetActiveInputDeviceAsync(device);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Voice] Couldn't apply the voice settings: {e.Message}");
        }
    }

    private static void Subscribe()
    {
        IVivoxService v = VivoxService.Instance;
        v.ChannelJoined += name => { if (name == wantedChannel) joinedChannel = name; };
        v.ChannelLeft += name => { if (name == joinedChannel) joinedChannel = null; };
        v.ParticipantAddedToChannel += p => p.ParticipantSpeechDetected += () => SetSpeaking(p.PlayerId, p.SpeechDetected);
        v.ParticipantRemovedFromChannel += p => SetSpeaking(p.PlayerId, false);
        v.AvailableInputDevicesChanged += ApplySettings;   // a mic plugged in or out
    }

    // ============ The settings' level bar ============
    // In a crew: Vivox's own measure of your voice (what your crew actually gets). Otherwise (main menu, solo) Unity
    // listens to the chosen mic itself while the AUDIO tab is open, so you can check it before you join anyone.
    private static AudioClip checkClip;
    private static string checkDevice;
    private static readonly float[] checkSamples = new float[512];

    /// <summary>How loud your mic is right now, 0..1. Starts listening if needed (StopMicCheck when hidden).</summary>
    public static float MicLevel()
    {
        if (Ready && joinedChannel != null && VivoxService.Instance.ActiveChannels.TryGetValue(joinedChannel, out var people))
        {
            StopMicCheck();
            foreach (VivoxParticipant p in people) if (p.IsSelf) return Muted ? 0f : (float)p.AudioEnergy;
            return 0f;
        }
        if (Microphone.devices.Length == 0) return 0f;
        string device = ChosenMicrophone();   // null = Windows' default
        if (checkClip == null || device != checkDevice || !Microphone.IsRecording(checkDevice))
        {
            StopMicCheck();
            checkDevice = device;
            checkClip = Microphone.Start(device, true, 1, 16000);
            if (checkClip == null) return 0f;
        }
        int at = Microphone.GetPosition(checkDevice) - checkSamples.Length;
        if (at < 0) return 0f;   // just started (or wrapped): next time
        checkClip.GetData(checkSamples, at);
        float sum = 0f;
        foreach (float x in checkSamples) sum += x * x;
        float rms = Mathf.Sqrt(sum / checkSamples.Length);
        // Loudness the way ears hear it: -50 dB (a quiet room) = empty, -10 dB (talking close) = full.
        return Mathf.InverseLerp(-50f, -10f, 20f * Mathf.Log10(Mathf.Max(rms, 1e-5f)));
    }

    /// <summary>Stop listening for the level bar (settings closed, other tab).</summary>
    public static void StopMicCheck()
    {
        if (checkClip == null) return;
        Microphone.End(checkDevice);
        Destroy(checkClip);
        checkClip = null;
    }

    private static void SetSpeaking(string playerId, bool on)
    {
        if (string.IsNullOrEmpty(playerId)) return;
        if (speaking.TryGetValue(playerId, out bool was) && was == on) return;
        speaking[playerId] = on;
        SpeakingChanged?.Invoke(playerId, on);
    }

    private static void ApplyMute()
    {
        if (!initialized) return;
        if (Muted) VivoxService.Instance.MuteInputDevice();
        else VivoxService.Instance.UnmuteInputDevice();
        GameHud.SetMicOff(Muted && joinedChannel != null);
    }

    // ============ Every frame: your position for the 3D voice, and the mute key ============
    private void Update()
    {
        if (joinedChannel == null) { GameHud.SetMicOff(false); GameHud.SetTalking(null, null); return; }
        if (Time.unscaledTime >= nextList) { nextList = Time.unscaledTime + 0.1f; ShowWhoIsTalking(); }

        Keyboard kb = Keyboard.current;
        bool inMenu = PlayerInteractor.Local != null && PlayerInteractor.Local.Movement != null && PlayerInteractor.Local.Movement.InUIMode;
        if (kb != null && Keybinds.Pressed(Bind.Mute) && !inMenu)
        {
            Muted = !Muted;
            ApplyMute();
        }
        GameHud.SetMicOff(Muted);

        if (Time.unscaledTime < nextPosition) return;
        nextPosition = Time.unscaledTime + PositionInterval;
        Camera cam = Camera.main;
        if (cam == null) return;
        // Your mouth and ears are both at your camera (your head); facing where you look.
        Transform t = cam.transform;
        try { VivoxService.Instance.Set3DPosition(t.position, t.position, t.forward, t.up, joinedChannel); }
        catch (Exception e) { Debug.LogWarning($"[Voice] Position update failed: {e.Message}"); nextPosition = Time.unscaledTime + 2f; }
    }

    // The HUD's list: everyone in the game whose voice is active right now, in their crew colour.
    private void ShowWhoIsTalking()
    {
        talkingNames.Clear();
        talkingColours.Clear();
        foreach (PlayerIdentity p in PlayerIdentity.OnClients)
        {
            if (p == null || !IsSpeaking(p.ServiceId)) continue;
            talkingNames.Add(p.PlayerName);
            talkingColours.Add(CrewColours.Tag[p.CrewColour]);
        }
        GameHud.SetTalking(talkingNames, talkingColours);
    }

    private void OnApplicationQuit() => quitting = true;
}
