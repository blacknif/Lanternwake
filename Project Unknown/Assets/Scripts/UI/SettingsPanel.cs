// Lanternwake - SettingsPanel
// The Settings card, built in code so the main menu and the pause menu share one. Four tabs along the top:
//   AUDIO    master, music, effects, ambience (COZY's weather sounds), Bearing, voice chat, microphone; 0 = off
//   VIDEO    window, resolution, max FPS, V-Sync, field of view, quality
//   CONTROLS mouse, invert Y, subtitles, control hints
//   KEYS     every rebindable action: click its key, press the new key or mouse button (Esc cancels); a key that's
//            already used swaps over; RESET puts the defaults back
// Every change is applied and saved at once (GameSettings / FrameRate / Keybinds), no Apply button. Looks: .settings-*.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

public class SettingsPanel
{
    /// <summary>Settings → KEYS is waiting for a key (Esc then cancels it instead of closing the pause menu).</summary>
    public static bool CapturingKey => capturing != null || Time.frameCount <= captureEndedFrame;
    private static SettingsPanel capturing;
    private static int captureEndedFrame = -1;

    public VisualElement Root { get; }
    public bool IsOpen => Root.ClassListContains("open");

    private static readonly string[] TabNames = { "AUDIO", "VIDEO", "CONTROLS", "KEYS" };
    private readonly Button[] tabs = new Button[TabNames.Length];
    private readonly VisualElement[] pages = new VisualElement[TabNames.Length];
    private readonly List<Action> refreshers = new List<Action>();   // each control re-reads its value when shown
    private int tab;

    // KEYS
    private readonly Dictionary<Bind, Button> keyButtons = new Dictionary<Bind, Button>();
    private Bind waitingFor;
    private int waitingSince;
    private IVisualElementScheduledItem poll;

    private static readonly (Bind bind, string name)[] KeyRows =
    {
        (Bind.Forward, "Forward"), (Bind.Back, "Back"), (Bind.Left, "Left"), (Bind.Right, "Right"),
        (Bind.Jump, "Jump / Swim up"), (Bind.Sprint, "Sprint"), (Bind.SwimDown, "Swim down"),
        (Bind.Interact, "Interact"), (Bind.Use, "Use / Fire"), (Bind.Aim, "Aim / Flare"), (Bind.Reload, "Reload"), (Bind.Inspect, "Inspect"),
        (Bind.Drop, "Drop / Throw"), (Bind.Slot1, "Slot 1"), (Bind.Slot2, "Slot 2"), (Bind.Slot3, "Slot 3"),
        (Bind.Radar, "Radar"), (Bind.Mute, "Mute mic"),
    };

    public SettingsPanel()
    {
        Root = new VisualElement { name = "settings-card" };
        Root.AddToClassList("settings-card");

        var tabRow = new VisualElement();
        tabRow.AddToClassList("settings-tabs");
        Root.Add(tabRow);
        for (int i = 0; i < TabNames.Length; i++)
        {
            int t = i;
            tabs[i] = new Button(() => ShowTab(t)) { text = TabNames[i] };
            tabs[i].AddToClassList("settings-tab");
            tabRow.Add(tabs[i]);
            pages[i] = new VisualElement();
            pages[i].AddToClassList("settings-page");
            Root.Add(pages[i]);
        }

        BuildAudio(pages[0]);
        BuildVideo(pages[1]);
        BuildControls(pages[2]);
        BuildKeys(pages[3]);
        ShowTab(0);
    }

    public void SetOpen(bool open)
    {
        if (!open) StopWaiting();
        Root.EnableInClassList("open", open);
        if (open) Refresh();
    }

