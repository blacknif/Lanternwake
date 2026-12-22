// Lanternwake - GameHud (UI Toolkit, Panel Renderer). Lives in the Game scene. The "sticker" HUD (24 Nov): the crew's
// Sea Glass (top-left, "+60"/"-20" pops when it changes), the crosshair with the breath ring (and a gun's spread ticks), the "E  Steer" prompt
// (with a gem price and a hold-E bar), the 3-slot hotbar (dims when idle), the health bar (only when hurt; How to Fish
// feel, 7 Dec: four notches, a white trail when hurt, dips and tilts on a spring, slides in and out; healing is teal:
// a glow where it fills to, a shine sweep, rising "+", the heart glows; beats when low), the downed countdown, rare short notes, the fade, and the Esc pause menu (join code + Copy,
// Resume / Settings / Leave; the world keeps going). As few words as possible (Chu, 24 Nov): prompts are a key and a verb; numbers carry their own icons.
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
    private static readonly Color Amber = new Color32(0xF5, 0xA6, 0x23, 0xFF);

    private PanelRenderer panelRenderer;
    private int uiVersion;

    // Esc card
    private VisualElement pauseCard;
    private Label codeLabel;
    private Button copyButton, leaveButton, resumeButton, pauseSettingsButton;
    private VisualElement codeRow;
    private SettingsPanel settings;
    private ControlHints hints;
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

    // Taken shop orders (top right): icon, "1/2", + gem bonus; ticked teal when done (ShopRequests, synced)
    private VisualElement orders;
    private int ordersSeen = -2;
    private ShopRequests ordersFrom;
    private VisualElement talking;
    private string talkingKey = "";
    private List<string> talkingNames = new List<string>();
    private List<Color> talkingColours = new List<Color>();
    private Label subtitle;
    private string subtitleText;
    private float subtitleUntil;
    private Label note;   // a bottle's note: a paper card in the middle (built in code)
    private string noteText;
    private float noteUntil;
    private string gainText;
    private bool gainSpend;
    private float gainUntil;

    // Breath ring, rising bubbles
    private const float RingSize = 48f, RingRadius = 19f, BubbleSize = 24f;   // as in Lanternwake.uss
    private VisualElement breathRing, breathBubble;
    private VisualElement crosshair, gunSight, roundsRow, hitMarker, actionRing;
    private Ring ringKind = Ring.None;
    private float ringValue;
    private float hitShownAt = -10f;
    private bool hitShowing;
    private readonly VisualElement[] ticks = new VisualElement[4];
    private readonly List<VisualElement> roundPips = new List<VisualElement>();
    private int roundsLoaded = -1, roundsCap;
    private bool roundsShells, roundsLoading;
    private Sight sight = Sight.Dot;
    private float sightSpread, sightFov = 60f, sightGapShown = -1f;
    private float breath = 1f, nextBubble;
    private bool breathShown;
    private readonly List<(VisualElement el, float born, float x)> rising = new List<(VisualElement, float, float)>();

    // Health bar: fill (grows smoothly when healing, drops at once when hurt), trail, springs, heartbeat, healing look
    private const float TrailDelay = 0.45f, TrailSpeed = 0.6f, HealSpeed = 0.8f;
    private const float HiddenX = -360f, HideAfterFull = 3f, SparkleSeconds = 0.9f, SweepSeconds = 0.5f;
    private VisualElement healthRoot, healthFill, healthTrail, healthIcon, healthHeal, healthSweep;
    private float heart = -1f, fillShown = 1f, trail = 1f, trailWaitUntil, iconPop, healPop, sweepAt = -10f;
    private bool healing, healthShown;
    private float healShown, healthHideAt = -1f;
    private float slideX = HiddenX, slideV, springY, springYV, springRot, springRotV;   // How to Fish's springs
    private readonly List<(Label el, float born, float x)> sparkles = new List<(Label, float, float)>();
    private static readonly Color HealTint = new Color(0.62f, 1f, 0.92f);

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
        talkingWaves.Clear();
        for (int i = 0; i < talkingNames.Count; i++)
        {
            // A sticker in their crew colour: a speaker with pulsing waves, then the name.
            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("hud-talking-name");
            tag.style.backgroundColor = i < talkingColours.Count ? talkingColours[i] : Cream;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hud-talking-icon");
            icon.Add(IconLayer(SpeakerIcon.Body));
            for (int w = 0; w < SpeakerIcon.Waves; w++)
            {
                VisualElement wave = IconLayer(SpeakerIcon.WaveTexture(w));
                talkingWaves.Add(wave);
                icon.Add(wave);
            }
            tag.Add(icon);
            tag.Add(new Label(talkingNames[i]) { pickingMode = PickingMode.Ignore });
            talking.Add(tag);
        }
    }

    private readonly List<VisualElement> talkingWaves = new List<VisualElement>();

    private static VisualElement IconLayer(Texture2D picture)
    {
        var layer = new VisualElement { pickingMode = PickingMode.Ignore };
        layer.AddToClassList("hud-talking-layer");
        layer.style.backgroundImage = Background.FromTexture2D(picture);
        return layer;
    }

    // The speakers' waves pulse outward, one after another.
    private void UpdateTalkingWaves(float now)
    {
        for (int i = 0; i < talkingWaves.Count; i++)
            talkingWaves[i].style.opacity = SpeakerIcon.Wave(now, i % SpeakerIcon.Waves);
    }

    /// <summary>A subtitle line (Bearing): "speaker: text" for this many seconds.</summary>
    public static void ShowSubtitle(string speaker, string text, float seconds)
    {
        if (instance == null || string.IsNullOrEmpty(text) || !GameSettings.Subtitles) return;   // Settings → CONTROLS
        instance.subtitleText = string.IsNullOrEmpty(speaker) ? text : $"<color=#F5A623>{speaker}</color>   {text}";
        instance.subtitleUntil = Time.time + seconds;
        if (instance.subtitle != null) { instance.subtitle.text = instance.subtitleText; instance.subtitle.AddToClassList("show"); }
    }

    /// <summary>A message in a bottle: its note on a paper card for a few seconds (longer for longer notes).</summary>
    public static void ShowNote(string text)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return;
        instance.noteText = text;
        instance.noteUntil = Time.time + Mathf.Clamp(text.Length * 0.07f, 5f, 9f);
        if (instance.note != null) { instance.note.text = text; instance.note.AddToClassList("show"); }
        Sfx.Play2D("paper", 0.7f);   // silent until a clip named "paper" is in Resources/Audio/Effects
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

    // ============ Guns (21 Dec): the rounds loaded beside the hotbar, and the crosshair's spread ticks ============
    public enum Sight { Dot, Gun, None }

    /// <summary>The held gun's magazine as a column of rounds, bottom right (filled = loaded, hollow = spent; each one
    /// slides in as it's loaded). capacity 0 hides them. shells = a shotgun's fat shells instead of bullets. loading =
    /// it's being reloaded (the empty places are outlined, waiting).</summary>
    public static void SetRounds(int loaded, int capacity, bool shells, bool loading = false)
    {
        if (instance == null) return;
        if (loading != instance.roundsLoading)
        {
            instance.roundsLoading = loading;
            instance.roundsRow?.EnableInClassList("reloading", loading);
        }
        if (loaded == instance.roundsLoaded && capacity == instance.roundsCap && shells == instance.roundsShells) return;
        instance.ShowRounds(loaded, capacity, shells);
    }

    /// <summary>Clicked an empty gun: its empty shells blink once.</summary>
    public static void RoundsEmpty()
    {
        if (instance == null || instance.roundsRow == null) return;
        VisualElement row = instance.roundsRow;
        row.AddToClassList("empty");
        row.schedule.Execute(() => row.RemoveFromClassList("empty")).ExecuteLater(220);
    }

    /// <summary>The crosshair: the dot (tools, blades), the dot with four ticks as far out as a gun's shots can stray
    /// (spreadDegrees from where you aim, in a view fovDegrees tall), or nothing (aiming down the sights).</summary>
    public static void SetSight(Sight mode, float spreadDegrees = 0f, float fovDegrees = 60f)
    {
        if (instance == null) return;
        instance.sight = mode;
        instance.sightSpread = spreadDegrees;
        instance.sightFov = fovDegrees;
        instance.ShowSight();
    }

    private void ShowRounds(int loaded, int capacity, bool shells)
    {
        bool rebuild = capacity != roundsCap || shells != roundsShells || roundPips.Count != capacity;
        int before = rebuild ? -1 : roundsLoaded;
        roundsLoaded = loaded;
        roundsCap = capacity;
        roundsShells = shells;
        if (roundsRow == null) return;
        roundsRow.style.display = capacity > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (rebuild)
        {
            roundsRow.Clear();
            roundPips.Clear();
            for (int i = 0; i < capacity; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("hud-round");
                pip.EnableInClassList("shell", shells);
                if (shells)
                {
                    var head = new VisualElement { pickingMode = PickingMode.Ignore };   // the brass head of a shotgun shell
                    head.AddToClassList("hud-round-head");
                    pip.Add(head);
                }
                roundsRow.Add(pip);
                roundPips.Add(pip);
            }
        }
        for (int i = 0; i < roundPips.Count; i++)
        {
            VisualElement pip = roundPips[i];
            bool full = i < loaded;   // the column fills from the bottom and is fired from the top
            pip.EnableInClassList("spent", !full);
            if (full && before >= 0 && i >= before)   // just loaded: it slides in from the right
            {
                pip.AddToClassList("in");
                pip.schedule.Execute(() => pip.RemoveFromClassList("in")).ExecuteLater(40);
            }
        }
    }

    private void ShowSight()
    {
        if (crosshair != null) crosshair.style.display = sight == Sight.None ? DisplayStyle.None : DisplayStyle.Flex;
        if (gunSight == null) return;
        gunSight.style.display = sight == Sight.Gun ? DisplayStyle.Flex : DisplayStyle.None;
        if (sight != Sight.Gun) return;
        // How far out the ticks sit: the spread's angle on screen, never closer than just outside the dot.
        float height = gunSight.parent != null && gunSight.parent.layout.height > 1f ? gunSight.parent.layout.height : 1080f;
        float half = Mathf.Tan(Mathf.Clamp(sightFov, 10f, 170f) * 0.5f * Mathf.Deg2Rad);
        float gap = Mathf.Max(MinTickGap, Mathf.Tan(sightSpread * Mathf.Deg2Rad) / half * height * 0.5f);
        if (Mathf.Abs(gap - sightGapShown) < 0.5f) return;
        sightGapShown = gap;
        if (ticks[0] != null) ticks[0].style.top = -gap - TickLength;   // up
        if (ticks[1] != null) ticks[1].style.top = gap;                 // down
        if (ticks[2] != null) ticks[2].style.left = -gap - TickLength;  // left
        if (ticks[3] != null) ticks[3].style.left = gap;                // right
    }

    private const float MinTickGap = 8f, TickLength = 11f;

    public enum HitMark { Surface, Hit, Kill }

    /// <summary>Your shot or swing landed: a small amber × flashes on the crosshair (Kill = a big one, a little longer;
    /// Surface = a small, quick cream one for a wall or the ground).</summary>
    public static void ShowHitMarker(HitMark mark)
    {
        if (instance == null) return;
        float since = Time.time - instance.hitShownAt;
        if (instance.hitShowing && instance.hitMark > mark && since < instance.HitLength * 0.5f) return;   // don't cut a bigger one short
        instance.hitShownAt = Time.time;
        instance.hitMark = mark;
        instance.hitShowing = true;
        if (instance.hitMarker == null) return;
        instance.hitMarker.style.display = DisplayStyle.Flex;
        instance.hitMarker.EnableInClassList("surface", mark == HitMark.Surface);
    }

    private HitMark hitMark;
    private const float HitSeconds = 0.22f, HitKillSeconds = 0.4f, HitSurfaceSeconds = 0.15f;
    private float HitLength => hitMark == HitMark.Kill ? HitKillSeconds : hitMark == HitMark.Surface ? HitSurfaceSeconds : HitSeconds;

    public enum Ring { None, Charge, Rope }

    /// <summary>The ring round the crosshair (0..1 of it drawn): an axe's Charge (amber, teal when full) or the harpoon's
    /// Rope out (teal, coral near its end). None hides it.</summary>
    public static void SetActionRing(Ring kind, float value)
    {
        if (instance == null) return;
        value = Mathf.Clamp01(value);
        if (kind == instance.ringKind && Mathf.Abs(value - instance.ringValue) < 0.004f) return;
        instance.ringKind = kind;
        instance.ringValue = value;
        if (instance.actionRing == null) return;
        instance.actionRing.style.display = kind == Ring.None ? DisplayStyle.None : DisplayStyle.Flex;
        instance.actionRing.MarkDirtyRepaint();
    }

    private const float ActionRingRadius = 26f;

    // Like the breath ring: a navy track, and the part that's done over it.
    private void DrawActionRing(MeshGenerationContext ctx)
    {
        Rect r = actionRing.contentRect;
        if (r.width <= 0f || ringKind == Ring.None) return;
        Painter2D p = ctx.painter2D;
        Vector2 c = r.center;
        p.lineCap = LineCap.Round;
        p.lineWidth = 7f;
        p.strokeColor = new Color(Navy.r, Navy.g, Navy.b, 0.7f);
        p.BeginPath();
        p.Arc(c, ActionRingRadius, Angle.Degrees(0f), Angle.Degrees(360f));
        p.Stroke();
        if (ringValue <= 0.002f) return;
        p.lineWidth = 3.5f;
        p.strokeColor = ringKind switch
        {
            Ring.Charge => ringValue >= 0.999f ? Teal : Amber,
            _ => ringValue > 0.85f ? Coral : Teal,   // the rope
        };
        p.BeginPath();
        p.Arc(c, ActionRingRadius, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * ringValue));
        p.Stroke();
    }

    // The marker pops out a little bigger, then shrinks back and fades.
    private void UpdateHitMarker(float now)
    {
        if (hitMarker == null || !hitShowing) return;
        float t = (now - hitShownAt) / HitLength;
        if (t >= 1f) { hitShowing = false; hitMarker.style.display = DisplayStyle.None; return; }
        float size = (hitMark == HitMark.Kill ? 1.6f : hitMark == HitMark.Surface ? 0.75f : 1f) * (1f + 0.35f * (1f - t) * (1f - t));
        hitMarker.style.scale = new Scale(new Vector3(size, size, 1f));
        hitMarker.style.opacity = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
    }

    /// <summary>Health (0..1): the bar bottom-left, shown only when it isn't full. Below 0 = hidden (not in a game).</summary>
    public static void SetHeart(float value)
    {
        if (instance == null || Mathf.Abs(value - instance.heart) < 0.002f) return;
        if (value < instance.heart) instance.trailWaitUntil = Time.time + TrailDelay;   // hurt: the lost part lingers
        bool healed = instance.heart >= 0f && value > instance.heart + 0.01f;
        if (instance.heart < 0f) instance.fillShown = instance.trail = Mathf.Clamp01(value);
        instance.heart = value;
        if (healed) instance.HealedStep();
        if (value < 0f) instance.HideHealthNow();
        instance.ShowHeart();
    }

    /// <summary>Just got hurt: the bar dips and tilts on its springs, and the heart jumps.</summary>
    public static void Hurt()
    {
        if (instance == null) return;
        instance.springYV += 260f;     // pushed down...
        instance.springRotV -= 140f;   // ...and tipped, then it springs back
        instance.iconPop = 1f;
    }

    /// <summary>The heart is refilling (PlayerHealth): the teal healing look.</summary>
    public static void SetHealing(bool on)
    {
        if (instance != null) instance.healing = on;
    }

    // One step of healing arrived: the heart pops, a shine runs along the fill and a few "+" rise.
    private void HealedStep()
    {
        healPop = 1f;
        sweepAt = Time.time;
        if (healthRoot == null) return;
        for (int i = 0; i < 3; i++)
        {
            var plus = new Label("+") { pickingMode = PickingMode.Ignore };
            plus.AddToClassList("hud-health-plus");
            float x = 38f + 244f * Mathf.Clamp01(heart) + Random.Range(-26f, 6f);
            healthRoot.Add(plus);
            sparkles.Add((plus, Time.time + i * 0.12f, x));
        }
    }

    private void HideHealthNow()
    {
        healthShown = false;
        healthHideAt = -1f;
        slideX = HiddenX;
        slideV = 0f;
        foreach (var s in sparkles) s.el.RemoveFromHierarchy();
        sparkles.Clear();
        if (healthRoot != null) healthRoot.style.display = DisplayStyle.None;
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
        UpdateTalkingWaves(now);

        if (toast != null && toastUntil > 0f && now > toastUntil) { toastUntil = 0f; toast.RemoveFromClassList("show"); }
        if (subtitle != null && subtitleUntil > 0f && now > subtitleUntil) { subtitleUntil = 0f; subtitle.RemoveFromClassList("show"); }
        if (note != null && noteUntil > 0f && now > noteUntil) { noteUntil = 0f; note.RemoveFromClassList("show"); }
        if (purseGain != null && gainUntil > 0f && now > gainUntil) { gainUntil = 0f; purseGain.RemoveFromClassList("show"); }
        UpdateOrders();

        // Esc: the card with the join code and Leave (your own UI mode, set by PlayerMovement).
        PlayerInteractor me = PlayerInteractor.Local;
        bool wantPause = me != null && me.Movement != null && me.Movement.InUIMode;
        if (wantPause != paused)
        {
            paused = wantPause;
            if (wantPause) Refresh();
            else ShowSettings(false);   // the next Esc opens the plain menu again
            pauseCard?.EnableInClassList("show", wantPause);
        }

        hints?.Update(me);

        // Hotbar: dim after a few quiet seconds.
        bool idle = hotbarItems != null && !hotbarLocked && now - hotbarTouched > HotbarIdleSeconds;
        if (idle != hotbarIdle) { hotbarIdle = idle; hotbar?.EnableInClassList("idle", idle); }

        UpdateHealth(now, dt);
        UpdateBubbles(now);
        UpdateHitMarker(now);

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

        // In when hurt or healing (sliding in from the left), out again a few seconds after it's full.
        bool want = target < 0.999f || fillShown < 0.999f || healing;
        if (want)
        {
            healthHideAt = -1f;
            if (!healthShown) { healthShown = true; healthRoot.style.display = DisplayStyle.Flex; }
        }
        else if (healthShown && healthHideAt < 0f) healthHideAt = now + HideAfterFull;
        bool leaving = healthShown && healthHideAt > 0f && now >= healthHideAt;
        if (leaving && slideX <= HiddenX + 20f) { HideHealthNow(); return; }

        // Springs (damped): the slide, and the dip and tilt after a hit.
        float sdt = Mathf.Min(dt, 0.05f);
        slideV += (-170f * (slideX - (leaving ? HiddenX : 0f)) - 20f * slideV) * sdt;
        slideX += slideV * sdt;
        springYV += (-260f * springY - 14f * springYV) * sdt;
        springY += springYV * sdt;
        springRotV += (-260f * springRot - 12f * springRotV) * sdt;
        springRot += springRotV * sdt;
        healthRoot.style.translate = new Translate(slideX, springY);
        healthRoot.style.rotate = new Rotate(Angle.Degrees(springRot));

        // Healing: a teal glow up to the next notch, breathing, under the red fill.
        float nextNotch = healing ? Mathf.Min(1f, (Mathf.Floor(target * 4f + 0.001f) + 1f) / 4f) : 0f;
        healShown = Mathf.MoveTowards(healShown, Mathf.Max(nextNotch, healing ? fillShown : 0f), dt * 2f);
        if (healthHeal != null)
        {
            healthHeal.style.width = Length.Percent(healShown * 100f);
            healthHeal.style.opacity = healing ? 0.55f + 0.3f * Mathf.Sin(now * 5f) : 0f;
        }
        // The shine running along the fill after each step.
        if (healthSweep != null)
        {
            float s = (now - sweepAt) / SweepSeconds;
            healthSweep.style.display = s >= 0f && s <= 1f ? DisplayStyle.Flex : DisplayStyle.None;
            healthSweep.style.left = Length.Percent(Mathf.Lerp(-15f, 105f, s));
        }
        // Rising "+".
        for (int i = sparkles.Count - 1; i >= 0; i--)
        {
            (Label el, float born, float x) = sparkles[i];
            float t = (now - born) / SparkleSeconds;
            if (t > 1f) { el.RemoveFromHierarchy(); sparkles.RemoveAt(i); continue; }
            el.style.left = x;
            el.style.top = 8f - 46f * Mathf.Max(0f, t);
            el.style.opacity = t < 0f ? 0f : 1f - t * t;
        }

        // The heart: jumps when hit, and beats (two quick thumps a second) when you're low.
        iconPop = Mathf.MoveTowards(iconPop, 0f, dt * 4f);
        healPop = Mathf.MoveTowards(healPop, 0f, dt * 3f);
        float beat = 0f;
        if (target > 0f && target < 0.25f)
        {
            float p = Mathf.Repeat(now * 1.1f, 1f);
            beat = Mathf.Max(Mathf.Exp(-Mathf.Pow((p - 0.1f) / 0.05f, 2f)), 0.6f * Mathf.Exp(-Mathf.Pow((p - 0.3f) / 0.05f, 2f)));
        }
        float scale = 1f + 0.3f * iconPop * iconPop + 0.14f * beat + 0.22f * healPop * healPop;
        if (healthIcon != null)
        {
            healthIcon.style.scale = new Scale(new Vector3(scale, scale, 1f));
            float glow = healing ? 0.5f + 0.3f * Mathf.Sin(now * 5f) : 0f;   // the heart glows teal while healing
            healthIcon.style.unityBackgroundImageTintColor = Color.Lerp(Color.white, HealTint, Mathf.Max(glow, healPop));
        }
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

    // Redraws only when the synced order list changed (its Version) or the HUD was rebuilt (ordersSeen reset).
    private void UpdateOrders()
    {
        if (orders == null) return;
        ShopRequests requests = ShopRequests.Instance;
        int version = requests != null ? requests.Version : -1;
        if (requests == ordersFrom && version == ordersSeen) return;
        ordersFrom = requests;
        ordersSeen = version;
        orders.Clear();
        if (requests == null) return;
        foreach (RequestEntry e in requests.Open)
        {
            if (!e.Accepted) continue;
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("hud-order");
            card.EnableInClassList("done", e.Done);
            ItemData item = ItemData.Find(e.ItemId);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hud-order-icon");
            if (item != null && item.icon != null) icon.style.backgroundImage = new StyleBackground(item.icon);
            card.Add(icon);
            var count = new Label($"{Mathf.Min(e.Progress, e.Count)}/{e.Count}") { pickingMode = PickingMode.Ignore };
            count.AddToClassList("hud-order-count");
            card.Add(count);
            var gem = new VisualElement { pickingMode = PickingMode.Ignore };
            gem.AddToClassList("hud-gem");
            gem.AddToClassList("hud-gem-small");
            card.Add(gem);
            var bonus = new Label($"+{e.Bonus}") { pickingMode = PickingMode.Ignore };
            bonus.AddToClassList("hud-order-bonus");
            card.Add(bonus);
            orders.Add(card);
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
        Sfx.AttachUi(root);                          // click / hover sounds on every button

        pauseCard = root.Q<VisualElement>("pause");
        codeLabel = root.Q<Label>("code-label");
        copyButton = root.Q<Button>("copy-button");
        leaveButton = root.Q<Button>("leave-button");
        resumeButton = root.Q<Button>("resume-button");
        pauseSettingsButton = root.Q<Button>("pause-settings-button");
        codeRow = root.Q<VisualElement>("code-row");
        hints = new ControlHints(root.Q<VisualElement>("hints"));
        if (resumeButton != null) resumeButton.clicked += Resume;
        if (pauseSettingsButton != null) pauseSettingsButton.clicked += () => ShowSettings(!settings.IsOpen);
        settings = new SettingsPanel();
        pauseCard?.Add(settings.Root);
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
        var noteRow = new VisualElement { name = "note-row", pickingMode = PickingMode.Ignore };
        noteRow.AddToClassList("hud-note-row");
        note = new Label { name = "note", pickingMode = PickingMode.Ignore };
        note.AddToClassList("hud-note");
        noteRow.Add(note);
        root.Add(noteRow);

        // Guns: four spread ticks round the crosshair, and the rounds row beside the hotbar (made here, and put just
        // after the crosshair and the hotbar so the pause menu still draws over them).
        crosshair = root.Q<VisualElement>("crosshair");
        gunSight = new VisualElement { name = "gun-sight", pickingMode = PickingMode.Ignore };
        gunSight.AddToClassList("hud-gun-sight");
        for (int i = 0; i < 4; i++)
        {
            ticks[i] = new VisualElement { pickingMode = PickingMode.Ignore };
            ticks[i].AddToClassList("hud-tick");
            ticks[i].AddToClassList(i < 2 ? "v" : "h");
            gunSight.Add(ticks[i]);
        }
        if (crosshair != null) crosshair.parent.Insert(crosshair.parent.IndexOf(crosshair) + 1, gunSight);
        else root.Add(gunSight);
        // The hit marker: the same four ticks, turned 45° into an ×, in amber.
        hitMarker = new VisualElement { name = "hit-marker", pickingMode = PickingMode.Ignore };
        hitMarker.AddToClassList("hud-hit");
        for (int i = 0; i < 4; i++)
        {
            var tick = new VisualElement { pickingMode = PickingMode.Ignore };
            tick.AddToClassList("hud-hit-tick");
            tick.AddToClassList(i < 2 ? "v" : "h");
            const float gap = 6f, length = 10f;
            if (i == 0) tick.style.top = -gap - length;
            else if (i == 1) tick.style.top = gap;
            else if (i == 2) tick.style.left = -gap - length;
            else tick.style.left = gap;
            hitMarker.Add(tick);
        }
        gunSight.parent.Insert(gunSight.parent.IndexOf(gunSight) + 1, hitMarker);
        // The action ring (axe charge, harpoon rope, reload), drawn in code like the breath ring.
        actionRing = new VisualElement { name = "action-ring", pickingMode = PickingMode.Ignore };
        actionRing.AddToClassList("hud-action-ring");
        actionRing.generateVisualContent += DrawActionRing;
        actionRing.style.display = ringKind == Ring.None ? DisplayStyle.None : DisplayStyle.Flex;
        hitMarker.parent.Insert(hitMarker.parent.IndexOf(hitMarker), actionRing);   // under the hit marker
        roundsRow = new VisualElement { name = "rounds", pickingMode = PickingMode.Ignore };
        roundsRow.AddToClassList("hud-rounds");
        roundsRow.EnableInClassList("reloading", roundsLoading);
        VisualElement bar = root.Q<VisualElement>("hotbar");
        if (bar != null) bar.parent.Insert(bar.parent.IndexOf(bar) + 1, roundsRow);
        else root.Add(roundsRow);
        roundPips.Clear();
        sightGapShown = -1f;
        int cap = roundsCap;
        roundsCap = -1;   // build the row again for this UI
        ShowRounds(roundsLoaded, cap, roundsShells);
        ShowSight();
        if (noteUntil > Time.time) { note.text = noteText; note.AddToClassList("show"); }
        orders = new VisualElement { name = "orders", pickingMode = PickingMode.Ignore };
        orders.AddToClassList("hud-orders");
        root.Add(orders);
        ordersSeen = -2;   // draw them into the new HUD on the next frame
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
        if (healthRoot != null)
        {
            // Built here (not in the UXML): the healing glow under the fill, the shine inside it, four notches on top.
            VisualElement inner = healthFill.parent;
            healthHeal = new VisualElement { name = "health-heal", pickingMode = PickingMode.Ignore };
            healthHeal.AddToClassList("hud-health-heal");
            inner.Insert(inner.IndexOf(healthFill), healthHeal);
            healthFill.style.overflow = Overflow.Hidden;
            healthSweep = new VisualElement { pickingMode = PickingMode.Ignore };
            healthSweep.AddToClassList("hud-health-sweep");
            healthFill.Add(healthSweep);
            for (int i = 1; i < 4; i++)
            {
                var notch = new VisualElement { pickingMode = PickingMode.Ignore };
                notch.AddToClassList("hud-health-notch");
                notch.style.left = Length.Percent(i * 25f);
                inner.Add(notch);
            }
            sparkles.Clear();
            healthShown = false;   // the fresh bar starts hidden; UpdateHealth slides it in if needed
            slideX = HiddenX;
            healthRoot.style.display = DisplayStyle.None;
        }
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
        if (codeRow != null) codeRow.style.display = hasCode ? DisplayStyle.Flex : DisplayStyle.None;   // solo: no code at all
        if (copyButton != null) copyButton.style.display = hasCode && !SessionInfo.CodeHidden ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void Copy()
    {
        GUIUtility.systemCopyBuffer = SessionInfo.JoinCode;
        copyButton.AddToClassList("copied");   // flashes amber: copied
        copyButton.schedule.Execute(() => copyButton.RemoveFromClassList("copied")).ExecuteLater(900);
    }

    // LEAVE: the host saves first (RelayConnector.BeforeLeave → WorldSave) and ends the voyage for everyone; a guest
    // only leaves themselves.
    private void Leave() { if (RelayConnector.Instance != null) RelayConnector.Instance.Leave(); }

    // RESUME = the same as pressing Esc again: back to playing (cursor locked, mouse looks).
    private void Resume()
    {
        PlayerInteractor me = PlayerInteractor.Local;
        if (me != null && me.Movement != null) me.Movement.SetUIMode(false);
    }

    private void ShowSettings(bool open)
    {
        if (settings == null) return;
        settings.SetOpen(open);
        pauseSettingsButton?.EnableInClassList("selected", open);
    }
}
