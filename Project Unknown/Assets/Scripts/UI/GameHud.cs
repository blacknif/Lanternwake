// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene: join code (copy/hide), version, Leave,
// the crosshair, the "E  Take the helm" prompt (with a fill bar for hold-E things), the helm gauge, the 3-slot hotbar,
// the loot / item-name pop-up and the crew's Sea Glass (top-left, with "+75" when the crew sells).
using UnityEngine;
using UnityEngine.InputSystem;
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
    private readonly Label[] slotNames = new Label[Slots], slotCounts = new Label[Slots];
    private int[] hotbarCounts;   // how many are stacked in each slot (shown when more than 1)
    private Label toast;
    private ItemData[] hotbarItems;   // null = no hotbar (not in a game yet)
    private bool hotbarHidden;        // tucked away for a moment (looking at the radar)
    private int hotbarSelected = -1;
    private string toastText;
    private float toastUntil;

    // Hold-E fill bar under the prompt (0–1)
    private VisualElement promptFill;
    private float promptProgress;

    // F3: frames per second and milliseconds per frame (for checking performance; remembered on this PC)
    private const string FpsPref = "Lanternwake.ShowFps";
    private Label fpsLabel;
    private bool showFps;
    private int fpsFrames;
    private float fpsTime;

    // Crew purse
    private const float GainSeconds = 2.5f;
    private VisualElement purseRow;
    private Label purseAmount, purseGain;
    private int purse = -1;   // -1 = not in a game (hidden)
    private string gainText;
    private float gainUntil;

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
    /// <summary>counts = how many are stacked in each slot (null = one each).</summary>
    public static void SetHotbar(ItemData[] items, int selected, bool locked = false, int[] counts = null)
    {
        if (instance == null) return;
        bool switched = items != null && instance.hotbarItems != null && selected != instance.hotbarSelected;
        instance.hotbarItems = items;
        instance.hotbarCounts = counts;
        instance.hotbarSelected = selected;
        instance.hotbarLocked = locked;
        instance.ShowHotbar();
        // Switching to a slot with something in it: say what it is for a moment.
        if (switched && selected >= 0 && selected < items.Length && items[selected] != null) ShowToast(items[selected].displayName);
    }

    // How far a hold-E is (0 = not holding: the bar is hidden, 1 = full).
    public static void SetPromptProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (instance == null || Mathf.Abs(instance.promptProgress - progress) < 0.005f) return;
        instance.promptProgress = progress;
        instance.ShowPromptFill();
    }

    // The crew's Sea Glass (top-left). -1 hides it (not in a game).
    public static void SetPurse(int amount)
    {
        if (instance == null || instance.purse == amount) return;
        instance.purse = amount;
        instance.ShowPurse();
    }

    // "+75" beside the Sea Glass for a moment, when the crew sells.
    public static void ShowPurseGain(int gained)
    {
        if (instance == null || gained <= 0) return;
        instance.gainText = $"+{gained}";
        instance.gainUntil = Time.time + GainSeconds;
        if (instance.purseGain != null) { instance.purseGain.text = instance.gainText; instance.purseGain.AddToClassList("show"); }
    }

    // Hide the hotbar for a while (looking at the radar) without forgetting what's in it.
    public static void SetHotbarHidden(bool hidden)
    {
        if (instance == null || instance.hotbarHidden == hidden) return;
        instance.hotbarHidden = hidden;
        instance.ShowHotbar();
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
        UpdateFps();
        if (toast != null && toastUntil > 0f && Time.time > toastUntil)
        {
            toastUntil = 0f;
            toast.RemoveFromClassList("show");   // fades out (USS transition)
        }
        if (purseGain != null && gainUntil > 0f && Time.time > gainUntil)
        {
            gainUntil = 0f;
            purseGain.RemoveFromClassList("show");
        }
    }

    private void ShowHotbar()
    {
        if (hotbar == null) return;
        hotbar.style.display = hotbarItems == null || hotbarHidden ? DisplayStyle.None : DisplayStyle.Flex;
        if (hotbarItems == null) return;
        hotbar.EnableInClassList("locked", hotbarLocked);
        for (int i = 0; i < Slots; i++)
        {
            ItemData item = i < hotbarItems.Length ? hotbarItems[i] : null;
            slotRoots[i].EnableInClassList("selected", i == hotbarSelected);
            bool hasIcon = item != null && item.icon != null;
            slotIcons[i].style.backgroundImage = hasIcon ? new StyleBackground(item.icon) : new StyleBackground(StyleKeyword.None);
            slotNames[i].text = item != null && !hasIcon ? item.displayName : "";   // no icon yet: show the name instead
            int count = hotbarCounts != null && i < hotbarCounts.Length ? hotbarCounts[i] : 1;
            if (slotCounts[i] != null) slotCounts[i].text = item != null && count > 1 ? $"×{count}" : "";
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

    private void UpdateFps()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f3Key.wasPressedThisFrame)
        {
            showFps = !showFps;
            PlayerPrefs.SetInt(FpsPref, showFps ? 1 : 0);
            if (fpsLabel != null) fpsLabel.style.display = showFps ? DisplayStyle.Flex : DisplayStyle.None;
        }
        if (!showFps || fpsLabel == null) return;
        // Averaged over half a second so the number is readable (real time, not game time).
        fpsFrames++;
        fpsTime += Time.unscaledDeltaTime;
        if (fpsTime < 0.5f) return;
        float fps = fpsFrames / fpsTime;
        fpsLabel.text = $"{fps:0} FPS  ·  {1000f / Mathf.Max(fps, 0.01f):0.0} ms";
        fpsFrames = 0;
        fpsTime = 0f;
    }

    private void ShowPromptFill()
    {
        if (promptFill == null) return;
        promptFill.style.width = Length.Percent(promptProgress * 100f);
    }

    private void ShowPurse()
    {
        if (purseRow == null) return;
        purseRow.style.display = purse < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        purseAmount.text = purse < 0 ? "" : purse.ToString("N0");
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
        promptFill = root.Q<VisualElement>("prompt-fill");
        ShowPrompt();
        ShowPromptFill();
        ShowGauge();

        fpsLabel = root.Q<Label>("fps");
        showFps = PlayerPrefs.GetInt(FpsPref, 0) == 1;
        if (fpsLabel != null) { fpsLabel.style.display = showFps ? DisplayStyle.Flex : DisplayStyle.None; fpsLabel.text = "… FPS"; }

        purseRow = root.Q<VisualElement>("purse");
        purseAmount = root.Q<Label>("purse-amount");
        purseGain = root.Q<Label>("purse-gain");
        ShowPurse();
        if (gainUntil > Time.time && purseGain != null) { purseGain.text = gainText; purseGain.AddToClassList("show"); }

        hotbar = root.Q<VisualElement>("hotbar");
        for (int i = 0; i < Slots; i++)
        {
            slotRoots[i] = root.Q<VisualElement>($"slot-{i}");
            slotIcons[i] = root.Q<VisualElement>($"slot-icon-{i}");
            slotNames[i] = root.Q<Label>($"slot-name-{i}");
            slotCounts[i] = root.Q<Label>($"slot-count-{i}");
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