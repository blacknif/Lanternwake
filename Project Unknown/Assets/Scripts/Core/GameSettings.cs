// Lanternwake - GameSettings
// This PC's own settings (not part of any world save): volumes, microphone, mouse, invert Y, subtitles, control hints,
// field of view, graphics quality and the window. Kept in PlayerPrefs and applied as soon as the game starts; the
// Settings panel (main menu and pause menu) changes them. Max FPS and V-Sync live in FrameRate; keys in Keybinds.
// Music volume joins when the sound pass adds music.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GameSettings
{
    private const string MasterKey = "lw.settings.master", VoiceKey = "lw.settings.voice",
                         MouseKey = "lw.settings.mouse", MicKey = "lw.settings.mic", HintsKey = "lw.settings.hints",
                         InvertKey = "lw.settings.invertY", SubtitlesKey = "lw.settings.subtitles", FovKey = "lw.settings.fov",
                         QualityKey = "lw.settings.quality", MusicKey = "lw.settings.music", EffectsKey = "lw.settings.effects",
                         BearingKey = "lw.settings.bearing", AmbienceKey = "lw.settings.ambience";
    public const float MinFov = 60f, MaxFov = 100f;
    public static readonly string[] QualityNames = { "Low", "Medium", "High" };

    public const float MinMouse = 0.25f, MaxMouse = 3f;

    /// <summary>Everything the game plays, 0–1 (voice chat too, on top of its own slider).</summary>
    public static float MasterVolume { get; private set; } = 1f;
    /// <summary>Crewmates' voices, 0–1.</summary>
    public static float VoiceVolume { get; private set; } = 1f;
    /// <summary>Sound channels (SoundMix), 0–1 each; 0 = off.</summary>
    public static float MusicVolume { get; private set; } = 0.7f;
    public static float EffectsVolume { get; private set; } = 1f;
    public static float BearingVolume { get; private set; } = 1f;
    public static float AmbienceVolume { get; private set; } = 1f;
    /// <summary>Multiplies the look speed, MinMouse–MaxMouse (1 = as tuned on the player).</summary>
    public static float MouseSensitivity { get; private set; } = 1f;
    /// <summary>The microphone's name as voice chat lists it; empty = the system default.</summary>
    public static string Microphone { get; private set; } = "";

    /// <summary>Show the key + symbol hints on the right of the HUD.</summary>
    public static bool ShowHints { get; private set; } = true;

    public static bool InvertY { get; private set; }
    /// <summary>Bearing's lines as text at the bottom of the screen.</summary>
    public static bool Subtitles { get; private set; } = true;
    /// <summary>The first-person camera's vertical field of view (degrees).</summary>
    public static float FieldOfView { get; private set; } = 60f;
    /// <summary>0 Low, 1 Medium (the project's PC settings as they are), 2 High.</summary>
    public static int Quality { get; private set; } = 1;

    /// <summary>Something changed (VoiceChat re-applies its volume and mic).</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
        VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VoiceKey, 1f));
        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MouseKey, 1f), MinMouse, MaxMouse);
        Microphone = PlayerPrefs.GetString(MicKey, "");
        ShowHints = PlayerPrefs.GetInt(HintsKey, 1) == 1;
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.7f));
        EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
        BearingVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BearingKey, 1f));
        AmbienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceKey, 1f));
        InvertY = PlayerPrefs.GetInt(InvertKey, 0) == 1;
        Subtitles = PlayerPrefs.GetInt(SubtitlesKey, 1) == 1;
        FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(FovKey, 60f), MinFov, MaxFov);
        Quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 1), 0, 2);
        ApplyQuality();
        AudioListener.volume = MasterVolume;
    }

    public static void SetMasterVolume(float v)
    {
        MasterVolume = Mathf.Clamp01(v);
        AudioListener.volume = MasterVolume;
        PlayerPrefs.SetFloat(MasterKey, MasterVolume);
        Changed?.Invoke();
    }

    public static void SetVoiceVolume(float v)
    {
        VoiceVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(VoiceKey, VoiceVolume);
        Changed?.Invoke();
    }

    public static void SetMusicVolume(float v) { MusicVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(MusicKey, MusicVolume); Changed?.Invoke(); }
    public static void SetEffectsVolume(float v) { EffectsVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(EffectsKey, EffectsVolume); Changed?.Invoke(); }
    public static void SetBearingVolume(float v) { BearingVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(BearingKey, BearingVolume); Changed?.Invoke(); }
    public static void SetAmbienceVolume(float v) { AmbienceVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(AmbienceKey, AmbienceVolume); Changed?.Invoke(); }

    public static void SetMouseSensitivity(float v)
    {
        MouseSensitivity = Mathf.Clamp(v, MinMouse, MaxMouse);
        PlayerPrefs.SetFloat(MouseKey, MouseSensitivity);
        Changed?.Invoke();
    }

    public static void SetShowHints(bool on)
    {
        ShowHints = on;
        PlayerPrefs.SetInt(HintsKey, on ? 1 : 0);
        Changed?.Invoke();
    }

    public static void SetInvertY(bool on) { InvertY = on; PlayerPrefs.SetInt(InvertKey, on ? 1 : 0); Changed?.Invoke(); }
    public static void SetSubtitles(bool on) { Subtitles = on; PlayerPrefs.SetInt(SubtitlesKey, on ? 1 : 0); Changed?.Invoke(); }

    public static void SetFieldOfView(float v)
    {
        FieldOfView = Mathf.Clamp(v, MinFov, MaxFov);
        PlayerPrefs.SetFloat(FovKey, FieldOfView);
        Changed?.Invoke();   // PlayerSetup sets your camera
    }

    public static void SetQuality(int level)
    {
        Quality = Mathf.Clamp(level, 0, 2);
        PlayerPrefs.SetInt(QualityKey, Quality);
        ApplyQuality();
        Changed?.Invoke();
    }

    // ============ Window (a build only: the Editor's Game view ignores these) ============
    public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

    public static void SetFullscreen(bool on)
    {
        Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Changed?.Invoke();
    }

    public static void SetResolution(int width, int height)
    {
        Screen.SetResolution(width, height, Screen.fullScreenMode);
        Changed?.Invoke();
    }

    // Quality: Medium is the project's PC pipeline asset untouched. Low / High run on a copy of it (so the asset on disk
    // never changes, even in the Editor) with shorter / longer shadows, a lower render scale or smoother edges.
    private static UniversalRenderPipelineAsset original, tuned;
    private static RenderPipelineAsset originalOverride;
    private static float originalDetail;         // LOD bias: how far away things keep their detailed model

    private static void ApplyQuality()
    {
        if (original == null)
        {
            originalOverride = QualitySettings.renderPipeline;
            originalDetail = QualitySettings.lodBias;
            original = (originalOverride ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            // In the Editor the quality level's pipeline is a project setting: put it back when Play stops, so the
            // runtime copy never ends up saved in ProjectSettings.
            Application.quitting += () => { QualitySettings.lodBias = originalDetail; if (tuned != null) QualitySettings.renderPipeline = originalOverride; };
        }
        if (original == null) return;
        QualitySettings.lodBias = originalDetail * (Quality == 0 ? 0.6f : Quality == 2 ? 1.4f : 1f);
        if (Quality == 1) { if (tuned != null) QualitySettings.renderPipeline = originalOverride; return; }
        if (tuned == null) { tuned = UnityEngine.Object.Instantiate(original); tuned.name = original.name + " (settings)"; }
        bool low = Quality == 0;
        tuned.shadowDistance = low ? original.shadowDistance * 0.5f : original.shadowDistance * 1.6f;
        tuned.renderScale = low ? 0.8f : 1f;
        tuned.msaaSampleCount = low ? 1 : 4;
        QualitySettings.renderPipeline = tuned;
    }

    public static void SetMicrophone(string deviceName)
    {
        Microphone = deviceName ?? "";
        PlayerPrefs.SetString(MicKey, Microphone);
        Changed?.Invoke();
    }
}
