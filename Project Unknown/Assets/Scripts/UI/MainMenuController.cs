// Lanternwake - MainMenuController (UI Toolkit, Panel Renderer). Lives in the MainMenu scene on the object with the Panel Renderer.
// The menu is a plain list (Sail solo / Host a crew / Join a crew / Settings / Quit); Join a crew opens a small code ticket.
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
    private Button hostButton, joinButton, joinToggle, soloButton, settingsButton, quitButton;
    private VisualElement joinTicket;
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
        // Enter in the code box joins, like pressing JOIN.
        codeField.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) OnJoin();
        }, TrickleDown.TrickleDown);

        hostButton.clicked += OnHost;
        joinToggle.clicked += ToggleJoinTicket;
        joinButton.clicked += OnJoin;
        soloButton.clicked += OnSolo;
        settingsButton.clicked += OnSettings;
        quitButton.clicked += OnQuit;

        SetStatus(status);
        SetBusy(busy);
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
    // If someone in the crew already has your colour, the host gives you the next free one.
    private void PickColour(int slot)
    {
        crewColour = crewColour == slot ? -1 : slot;
        SessionInfo.PreferredCrewColour = crewColour;
        PlayerPrefs.SetInt(ColourKey, crewColour);
        ShowColourPick();
        SetStatus(crewColour < 0 ? "Crew colour: given out by join order." : $"Crew colour: {CrewColours.Names[crewColour]}.");
    }

    private void ShowColourPick()
    {
        for (int i = 0; i < swatches.Length; i++) swatches[i]?.EnableInClassList("selected", i == crewColour);
    }

    private void OnHost() => _ = Run("Opening the harbour…", "Couldn't open a voyage", () => RelayConnector.Instance.HostAsync(solo: false));
    private void OnSolo() => _ = Run("Setting sail…", "Couldn't start a solo voyage", () => RelayConnector.Instance.HostAsync(solo: true));
    private void OnJoin()
    {
        if (busy) return;
        if (codeField.value.Trim().Length < 6) { SetStatus("Join codes are 6 letters and numbers. Ask your host for theirs."); return; }
        _ = Run("Joining the crew…", "Couldn't find that voyage. Check the code and try again", () => RelayConnector.Instance.JoinAsync(codeField.value));
    }
    private void OnSettings() => SetStatus("Settings aren't in yet. They're coming in a later update.");

    // "Join a crew" opens (or closes) the little ticket where you type the host's code.
    private void ToggleJoinTicket()
    {
        bool open = !joinTicket.ClassListContains("open");
        joinTicket.EnableInClassList("open", open);
        joinToggle.parent.EnableInClassList("selected", open);   // the whole row (lantern + words) stays lit
        if (open) codeField.schedule.Execute(() => codeField.Focus());   // after the ticket has been laid out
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

    private async Task Run(string working, string failMessage, Func<Task> action)
    {
        if (RelayConnector.Instance == null) { SetStatus("Setup error: no RelayConnector on the NetworkManager."); return; }
        SaveName();
        SetBusy(true);
        SetStatus(working);
        LoadingScreen.ShowLoadingScreen(working.TrimEnd('…'));
        try { await action(); }                         // on success, FishNet's DefaultScene loads the Game scene
        catch (Exception e)
        {
            LoadingScreen.HideLoadingScreen();
            SetStatus($"{failMessage}.\n({e.Message})");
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

    private void SetStatus(string text)
    {
        status = text ?? "";
        if (statusLabel != null) statusLabel.text = status;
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