    private void ShowTab(int t)
    {
        StopWaiting();
        tab = t;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].EnableInClassList("selected", i == t);
            pages[i].style.display = i == t ? DisplayStyle.Flex : DisplayStyle.None;
        }
        Refresh();
    }

    // Shows the saved values (they may have changed in the other menu since this one was built).
    private void Refresh()
    {
        foreach (Action r in refreshers) r();
        ShowKeys();
    }

    // ============ AUDIO ============
    private void BuildAudio(VisualElement page)
    {
        AddSlider(page, "MASTER", 0f, 100f, () => GameSettings.MasterVolume * 100f, v => GameSettings.SetMasterVolume(v / 100f), Percent);
        AddSlider(page, "MUSIC", 0f, 100f, () => GameSettings.MusicVolume * 100f, v => GameSettings.SetMusicVolume(v / 100f), Percent);
        AddSlider(page, "EFFECTS", 0f, 100f, () => GameSettings.EffectsVolume * 100f, v => GameSettings.SetEffectsVolume(v / 100f), Percent);
        AddSlider(page, "WEATHER", 0f, 100f, () => GameSettings.AmbienceVolume * 100f, v => GameSettings.SetAmbienceVolume(v / 100f), Percent);
        AddSlider(page, "BEARING", 0f, 100f, () => GameSettings.BearingVolume * 100f, v => GameSettings.SetBearingVolume(v / 100f), Percent);
        AddSlider(page, "VOICE", 0f, 100f, () => GameSettings.VoiceVolume * 100f, v => GameSettings.SetVoiceVolume(v / 100f), Percent);

        BuildMic(page);
    }

    // Microphone: a button showing the mic in use; click = a list under it (Default + every mic plugged in, from
    // Windows in the main menu, from voice chat in a crew). A bar beside it moves when you talk. An unplugged pick
    // shows (and works as) Default until it's back. (Our own list, not a DropdownField: its pop-up lives outside the
    // card, where the theme's styles don't reach.)
    private Button micButton;
    private VisualElement micList, micFill;
    private float micListedAt;

    private void BuildMic(VisualElement page)
    {
        VisualElement row = Row(page, "MIC");
        micButton = new Button(ToggleMicList);
        micButton.AddToClassList("settings-choice");
        row.Add(micButton);
        var meter = new VisualElement();
        meter.AddToClassList("settings-meter");
        micFill = new VisualElement();
        micFill.AddToClassList("settings-meter-fill");
        meter.Add(micFill);
        row.Add(meter);

        micList = new ScrollView();
        micList.AddToClassList("settings-mic-list");
        micList.style.display = DisplayStyle.None;
        page.Add(micList);

        refreshers.Add(() => { micList.style.display = DisplayStyle.None; ShowMic(); });
        // The level bar (and a fresh look at what's plugged in every 2 s) while the AUDIO tab is showing.
        Root.schedule.Execute(MicTick).Every(80);
        Root.RegisterCallback<DetachFromPanelEvent>(_ => VoiceChat.StopMicCheck());
    }

    private static string MicShown() => VoiceChat.ChosenMicrophone() ?? "Default";

    private void ShowMic()
    {
        micButton.text = MicShown();
        micListedAt = Time.unscaledTime;
    }

    private void ToggleMicList()
    {
        bool open = micList.style.display == DisplayStyle.None;
        micList.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        if (!open) return;
        micList.Clear();
        var choices = new List<string> { "Default" };
        choices.AddRange(VoiceChat.Microphones());
        string shown = MicShown();
        foreach (string name in choices)
        {
            var item = new Button(() =>
            {
                GameSettings.SetMicrophone(name == "Default" ? "" : name);
                micList.style.display = DisplayStyle.None;
                ShowMic();
            }) { text = name };
            item.AddToClassList("settings-mic-item");
            item.EnableInClassList("selected", name == shown);
            micList.Add(item);
        }
    }

    private void MicTick()
    {
        if (!IsOpen || tab != 0) { VoiceChat.StopMicCheck(); micFill.style.width = Length.Percent(0f); return; }
        micFill.style.width = Length.Percent(100f * VoiceChat.MicLevel());
        if (micList.style.display == DisplayStyle.None && Time.unscaledTime - micListedAt > 2f) ShowMic();
    }

    private static string Percent(float v) => v < 0.5f ? "Off" : Mathf.RoundToInt(v).ToString();

    // ============ VIDEO ============
    private void BuildVideo(VisualElement page)
    {
        AddChoice(page, "WINDOW", () => GameSettings.SetFullscreen(!GameSettings.Fullscreen),
                  () => GameSettings.Fullscreen ? "Fullscreen" : "Windowed");

        AddChoice(page, "SIZE", () =>
        {
            List<Vector2Int> sizes = Sizes();
            if (sizes.Count == 0) return;
            int at = sizes.IndexOf(new Vector2Int(Screen.width, Screen.height));
            Vector2Int next = sizes[(at + 1) % sizes.Count];
            GameSettings.SetResolution(next.x, next.y);
        }, () => $"{Screen.width} × {Screen.height}");

        AddChoice(page, "MAX FPS", () =>
        {
            int at = Array.IndexOf(FrameRate.Choices, FrameRate.Cap);
            FrameRate.SetCap(FrameRate.Choices[(at + 1) % FrameRate.Choices.Length]);
        }, () => FrameRate.VSync ? "V-Sync" : FrameRate.Cap > 0 ? FrameRate.Cap.ToString() : "No cap");

        AddChoice(page, "V-SYNC", () => FrameRate.SetVSync(!FrameRate.VSync), () => FrameRate.VSync ? "On" : "Off");
        AddSlider(page, "VIEW", GameSettings.MinFov, GameSettings.MaxFov, () => GameSettings.FieldOfView, GameSettings.SetFieldOfView, v => Mathf.RoundToInt(v).ToString());
        AddChoice(page, "QUALITY", () => GameSettings.SetQuality((GameSettings.Quality + 1) % GameSettings.QualityNames.Length),
                  () => GameSettings.QualityNames[GameSettings.Quality]);
    }

    // The screen sizes this monitor offers, biggest first, without repeats (Screen.resolutions lists every refresh rate).
    private static List<Vector2Int> Sizes() =>
        Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct()
              .OrderByDescending(v => v.x * v.y).ToList();

    // ============ CONTROLS ============
    private void BuildControls(VisualElement page)
    {
        AddSlider(page, "MOUSE", GameSettings.MinMouse, GameSettings.MaxMouse, () => GameSettings.MouseSensitivity, GameSettings.SetMouseSensitivity, v => v.ToString("0.0"));
        AddChoice(page, "INVERT Y", () => GameSettings.SetInvertY(!GameSettings.InvertY), () => GameSettings.InvertY ? "On" : "Off");
        AddChoice(page, "SUBTITLES", () => GameSettings.SetSubtitles(!GameSettings.Subtitles), () => GameSettings.Subtitles ? "On" : "Off");
        AddChoice(page, "HINTS", () => GameSettings.SetShowHints(!GameSettings.ShowHints), () => GameSettings.ShowHints ? "On" : "Off");
    }

    // ============ KEYS ============
    private void BuildKeys(VisualElement page)
    {
        var list = new ScrollView(ScrollViewMode.Vertical);
        list.AddToClassList("settings-keys");
        page.Add(list);
        foreach ((Bind bind, string name) in KeyRows)
        {
            VisualElement row = Row(list, name);
            row.AddToClassList("settings-key-row");
            Bind b = bind;
            var key = new Button(() => StartWaiting(b));
            key.AddToClassList("settings-key");
            row.Add(key);
            keyButtons[b] = key;
        }
        var reset = new Button(() => { StopWaiting(); Keybinds.ResetAll(); ShowKeys(); }) { text = "RESET" };
        reset.AddToClassList("settings-reset");
        page.Add(reset);
    }

    private void ShowKeys()
    {
        foreach (KeyValuePair<Bind, Button> kv in keyButtons)
        {
            bool waiting = capturing == this && kv.Key == waitingFor;
            kv.Value.text = waiting ? "…" : Keybinds.Label(kv.Key);
            kv.Value.EnableInClassList("waiting", waiting);
        }
    }

    private void StartWaiting(Bind b)
    {
        waitingFor = b;
        waitingSince = Time.frameCount;   // the click that started this doesn't count as the new key
        capturing = this;
        ShowKeys();
        poll ??= Root.schedule.Execute(Poll).Every(0);
        poll.Resume();
    }

    private void StopWaiting()
    {
        if (capturing != this) return;
        capturing = null;
        captureEndedFrame = Time.frameCount + 1;   // this frame's Esc must not also close the pause menu
        poll?.Pause();
        ShowKeys();
    }

    // While waiting: the first key or mouse button pressed after the click becomes the new binding.
    private void Poll()
    {
        if (capturing != this || Time.frameCount <= waitingSince) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { StopWaiting(); return; }
        if (kb != null)
            foreach (KeyControl k in kb.allKeys)
                if (k.wasPressedThisFrame && !Keybinds.Reserved(k.keyCode)) { Keybinds.Set(waitingFor, Keybinds.Binding.Of(k.keyCode)); StopWaiting(); return; }
        if (mouse == null) return;
        int button = mouse.leftButton.wasPressedThisFrame ? 0 : mouse.rightButton.wasPressedThisFrame ? 1
                   : mouse.middleButton.wasPressedThisFrame ? 2 : mouse.backButton.wasPressedThisFrame ? 3
                   : mouse.forwardButton.wasPressedThisFrame ? 4 : -1;
        if (button >= 0) { Keybinds.Set(waitingFor, Keybinds.Binding.Mouse(button)); StopWaiting(); }
    }

    // ============ Building blocks ============
    private void AddSlider(VisualElement page, string label, float low, float high, Func<float> get, Action<float> set, Func<float, string> show)
    {
        VisualElement row = Row(page, label);
        var slider = new Slider(low, high);
        slider.AddToClassList("settings-slider");
        var value = new Label();
        value.AddToClassList("settings-value");
        slider.RegisterValueChangedCallback(evt => { set(evt.newValue); value.text = show(evt.newValue); });
        row.Add(slider);
        row.Add(value);
        refreshers.Add(() => { float v = get(); slider.SetValueWithoutNotify(v); value.text = show(v); });
    }

    // A button that shows the current choice; click = the next one.
    private Button AddChoice(VisualElement page, string label, Action next, Func<string> show)
    {
        VisualElement row = Row(page, label);
        var button = new Button();
        button.AddToClassList("settings-choice");
        button.clicked += () =>
        {
            next();
            button.text = show();
            button.schedule.Execute(() => button.text = show()).ExecuteLater(150);   // window size / mode land a frame later
        };
        row.Add(button);
        refreshers.Add(() => button.text = show());
        return button;
    }

    private static VisualElement Row(VisualElement parent, string label)
    {
        var row = new VisualElement();
        row.AddToClassList("settings-row");
        var text = new Label(label);
        text.AddToClassList("settings-label");
        row.Add(text);
        parent.Add(row);
        return row;
    }
}
