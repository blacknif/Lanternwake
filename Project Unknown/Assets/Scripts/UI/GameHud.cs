// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene: join code (copy/hide), version, and Leave.
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class GameHud : MonoBehaviour
{
    private PanelRenderer panelRenderer;
    private int uiVersion;
    private Label codeLabel;
    private Button copyButton, hideButton, leaveButton;

    private void OnEnable()
    {
        panelRenderer = GetComponent<PanelRenderer>();
        panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    private void OnDisable()
    {
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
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
        root.Q<Label>("hud-version").text = $"Lanternwake v{GameInfo.VERSION}";

        copyButton.clicked += Copy;
        hideButton.clicked += ToggleHide;
        leaveButton.clicked += Leave;
        Refresh();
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