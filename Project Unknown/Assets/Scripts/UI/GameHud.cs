// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene: join code (copy/hide), version, Leave,
// the crosshair, the "E  Take the helm" prompt and the helm gauge.
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class GameHud : MonoBehaviour
{
    private static GameHud instance;

    private PanelRenderer panelRenderer;
    private int uiVersion;
    private Label codeLabel;
    private Button copyButton, hideButton, leaveButton;
    private VisualElement promptRow, gaugeRow;
    private Label promptKey, promptText, gaugeGear, gaugeSpeed;

    // Last values asked for, so the UI only changes when something actually changes (and survives a UI reload).
    private string prompt, promptKeyText = "E", gear, speed;
    private bool promptUsable;

    private void OnEnable()
    {
        instance = this;
        panelRenderer = GetComponent<PanelRenderer>();
        panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    private void OnDisable()
    {
        if (instance == this) instance = null;
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
    }

    // "E  Take the helm". usable = false shows the text without the key (e.g. "Someone is at the helm"). null hides it.
    // key is the letter on the key cap (E by default; R for "Hold to return to the boat").
    public static void SetPrompt(string text, bool usable, string key = "E")
    {
        if (instance == null || (instance.prompt == text && instance.promptUsable == usable && instance.promptKeyText == key)) return;
        instance.prompt = text;
        instance.promptUsable = usable;
        instance.promptKeyText = key;
        instance.ShowPrompt();
    }

    // Helm gauge: a status word ("Ahead", "Drifting"…) and the speed text. null hides it.
    public static void SetGauge(string gearText, string speedText)
    {
        if (instance == null || (instance.gear == gearText && instance.speed == speedText)) return;
        instance.gear = gearText;
        instance.speed = speedText;
        instance.ShowGauge();
    }

    private void ShowPrompt()
    {
        if (promptRow == null) return;
        promptRow.style.display = string.IsNullOrEmpty(prompt) ? DisplayStyle.None : DisplayStyle.Flex;
        promptKey.style.display = promptUsable ? DisplayStyle.Flex : DisplayStyle.None;
        promptKey.text = promptKeyText;
        promptText.text = prompt;
    }

    private void ShowGauge()
    {
        if (gaugeRow == null) return;
        gaugeRow.style.display = string.IsNullOrEmpty(gear) ? DisplayStyle.None : DisplayStyle.Flex;
        gaugeGear.text = gear;
        gaugeSpeed.text = speed;
    }

    private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (version == uiVersion) return;            // UI already wired for this version (e.g. after disable/re-enable)
        uiVersion = version;

        codeLabel = root.Q<Label>("code-label");
        copyButton = root.Q<Button>("copy-button");
        hideButton = root.Q<Button>("hide-button");
        leaveButton = root.Q<Button>("leave-button");
        codeLabel.selection.isSelectable = true;      // backup: highlight the code and press Ctrl+C
        root.Q<Label>("hud-version").text = $"v{GameInfo.VERSION}";

        copyButton.clicked += Copy;
        hideButton.clicked += ToggleHide;
        leaveButton.clicked += Leave;
        Refresh();

        promptRow = root.Q<VisualElement>("prompt-row");
        promptKey = root.Q<Label>("prompt-key");
        promptText = root.Q<Label>("prompt-text");
        gaugeRow = root.Q<VisualElement>("gauge-row");
        gaugeGear = root.Q<Label>("gauge-gear");
        gaugeSpeed = root.Q<Label>("gauge-speed");
        ShowPrompt();
        ShowGauge();
    }

    private void Refresh()
    {
        if (codeLabel == null) return;
        bool solo = SessionInfo.IsSolo;
        bool hasCode = !string.IsNullOrEmpty(SessionInfo.JoinCode);
        codeLabel.text = solo ? "Solo voyage"
                       : !hasCode ? "Crew member"
                       : SessionInfo.CodeHidden ? "Join code: ••••••"
                       : $"Join code: {SessionInfo.JoinCode}";
        copyButton.style.display = solo || !hasCode || SessionInfo.CodeHidden ? DisplayStyle.None : DisplayStyle.Flex;
        hideButton.style.display = solo || !hasCode ? DisplayStyle.None : DisplayStyle.Flex;
        hideButton.text = SessionInfo.CodeHidden ? "Show" : "Hide";
    }

    private void Copy() { GUIUtility.systemCopyBuffer = SessionInfo.JoinCode; copyButton.text = "Copied!"; Invoke(nameof(ResetCopyText), 1.5f); }
    private void ResetCopyText() { if (copyButton != null) copyButton.text = "Copy"; }
    private void ToggleHide() { SessionInfo.CodeHidden = !SessionInfo.CodeHidden; Refresh(); }
    private void Leave() { if (RelayConnector.Instance != null) RelayConnector.Instance.Leave(); }
}