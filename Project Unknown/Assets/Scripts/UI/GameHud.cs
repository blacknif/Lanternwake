// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene: join code (copy/hide), version, Leave,
// the crosshair, the "E  Take the helm" prompt, the helm gauge, the 3-slot hotbar and the loot / item-name pop-up.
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

    // Hotbar + pop-up
    private const int Slots = 3;
    private const float ToastSeconds = 2.5f;
    private VisualElement hotbar;
    private bool hotbarLocked;
    private readonly VisualElement[] slotRoots = new VisualElement[Slots], slotIcons = new VisualElement[Slots];
    private readonly Label[] slotNames = new Label[Slots];
    private Label toast;
    private ItemData[] hotbarItems;   // null = no hotbar (not in a game yet)
    private int hotbarSelected = -1;
    private string toastText;
    private float toastUntil;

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

    // The owner's hotbar: one ItemData (or null) per slot and which slot is selected. items = null hides the hotbar.
    /// <summary>locked = put away while both hands carry something heavy (shown faded, nothing selected).</summary>
    public static void SetHotbar(ItemData[] items, int selected, bool locked = false)
    {
        if (instance == null) return;
        bool switched = items != null && instance.hotbarItems != null && selected != instance.hotbarSelected;
        instance.hotbarItems = items;
        instance.hotbarSelected = selected;
        instance.hotbarLocked = locked;
        instance.ShowHotbar();
        // Switching to a slot with something in it: say what it is for a moment.
        if (switched && selected >= 0 && selected < items.Length && items[selected] != null) ShowToast(items[selected].displayName);
    }

    // A short message above the hotbar for a couple of seconds (the name of an item you picked up or switched to).
    public static void ShowToast(string text)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return;
        instance.toastText = text;
        instance.toastUntil = Time.time + ToastSeconds;
        if (instance.toast != null) { instance.toast.text = text; instance.toast.AddToClassList("show"); }
    }

    private void Update()
    {
        if (toast != null && toastUntil > 0f && Time.time > toastUntil)
        {
            toastUntil = 0f;
            toast.RemoveFromClassList("show");   // fades out (USS transition)
        }
    }

    private void ShowHotbar()
    {
        if (hotbar == null) return;
        hotbar.style.display = hotbarItems == null ? DisplayStyle.None : DisplayStyle.Flex;
        if (hotbarItems == null) return;
        hotbar.EnableInClassList("locked", hotbarLocked);
        for (int i = 0; i < Slots; i++)
        {
            ItemData item = i < hotbarItems.Length ? hotbarItems[i] : null;
            slotRoots[i].EnableInClassList("selected", i == hotbarSelected);
            bool hasIcon = item != null && item.icon != null;
            slotIcons[i].style.backgroundImage = hasIcon ? new StyleBackground(item.icon) : new StyleBackground(StyleKeyword.None);
            slotNames[i].text = item != null && !hasIcon ? item.displayName : "";   // no icon yet: show the name instead
        }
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

        hotbar = root.Q<VisualElement>("hotbar");
        for (int i = 0; i < Slots; i++)
        {
            slotRoots[i] = root.Q<VisualElement>($"slot-{i}");
            slotIcons[i] = root.Q<VisualElement>($"slot-icon-{i}");
            slotNames[i] = root.Q<Label>($"slot-name-{i}");
        }
        toast = root.Q<Label>("toast");
        ShowHotbar();
        if (toastUntil > Time.time && toast != null) { toast.text = toastText; toast.AddToClassList("show"); }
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