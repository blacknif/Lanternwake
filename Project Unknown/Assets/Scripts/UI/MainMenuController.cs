// Lanternwake - MainMenuController (UI Toolkit, Panel Renderer). Lives in the MainMenu scene on the object with the Panel Renderer.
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

    private PanelRenderer panelRenderer;
    private int uiVersion;
    private TextField nameField, codeField;
    private Button hostButton, joinButton, soloButton, settingsButton, quitButton;
    private Label statusLabel;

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
        soloButton = root.Q<Button>("solo-button");
        settingsButton = root.Q<Button>("settings-button");
        quitButton = root.Q<Button>("quit-button");
        statusLabel = root.Q<Label>("status-label");

        root.Q<Label>("version-label").text = $"v{GameInfo.VERSION}";
        if (background != null) root.Q("screen").style.backgroundImage = new StyleBackground(background);

        nameField.value = PlayerPrefs.GetString(NameKey, "Sailor");
        codeField.textEdition.placeholder = "JOIN CODE";

        hostButton.clicked += OnHost;
        joinButton.clicked += OnJoin;
        soloButton.clicked += OnSolo;
        settingsButton.clicked += OnSettings;
        quitButton.clicked += OnQuit;

        SetStatus(status);
        SetBusy(busy);
    }

    private void OnHost() => _ = Run("Opening the harbour…", "Couldn't open a voyage", () => RelayConnector.Instance.HostAsync(solo: false));
    private void OnSolo() => _ = Run("Setting sail…", "Couldn't start a solo voyage", () => RelayConnector.Instance.HostAsync(solo: true));
    private void OnJoin()
    {
        if (codeField.value.Trim().Length < 6) { SetStatus("Type the 6-character join code from your host."); return; }
        _ = Run("Joining the crew…", "Couldn't find that voyage. Check the code and try again", () => RelayConnector.Instance.JoinAsync(codeField.value));
    }
    private void OnSettings() => SetStatus("Settings are coming in week 15.");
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
        hostButton.SetEnabled(!busy); joinButton.SetEnabled(!busy); soloButton.SetEnabled(!busy);
        nameField.SetEnabled(!busy); codeField.SetEnabled(!busy);
    }
}
