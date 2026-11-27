// Lanternwake - MainMenuController (UI Toolkit, Panel Renderer). Lives in the MainMenu scene on the object with the Panel Renderer.
// The "sticker" menu (24 Nov): your name tag with the crew colours, then one-word buttons (Solo / Host / Join / Settings /
// Quit); Join opens a small ticket for the code. As few words as possible: a wrong code shakes the box instead of a
// sentence, Settings shows dimmed until it exists, and only real problems get a short note ("Disconnected").
// Panel Renderer calls OnUIReload (versioned) when the UI is built or live-reloaded; all element lookups happen there.
using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class MainMenuController : MonoBehaviour
{
    [SerializeField] private Texture2D background;
    private const string NameKey = "Lanternwake.PlayerName";
    private const string ColourKey = "Lanternwake.CrewColour";   // CrewColours slot, -1 = no pick

    private PanelRenderer panelRenderer;
    private int uiVersion;
    private TextField nameField, codeField;
    private VisualElement menu, joinTicket;
    private Button hostButton, joinButton, joinToggle, soloButton, settingsButton, quitButton;
    private Label statusLabel;
    private readonly Button[] swatches = new Button[CrewColours.Count];
    private int crewColour = -1;

    private string status = "";
    private bool busy;

    private void OnEnable()
    {
        panelRenderer = GetComponent<PanelRenderer>();
        panelRenderer.RegisterUIReloadCallback(OnUIReload);
        SessionInfo.MessageChanged += OnMessage;
        status = SessionInfo.ConsumeMessage() ?? "";

        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
    }

    private void OnDisable()
    {
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        SessionInfo.MessageChanged -= OnMessage;
    }

    // Called with a fresh root every time the UI is built, so we look everything up and wire it here.
    private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (version == uiVersion) return;            // UI already wired for this version (e.g. after disable/re-enable)
        uiVersion = version;

        menu = root.Q<VisualElement>("menu");
        nameField = root.Q<TextField>("name-field");
        codeField = root.Q<TextField>("code-field");
        hostButton = root.Q<Button>("host-button");
        joinButton = root.Q<Button>("join-button");
        joinToggle = root.Q<Button>("join-toggle");
        joinTicket = root.Q<VisualElement>("join-ticket");
        soloButton = root.Q<Button>("solo-button");
        settingsButton = root.Q<Button>("settings-button");
        quitButton = root.Q<Button>("quit-button");
        statusLabel = root.Q<Label>("status-label");

        root.Q<Label>("version-label").text = $"v{GameInfo.VERSION}";
        if (background != null) root.Q("screen").style.backgroundImage = new StyleBackground(background);

        nameField.value = PlayerPrefs.GetString(NameKey, "Sailor");
        nameField.textEdition.placeholder = "Sailor";
        nameField.RegisterCallback<FocusOutEvent>(_ => SaveName());   // the name is saved as soon as you click away
        BuildColourSwatches(root.Q<VisualElement>("crew-colours"));
        codeField.textEdition.placeholder = "······";
        // Codes are 6 capitals with no spaces: tidy whatever gets typed or pasted.
        codeField.RegisterValueChangedCallback(evt =>
        {
            string tidy = (evt.newValue ?? "").Replace(" ", "").ToUpperInvariant();
            if (tidy != evt.newValue) codeField.SetValueWithoutNotify(tidy);
        });
        // Enter in the code box joins, like pressing the arrow.
        codeField.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) OnJoin();
        }, TrickleDown.TrickleDown);

        hostButton.clicked += OnHost;
        joinToggle.clicked += ToggleJoinTicket;
        joinButton.clicked += OnJoin;
        soloButton.clicked += OnSolo;
        settingsButton.SetEnabled(false);   // not in yet: shown dimmed rather than explained
        quitButton.clicked += OnQuit;

        SetStatus(status);
        SetBusy(busy);
        // Slide everything in once it has been laid out (the .intro rules in Lanternwake.uss).
        menu?.schedule.Execute(() => menu.AddToClassList("in")).ExecuteLater(60);
    }

    // Four round swatches beside your name: Default (the Keeper's own blue jacket), Yellow, Green, Red.
    private void BuildColourSwatches(VisualElement row)
    {
        crewColour = PlayerPrefs.GetInt(ColourKey, -1);
        SessionInfo.PreferredCrewColour = crewColour;
        if (row == null) return;
        row.Clear();
        for (int i = 0; i < CrewColours.Count; i++)
        {
            int slot = i;
            var swatch = new Button(() => PickColour(slot)) { name = $"crew-colour-{slot}", tooltip = CrewColours.Names[slot] };
            swatch.AddToClassList("crew-swatch");
            swatch.style.backgroundColor = CrewColours.Swatch[slot];
            row.Add(swatch);
            swatches[slot] = swatch;
        }
        ShowColourPick();
    }

    // Click a colour to pick it; click it again to go back to "no pick" (the host then gives colours by join order).
    // If someone in the crew already has your colour, the host gives you the next free one. The picked one hops.
    private void PickColour(int slot)
    {
        crewColour = crewColour == slot ? -1 : slot;
        SessionInfo.PreferredCrewColour = crewColour;
        PlayerPrefs.SetInt(ColourKey, crewColour);
        ShowColourPick();
    }

    private void ShowColourPick()
    {
        for (int i = 0; i < swatches.Length; i++) swatches[i]?.EnableInClassList("selected", i == crewColour);
    }

    private void OnHost() => _ = Run("Couldn't host", () => RelayConnector.Instance.HostAsync(solo: false));
    private void OnSolo() => _ = Run("Couldn't start", () => RelayConnector.Instance.HostAsync(solo: true));

    private void OnJoin()
    {
        if (busy) return;
        if (codeField.value.Trim().Length < 6) { ShakeCode(); return; }   // codes are 6 letters and numbers
        _ = Run("Code not found", () => RelayConnector.Instance.JoinAsync(codeField.value));
    }

    // A short code: the box shakes and rims coral for a moment, instead of a sentence.
    private void ShakeCode()
    {
        codeField.AddToClassList("bad");
        float until = Time.unscaledTime + 0.35f;
        IVisualElementScheduledItem shake = null;
        shake = codeField.schedule.Execute(() =>
        {
            float left = until - Time.unscaledTime;
            codeField.style.translate = left > 0f ? new Translate(UnityEngine.Random.Range(-7f, 7f) * left / 0.35f, 0f) : new Translate(0f, 0f);
            if (left > 0f) return;
            shake.Pause();
            codeField.schedule.Execute(() => codeField.RemoveFromClassList("bad")).ExecuteLater(600);
        }).Every(16);
        codeField.Focus();
    }

    // "Join" opens (or closes) the little ticket where you type the host's code; it pops open, and JOIN stays amber.
    private void ToggleJoinTicket()
    {
        bool open = !joinTicket.ClassListContains("open");
        joinTicket.EnableInClassList("open", open);
        joinTicket.RemoveFromClassList("pop");
        joinToggle.EnableInClassList("selected", open);
        if (!open) return;
        joinTicket.schedule.Execute(() => joinTicket.AddToClassList("pop"));   // after it's been laid out
        codeField.schedule.Execute(() => codeField.Focus());
    }

    private void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnMessage(string message) { LoadingScreen.HideLoadingScreen(); SetStatus(message); SetBusy(false); }

    // The loading screen covers the menu while it connects; if it fails, a short note (the details go to the Console).
    private async Task Run(string failMessage, Func<Task> action)
    {
        if (RelayConnector.Instance == null) { SetStatus("Setup error: no RelayConnector on the NetworkManager"); return; }
        SaveName();
        SetBusy(true);
        SetStatus(null);
        LoadingScreen.ShowLoadingScreen();
        try { await action(); }   // on success, FishNet's DefaultScene loads the Game scene
        catch (Exception e)
        {
            LoadingScreen.HideLoadingScreen();
            SetStatus(failMessage);
            Debug.LogException(e);
            SetBusy(false);
        }
    }

    private void SaveName()
    {
        string name = nameField.value.Trim();
        if (string.IsNullOrEmpty(name)) name = "Sailor";
        nameField.value = name;
        SessionInfo.PlayerName = name;
        PlayerPrefs.SetString(NameKey, name);
    }

    // A short note under the buttons, only when there's something to say.
    private void SetStatus(string text)
    {
        status = text ?? "";
        if (statusLabel == null) return;
        statusLabel.text = status;
        statusLabel.EnableInClassList("show", status.Length > 0);
    }

    private void SetBusy(bool value)
    {
        busy = value;
        if (hostButton == null) return;
        hostButton.SetEnabled(!busy); joinButton.SetEnabled(!busy); joinToggle.SetEnabled(!busy); soloButton.SetEnabled(!busy);
        nameField.SetEnabled(!busy); codeField.SetEnabled(!busy);
        foreach (Button swatch in swatches) swatch?.SetEnabled(!busy);
    }
}
