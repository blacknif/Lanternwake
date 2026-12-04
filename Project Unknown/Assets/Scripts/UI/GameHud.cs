// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene. The "sticker" HUD (24 Nov): the crew's
// Sea Glass (top-left, "+60"/"-20" pops when it changes), the crosshair with the breath ring, the "E  Steer" prompt
// (with a gem price and a hold-E bar), the 3-slot hotbar (dims when idle), the health bar (only when hurt: shakes,
// trails, beats when low), the downed countdown, rare short notes, the fade, and an Esc card with the join code and
// Leave. As few words as possible (Chu, 24 Nov): prompts are a key and a verb; numbers carry their own icons.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class GameHud : MonoBehaviour
{
    /// <summary>Marks a Sea Glass price in a prompt: "Buy" + GameHud.Price(20) shows "Buy [gem] 20".</summary>
    public const char GemMark = '◆';
    public static string Price(int amount) => $"  {GemMark}{amount}";

    private static GameHud instance;
    private static readonly Color Cream = new Color32(0xF4, 0xEF, 0xE4, 0xFF), Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private static readonly Color Teal = new Color32(0x4F, 0xC1, 0xB6, 0xFF), Coral = new Color32(0xE0, 0x50, 0x3F, 0xFF);

    private PanelRenderer panelRenderer;
    private int uiVersion;

    // Esc card
    private VisualElement pauseCard;
    private Label codeLabel;
    private Button copyButton, leaveButton;
    private bool paused;

    // Prompt
    private VisualElement promptBox, priceChip, promptTrack, promptFill;
    private Label promptKey, promptText, priceAmount;
    private string prompt, promptKeyText = "E";
    private bool promptUsable;
    private float promptProgress;

    // Hotbar + notes
    private const int Slots = 3;
    private const float ToastSeconds = 2.2f, HotbarIdleSeconds = 5f;
    private VisualElement hotbar;
    private readonly VisualElement[] slotRoots = new VisualElement[Slots], slotIcons = new VisualElement[Slots];
    private readonly Label[] slotNames = new Label[Slots], slotCounts = new Label[Slots];
    private ItemData[] hotbarItems;   // null = no hotbar (not in a game yet)
    private int[] hotbarCounts;
    private bool[] hotbarAmmo;
    private int[] hotbarGrades;   // per slot: a creature part's grade (ItemData.Stars), 0 = no stars shown
    private readonly VisualElement[] slotStars = new VisualElement[Slots];   // per slot: the count is a gun's shots (shown even at 1 or 0, without the ×)
    private int hotbarSelected = -1;
    private bool hotbarLocked, hotbarHidden, hotbarIdle;
    private float hotbarTouched;
    private Label toast;
    private string toastText;
    private float toastUntil;

    // F3: frames per second and milliseconds per frame (remembered on this PC)
    private const string FpsPref = "Lanternwake.ShowFps";
    private Label fpsLabel;
    private bool showFps;
    private int fpsFrames;
    private float fpsTime;

    // Crew purse
    private const float GainSeconds = 1.6f;
    private VisualElement purseRow;
    private Label purseAmount, purseGain;
    private int purse = -1;   // -1 = not in a game (hidden)
    private Label micOff;
    private bool micOffShown;
    private VisualElement talking;
    private string talkingKey = "";
    private List<string> talkingNames = new List<string>();
    private List<Color> talkingColours = new List<Color>();
    private Label subtitle;
    private string subtitleText;
    private float subtitleUntil;
    private string gainText;
    private bool gainSpend;
    private float gainUntil;

    // Breath ring, rising bubbles
    private const float RingSize = 48f, RingRadius = 19f, BubbleSize = 24f;   // as in Lanternwake.uss
    private VisualElement breathRing, breathBubble;
    private float breath = 1f, nextBubble;
    private bool breathShown;
    private readonly List<(VisualElement el, float born, float x)> rising = new List<(VisualElement, float, float)>();

    // Health bar: fill (grows smoothly when healing, drops at once when hurt), trail, shake, heartbeat
    private const float TrailDelay = 0.45f, TrailSpeed = 0.6f, HealSpeed = 0.8f, ShakeSeconds = 0.3f;
    private VisualElement healthRoot, healthFill, healthTrail, healthIcon;
    private float heart = -1f, fillShown = 1f, trail = 1f, trailWaitUntil, shakeUntil, iconPop;

    // Downed countdown
    private VisualElement downedRow;
    private Label downedText;
    private int downedSeconds = -1;

    // Fade to dark and back (washing ashore, waking on the boat). Made in code, on top of everything.
    private const float FadeSeconds = 0.7f;
    private VisualElement fade;
    private float fadeTarget, fadeShown;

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

    // ============ What the game tells the HUD ============
    /// <summary>"E  Steer". usable = false: just a note, no key (e.g. "Hotbar full"). null hides it. key = the letter
    /// on the key cap (E). A price made with GameHud.Price(n) shows as a gem and the number.</summary>
    public static void SetPrompt(string text, bool usable, string key = "E")
    {
        if (instance == null || (instance.prompt == text && instance.promptUsable == usable && instance.promptKeyText == key)) return;
        instance.prompt = text;
        instance.promptUsable = usable;
        instance.promptKeyText = key;
        instance.ShowPrompt();
    }

    /// <summary>How far a hold-E is (0 = not holding: the bar is hidden, 1 = full).</summary>
    public static void SetPromptProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (instance == null || Mathf.Abs(instance.promptProgress - progress) < 0.005f) return;
        instance.promptProgress = progress;
        instance.ShowPromptFill();
    }

    /// <summary>The owner's hotbar: one ItemData (or null) per slot and the selected slot; items = null hides it.
    /// locked = put away while both hands carry something heavy. counts = how many are stacked per slot.</summary>
    public static void SetHotbar(ItemData[] items, int selected, bool locked = false, int[] counts = null, bool[] ammo = null, int[] grades = null)
    {
        if (instance == null) return;
        instance.hotbarItems = items;
        instance.hotbarCounts = counts;
        instance.hotbarAmmo = ammo;
        instance.hotbarGrades = grades;
        instance.hotbarSelected = selected;
        instance.hotbarLocked = locked;
        instance.hotbarTouched = Time.time;   // anything changed: wake it up
        instance.ShowHotbar();
    }

    /// <summary>Tuck the hotbar away for a while (the radar or map view) without forgetting what's in it.</summary>
    public static void SetHotbarHidden(bool hidden)
    {
        if (instance == null || instance.hotbarHidden == hidden) return;
        instance.hotbarHidden = hidden;
        instance.hotbarTouched = Time.time;
        instance.ShowHotbar();
    }

    /// <summary>The crew's Sea Glass (top-left). -1 hides it. A change pops out beside it: +60 / -20.</summary>
    /// <summary>Voice chat: who's talking right now (names + crew colours), bottom-left. Empty = nobody.</summary>
    public static void SetTalking(List<string> names, List<Color> colours)
    {
        if (instance == null) return;
        string key = names == null ? "" : string.Join("|", names);
        if (key == instance.talkingKey) return;
        instance.talkingKey = key;
        instance.talkingNames = names == null ? new List<string>() : new List<string>(names);
        instance.talkingColours = colours == null ? new List<Color>() : new List<Color>(colours);
        instance.ShowTalking();
    }

    private void ShowTalking()
    {
        if (talking == null) return;
        talking.Clear();
        for (int i = 0; i < talkingNames.Count; i++)
        {
            var tag = new Label(talkingNames[i]) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("hud-talking-name");
            tag.style.backgroundColor = i < talkingColours.Count ? talkingColours[i] : Cream;
            talking.Add(tag);
        }
    }

    /// <summary>A subtitle line (Bearing): "speaker: text" for this many seconds.</summary>
    public static void ShowSubtitle(string speaker, string text, float seconds)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return;
        instance.subtitleText = string.IsNullOrEmpty(speaker) ? text : $"<color=#F5A623>{speaker}</color>   {text}";
        instance.subtitleUntil = Time.time + seconds;
        if (instance.subtitle != null) { instance.subtitle.text = instance.subtitleText; instance.subtitle.AddToClassList("show"); }
    }

    /// <summary>Voice chat: show the small "mic off" sign while your mic is muted.</summary>
    public static void SetMicOff(bool off)
    {
        if (instance == null || instance.micOffShown == off) return;
        instance.micOffShown = off;
        if (instance.micOff != null) instance.micOff.style.display = off ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public static void SetPurse(int amount)
    {
        if (instance == null || instance.purse == amount) return;
        if (instance.purse >= 0 && amount >= 0) instance.ShowPurseChange(amount - instance.purse);
        instance.purse = amount;
        instance.ShowPurse();
    }

    /// <summary>Breath left (0..1) as a ring round the crosshair; show = false hides it.</summary>
    public static void SetBreath(float value, bool show)
    {
        if (instance == null) return;
        value = Mathf.Clamp01(value);
        if (show == instance.breathShown && Mathf.Abs(value - instance.breath) < 0.002f) return;
        instance.breath = value;
        instance.breathShown = show;
        instance.ShowBreath();
    }

    /// <summary>Health (0..1): the bar bottom-left, shown only when it isn't full. Below 0 = hidden (not in a game).</summary>
    public static void SetHeart(float value)
    {
        if (instance == null || Mathf.Abs(value - instance.heart) < 0.002f) return;
        if (value < instance.heart) instance.trailWaitUntil = Time.time + TrailDelay;   // hurt: the lost part lingers
        if (instance.heart < 0f) instance.fillShown = instance.trail = Mathf.Clamp01(value);
        instance.heart = value;
        instance.ShowHeart();
    }

    /// <summary>Just got hurt: the bar shakes and the heart jumps.</summary>
    public static void Hurt()
    {
        if (instance == null) return;
        instance.shakeUntil = Time.time + ShakeSeconds;
        instance.iconPop = 1f;
    }

    /// <summary>Downed: the seconds left for a crewmate, in a round sticker; -1 hides it.</summary>
    public static void SetDowned(int seconds)
    {
        if (instance == null || seconds == instance.downedSeconds) return;
        instance.downedSeconds = seconds;
        instance.ShowDowned();
    }

    /// <summary>Fade the whole screen to dark navy (true) or back (false), over about 0.7 s.</summary>
    public static void SetFade(bool dark)
    {
        if (instance != null) instance.fadeTarget = dark ? 1f : 0f;
    }

    /// <summary>A short note above the hotbar for a moment. Keep it to a few words, and only when the player can't
    /// already see what happened.</summary>
    public static void ShowToast(string text)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return;
        instance.toastText = text;
        instance.toastUntil = Time.time + ToastSeconds;
        if (instance.toast != null) { instance.toast.text = text; instance.toast.AddToClassList("show"); }
    }

    // ============ Every frame ============
    private void Update()
    {
        UpdateFps();
        float now = Time.time, dt = Time.deltaTime;

        if (toast != null && toastUntil > 0f && now > toastUntil) { toastUntil = 0f; toast.RemoveFromClassList("show"); }
        if (subtitle != null && subtitleUntil > 0f && now > subtitleUntil) { subtitleUntil = 0f; subtitle.RemoveFromClassList("show"); }
        if (purseGain != null && gainUntil > 0f && now > gainUntil) { gainUntil = 0f; purseGain.RemoveFromClassList("show"); }

        // Esc: the card with the join code and Leave (your own UI mode, set by PlayerMovement).
        PlayerInteractor me = PlayerInteractor.Local;
        bool wantPause = me != null && me.Movement != null && me.Movement.InUIMode;
        if (wantPause != paused) { paused = wantPause; if (wantPause) Refresh(); pauseCard?.EnableInClassList("show", wantPause); }

        // Hotbar: dim after a few quiet seconds.
        bool idle = hotbarItems != null && !hotbarLocked && now - hotbarTouched > HotbarIdleSeconds;
        if (idle != hotbarIdle) { hotbarIdle = idle; hotbar?.EnableInClassList("idle", idle); }

        UpdateHealth(now, dt);
        UpdateBubbles(now);

        if (fadeShown != fadeTarget)
        {
            fadeShown = Mathf.MoveTowards(fadeShown, fadeTarget, Time.unscaledDeltaTime / FadeSeconds);
            ShowFade();
        }
    }

    private void UpdateHealth(float now, float dt)
    {
        if (heart < 0f || healthRoot == null) return;
        float target = Mathf.Clamp01(heart);
        bool changed = false;
        // Hurt: the fill drops at once, the pale trail waits, then drains after it. Healing: the fill grows smoothly.
        if (fillShown > target) { fillShown = target; changed = true; }
        else if (fillShown < target) { fillShown = Mathf.MoveTowards(fillShown, target, HealSpeed * dt); changed = true; }
        if (trail < fillShown) { trail = fillShown; changed = true; }
        else if (trail > fillShown && now >= trailWaitUntil) { trail = Mathf.MoveTowards(trail, fillShown, TrailSpeed * dt); changed = true; }
        if (changed) ShowHeart();

        // Shake for a moment after a hit (fading out), then sit still.
        float shake = Mathf.Clamp01((shakeUntil - now) / ShakeSeconds);
        healthRoot.style.translate = shake > 0f
            ? new Translate(Random.Range(-6f, 6f) * shake, Random.Range(-3f, 3f) * shake)
            : new Translate(0f, 0f);

        // The heart: jumps when hit, and beats (two quick thumps a second) when you're low.
        iconPop = Mathf.MoveTowards(iconPop, 0f, dt * 4f);
        float beat = 0f;
        if (target > 0f && target < 0.25f)
        {
            float p = Mathf.Repeat(now * 1.1f, 1f);
            beat = Mathf.Max(Mathf.Exp(-Mathf.Pow((p - 0.1f) / 0.05f, 2f)), 0.6f * Mathf.Exp(-Mathf.Pow((p - 0.3f) / 0.05f, 2f)));
        }
        float scale = 1f + 0.3f * iconPop * iconPop + 0.14f * beat;
        if (healthIcon != null) healthIcon.style.scale = new Scale(new Vector3(scale, scale, 1f));
    }

    // Out of breath: little bubbles slip out of the ring and float up.
    private void UpdateBubbles(float now)
    {
        if (breathRing == null) return;
        if (breathShown && breath < 0.3f && now >= nextBubble)
        {
            nextBubble = now + Random.Range(0.25f, 0.45f);
            for (int i = 0; i < rising.Count; i++)   // the first resting bubble starts rising
            {
                VisualElement el = rising[i].el;
                if (el.style.display != DisplayStyle.None) continue;
                rising[i] = (el, now, Random.Range(-14f, 14f));
                el.style.display = DisplayStyle.Flex;
                break;
            }
        }
        for (int i = 0; i < rising.Count; i++)
        {
            var (el, born, x) = rising[i];
            if (el.style.display == DisplayStyle.None) continue;
            float t = (now - born) / 1.1f;   // a bubble lasts 1.1 s
            if (t >= 1f || !breathShown) { el.style.display = DisplayStyle.None; continue; }
            el.style.left = RingSize * 0.5f - 7f + x + Mathf.Sin(t * 9f + x) * 3f;
            el.style.top = RingSize * 0.5f - 14f - t * 60f;
            el.style.opacity = 1f - t * t;
            float s = 0.6f + 0.5f * t;
            el.style.scale = new Scale(new Vector3(s, s, 1f));
        }
    }

    // ============ Showing it ============
    private void ShowPrompt()
    {
        if (promptBox == null) return;
        bool show = !string.IsNullOrEmpty(prompt);
        promptBox.EnableInClassList("show", show);
        if (!show) return;   // keep the old words while it fades out
        promptBox.EnableInClassList("info", !promptUsable);
        promptKey.style.display = promptUsable ? DisplayStyle.Flex : DisplayStyle.None;
        promptKey.text = promptKeyText;
        // "Buy  ◆20": the words, then the price as a gem chip.
        int mark = prompt.IndexOf(GemMark);
        string words = (mark >= 0 ? prompt.Substring(0, mark) : prompt).Trim();
        promptText.text = words;
        promptText.style.display = words.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        bool priced = mark >= 0 && priceChip != null;
        if (priceChip != null)
        {
            priceChip.style.display = priced ? DisplayStyle.Flex : DisplayStyle.None;
            priceChip.EnableInClassList("short", priced && !promptUsable);   // can't afford it: the number goes coral
            if (priced) priceAmount.text = prompt.Substring(mark + 1).Trim();
        }
    }

    private void ShowPromptFill()
    {
        if (promptFill == null) return;
        promptTrack.EnableInClassList("show", promptProgress > 0f);
        promptFill.style.width = Length.Percent(promptProgress * 100f);
    }

    private void ShowHotbar()
    {
        if (hotbar == null) return;
        hotbar.style.display = hotbarItems == null || hotbarHidden ? DisplayStyle.None : DisplayStyle.Flex;
        if (hotbarItems == null) return;
        hotbar.EnableInClassList("locked", hotbarLocked);
        hotbar.EnableInClassList("idle", hotbarIdle = false);
        for (int i = 0; i < Slots; i++)
        {
            ItemData item = i < hotbarItems.Length ? hotbarItems[i] : null;
            slotRoots[i].EnableInClassList("selected", i == hotbarSelected);
            bool hasIcon = item != null && item.icon != null;
            slotIcons[i].style.backgroundImage = hasIcon ? new StyleBackground(item.icon) : new StyleBackground(StyleKeyword.None);
            slotNames[i].text = item != null && !hasIcon ? item.displayName : "";   // no icon yet: the name instead
            int count = hotbarCounts != null && i < hotbarCounts.Length ? hotbarCounts[i] : 1;
            bool isAmmo = hotbarAmmo != null && i < hotbarAmmo.Length && hotbarAmmo[i];
            int grade = item != null && hotbarGrades != null && i < hotbarGrades.Length ? hotbarGrades[i] : 0;
            if (slotStars[i] != null)
            {
                slotStars[i].EnableInClassList("show", grade > 0);
                for (int s = 0; s < 3; s++) slotStars[i][s].EnableInClassList("on", s < ItemData.Stars(grade));
            }
            if (slotCounts[i] != null)
                slotCounts[i].text = item == null ? "" : isAmmo ? count.ToString() : count > 1 ? $"×{count}" : "";
        }
    }

    private void ShowPurse()
    {
        if (purseRow == null) return;
        purseRow.style.display = purse < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        purseAmount.text = purse < 0 ? "" : purse.ToString("N0");
    }

    private void ShowPurseChange(int change)
    {
        if (change == 0) return;
        gainText = change > 0 ? $"+{change}" : $"−{-change}";
        gainSpend = change < 0;
        gainUntil = Time.time + GainSeconds;
        if (purseGain == null) return;
        purseGain.text = gainText;
        purseGain.EnableInClassList("spend", gainSpend);
        purseGain.RemoveFromClassList("show");   // restart the pop if one is already showing
        purseGain.schedule.Execute(() => purseGain.AddToClassList("show"));
    }

    private void ShowBreath()
    {
        if (breathRing == null) return;
        breathRing.style.display = breathShown ? DisplayStyle.Flex : DisplayStyle.None;
        breathRing.MarkDirtyRepaint();
        if (breathBubble == null) return;
        // The bubble sits on the end of the ring, going round with it as the breath runs out (clockwise from the top).
        float a = (-90f + 360f * breath) * Mathf.Deg2Rad;
        breathBubble.style.left = RingSize * 0.5f + Mathf.Cos(a) * RingRadius - BubbleSize * 0.5f;
        breathBubble.style.top = RingSize * 0.5f + Mathf.Sin(a) * RingRadius - BubbleSize * 0.5f;
        breathBubble.style.display = breath > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // A thick navy track (the sticker outline) and the breath left over it: teal, coral when nearly gone.
    private void DrawBreath(MeshGenerationContext ctx)
    {
        Rect r = breathRing.contentRect;
        if (r.width <= 0f) return;
        Painter2D p = ctx.painter2D;
        Vector2 c = r.center;
        p.lineCap = LineCap.Round;
        p.lineWidth = 9f;
        p.strokeColor = new Color(Navy.r, Navy.g, Navy.b, 0.85f);
        p.BeginPath();
        p.Arc(c, RingRadius, Angle.Degrees(0f), Angle.Degrees(360f));
        p.Stroke();
        if (breath <= 0.002f) return;
        p.lineWidth = 4.5f;
        p.strokeColor = breath < 0.25f ? Coral : Teal;
        p.BeginPath();
        p.Arc(c, RingRadius, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * breath));
        p.Stroke();
    }

    private void ShowHeart()
    {
        if (healthRoot == null) return;
        healthRoot.style.display = heart >= 0f && (heart < 0.999f || fillShown < 0.999f) ? DisplayStyle.Flex : DisplayStyle.None;
        healthFill.style.width = Length.Percent(fillShown * 100f);
        healthTrail.style.width = Length.Percent(trail * 100f);
    }

    private void ShowDowned()
    {
        if (downedRow == null) return;
        downedRow.style.display = downedSeconds >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
        downedText.text = downedSeconds >= 0 ? downedSeconds.ToString() : "";
    }

    private void ShowFade()
    {
        if (fade == null) return;
        fade.style.opacity = fadeShown;
        fade.style.display = fadeShown > 0f ? DisplayStyle.Flex : DisplayStyle.None;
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

    // ============ Wiring (each time the UI loads or reloads) ============
    private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (version == uiVersion) return;            // UI already wired for this version (e.g. after disable/re-enable)
        uiVersion = version;

        pauseCard = root.Q<VisualElement>("pause");
        codeLabel = root.Q<Label>("code-label");
        copyButton = root.Q<Button>("copy-button");
        leaveButton = root.Q<Button>("leave-button");
        if (codeLabel != null) codeLabel.selection.isSelectable = true;   // backup: highlight the code and press Ctrl+C
        Label versionLabel = root.Q<Label>("hud-version");
        if (versionLabel != null) versionLabel.text = $"v{GameInfo.VERSION}";
        if (copyButton != null) copyButton.clicked += Copy;
        if (leaveButton != null) leaveButton.clicked += Leave;
        pauseCard?.EnableInClassList("show", paused);
        Refresh();

        promptBox = root.Q<VisualElement>("prompt");
        promptKey = root.Q<Label>("prompt-key");
        promptText = root.Q<Label>("prompt-text");
        priceChip = root.Q<VisualElement>("prompt-price");
        priceAmount = root.Q<Label>("prompt-price-amount");
        promptTrack = root.Q<VisualElement>("prompt-track");
        promptFill = root.Q<VisualElement>("prompt-fill");
        if (promptTrack == null) promptFill = null;
        ShowPrompt();
        ShowPromptFill();

        talking = root.Q<VisualElement>("talking");
        ShowTalking();
        subtitle = root.Q<Label>("subtitle");
        if (subtitle != null)
        {
            subtitle.enableRichText = true;
            if (subtitleUntil > Time.time) { subtitle.text = subtitleText; subtitle.AddToClassList("show"); }
        }
        micOff = root.Q<Label>("mic-off");
        if (micOff != null) micOff.style.display = micOffShown ? DisplayStyle.Flex : DisplayStyle.None;
        fpsLabel = root.Q<Label>("fps");
        showFps = PlayerPrefs.GetInt(FpsPref, 0) == 1;
        if (fpsLabel != null) { fpsLabel.style.display = showFps ? DisplayStyle.Flex : DisplayStyle.None; fpsLabel.text = "… FPS"; }

        purseRow = root.Q<VisualElement>("purse");
        purseAmount = root.Q<Label>("purse-amount");
        purseGain = root.Q<Label>("purse-gain");
        ShowPurse();
        if (gainUntil > Time.time && purseGain != null) { purseGain.text = gainText; purseGain.EnableInClassList("spend", gainSpend); purseGain.AddToClassList("show"); }

        hotbar = root.Q<VisualElement>("hotbar");
        for (int i = 0; i < Slots; i++)
        {
            slotRoots[i] = root.Q<VisualElement>($"slot-{i}");
            slotIcons[i] = root.Q<VisualElement>($"slot-icon-{i}");
            slotNames[i] = root.Q<Label>($"slot-name-{i}");
            slotCounts[i] = root.Q<Label>($"slot-count-{i}");
            // Three little diamonds along the slot's bottom for a creature part: amber for each star it earned.
            slotStars[i] = new VisualElement { name = $"slot-stars-{i}", pickingMode = PickingMode.Ignore };
            slotStars[i].AddToClassList("hud-stars");
            for (int s = 0; s < 3; s++)
            {
                var star = new VisualElement { pickingMode = PickingMode.Ignore };
                star.AddToClassList("hud-star");
                slotStars[i].Add(star);
            }
            slotRoots[i]?.Add(slotStars[i]);
        }
        toast = root.Q<Label>("toast");
        ShowHotbar();
        if (toastUntil > Time.time && toast != null) { toast.text = toastText; toast.AddToClassList("show"); }

        breathRing = root.Q<VisualElement>("breath-ring");
        breathBubble = root.Q<VisualElement>("breath-bubble");
        rising.Clear();
        if (breathRing != null)
        {
            breathRing.generateVisualContent += DrawBreath;
            for (int i = 0; i < 6; i++)   // a small pool of bubbles to rise out of the ring
            {
                var b = new VisualElement { pickingMode = PickingMode.Ignore };
                b.AddToClassList("hud-rising-bubble");
                breathRing.Add(b);
                rising.Add((b, 0f, 0f));
            }
        }
        ShowBreath();

        healthRoot = root.Q<VisualElement>("health");
        healthFill = root.Q<VisualElement>("health-fill");
        healthTrail = root.Q<VisualElement>("health-trail");
        healthIcon = root.Q<VisualElement>("health-icon");
        if (healthFill == null || healthTrail == null) healthRoot = null;   // an older GameHud.uxml without the bar
        ShowHeart();

        downedRow = root.Q<VisualElement>("downed-row");
        downedText = root.Q<Label>("downed-text");
        if (downedText == null) downedRow = null;
        ShowDowned();

        // The fade covers the whole screen, above everything else, and never catches clicks.
        fade = new VisualElement { name = "screen-fade", pickingMode = PickingMode.Ignore };
        fade.style.position = Position.Absolute;
        fade.style.left = fade.style.top = fade.style.right = fade.style.bottom = 0f;
        fade.style.backgroundColor = Navy;   // navy, not pure black
        root.Add(fade);
        ShowFade();
    }

    // The Esc card: the code (hidden as dots if you chose to hide it in the menu) and Copy, or just Leave (solo).
    private void Refresh()
    {
        if (codeLabel == null) return;
        bool hasCode = !SessionInfo.IsSolo && !string.IsNullOrEmpty(SessionInfo.JoinCode);
        codeLabel.text = !hasCode ? "" : SessionInfo.CodeHidden ? "••••••" : SessionInfo.JoinCode;
        codeLabel.style.display = hasCode ? DisplayStyle.Flex : DisplayStyle.None;
        if (copyButton != null) copyButton.style.display = hasCode && !SessionInfo.CodeHidden ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void Copy()
    {
        GUIUtility.systemCopyBuffer = SessionInfo.JoinCode;
        copyButton.AddToClassList("copied");   // flashes amber: copied
        copyButton.schedule.Execute(() => copyButton.RemoveFromClassList("copied")).ExecuteLater(900);
    }

    private void Leave() { if (RelayConnector.Instance != null) RelayConnector.Instance.Leave(); }
}
