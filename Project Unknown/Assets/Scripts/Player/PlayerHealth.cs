// Lanternwake - PlayerHealth
// One heart and your breath (week 6). Under water you have about 20 s of breath (the ring round the crosshair), then
// the heart drains (a full one in ~8 s). An empty heart = downed: you float up to the surface (or lie down on land),
// the screen dims, and a crewmate has 30 s to help you up (hold E for 3 s next to you) — you come back with half a
// heart. Nobody comes (or you're sailing solo: 5 s) and you wake on the boat with a full heart, keeping your things.
// Healing (reworked 7 Dec, Jovan: "regen looks like losing health"): 10 s after the last hurt, the heart refills a
// quarter at a time (the bar's notches), one every 4 s; the HUD shows it in teal (Healing). No fall damage. Creatures (week 7) hurt you through Damage().
// The host decides all of it (from where everyone is, the same waves on every PC); your own PC shows the HUD and your
// breath ring. On the Player prefab: Lanternwake → Player → Add Health To Player.
using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PlayerHealth : NetworkBehaviour, IInteractable, IHoldToUse
{
    [Header("Breath")]
    [Tooltip("Seconds of breath with your head under water.")]
    [SerializeField, Min(1f)] private float breathSeconds = 20f;
    [Tooltip("Seconds to get all your breath back once your head is out of the water.")]
    [SerializeField, Min(0.5f)] private float breathRefillSeconds = 3f;
    [Tooltip("Your eyes, above your feet (m): the Keeper's are at 1.39. Under the waves here = holding your breath.")]
    [SerializeField] private float eyeHeight = 1.4f;

    [Header("Heart")]
    [Tooltip("Out of breath, a full heart empties in this many seconds.")]
    [SerializeField, Min(1f)] private float drownSeconds = 8f;
    [Tooltip("The heart starts refilling this long after you were last hurt (s).")]
    [SerializeField, Min(0f)] private float healDelay = 10f;
    [Tooltip("It refills this much at a time (0.25 = a quarter heart, one notch of the bar)...")]
    [SerializeField, Range(0.05f, 1f)] private float healStep = 0.25f;
    [Tooltip("...one step every this many seconds.")]
    [SerializeField, Min(0.2f)] private float healStepSeconds = 4f;

    [Header("Downed")]
    [Tooltip("Seconds a crewmate has to help you up before you wake on the boat.")]
    [SerializeField, Min(3f)] private float reviveWindow = 30f;
    [Tooltip("Sailing solo (nobody to help): you wake on the boat after this many seconds.")]
    [SerializeField, Min(1f)] private float soloWindow = 5f;
    [Tooltip("How long a crewmate holds E to help you up (s).")]
    [SerializeField, Min(0.5f)] private float reviveSeconds = 3f;
    [Tooltip("Host check: how close the helper must be (m). A bit more than the reach, for lag.")]
    [SerializeField, Min(1f)] private float reviveDistance = 3.5f;
    [Tooltip("Helped up with this much heart.")]
    [SerializeField, Range(0.1f, 1f)] private float reviveHeart = 0.5f;

    private readonly SyncVar<float> heart = new SyncVar<float>(1f, new SyncTypeSettings(0.1f));
    private readonly SyncVar<bool> downed = new SyncVar<bool>();
    private readonly SyncVar<bool> healing = new SyncVar<bool>();   // the heart is refilling (the HUD turns teal)
    private float nextHealStep;

    private PlayerMovement movement;
    private PlayerInteractor interactor;
    private KeeperAnimator keeper;
    private BoxCollider reviveBox;

    // Host
    private float serverBreath = 1f, lastHurt = -1000f, downedAt;
    private bool waking;
    // Your own PC
    private float localBreath = 1f, downedShownAt;
    private Volume dimView, edgeView;
    private Vignette edge;
    private float dimWeight, edgeHurt, edgeHelped, lastHurtShown = -10f;
    private static readonly Color HurtColour = new Color(0.55f, 0.08f, 0.05f), AirColour = new Color(0.01f, 0.12f, 0.16f),
                                  HelpedColour = new Color(0.75f, 0.45f, 0.08f);
    private static int crewCount = 1;
    private static float nextCrewCount;

    public bool IsDowned => downed.Value;
    public float Heart => heart.Value;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        interactor = GetComponent<PlayerInteractor>();
        keeper = GetComponent<KeeperAnimator>();
        downed.OnChange += OnDownedChanged;
        heart.OnChange += OnHeartChanged;

        // What a crewmate's look ray finds on a downed player (the Player layer itself is left out of that ray). Default
        // layer, a trigger, on only while you're downed and never on your own PC.
        var box = new GameObject("ReviveBox");
        box.transform.SetParent(transform, false);
        reviveBox = box.AddComponent<BoxCollider>();
        reviveBox.isTrigger = true;
        reviveBox.size = new Vector3(0.9f, 0.6f, 1.8f);   // the lying Keeper: head 0.6 m behind, feet 0.65 m in front
        reviveBox.center = new Vector3(0f, 0.3f, 0f);
        reviveBox.enabled = false;
    }

    private void OnDestroy()
    {
        downed.OnChange -= OnDownedChanged;
        heart.OnChange -= OnHeartChanged;
        if (dimView != null) { Destroy(dimView.sharedProfile); Destroy(dimView.gameObject); }
        if (edgeView != null) { Destroy(edgeView.sharedProfile); Destroy(edgeView.gameObject); }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (!IsOwner) return;
        GameHud.SetHeart(-1f);
        GameHud.SetBreath(1f, false);
        GameHud.SetDowned(-1);
    }

    private bool HeadUnder()
    {
        Ocean ocean = Ocean.Instance;
        Vector3 p = transform.position;
        return ocean != null && ocean.GetHeight(p) > p.y + eyeHeight;
    }

    // ============ Host ============
    /// <summary>Host (WorldSave): the heart this player had when the game was saved. The minute before it starts
    /// refilling begins again, so a saved scratch doesn't heal the moment you load.</summary>
    public void LoadHeart(float value)
    {
        if (!IsServerInitialized || downed.Value) return;
        heart.Value = Mathf.Clamp(value, 0.25f, 1f);
        if (heart.Value < 1f) lastHurt = Time.time;
    }

    /// <summary>Host: hurt this player (share of a full heart). Creatures use it from week 7. Ignored while downed.
    /// from = the creature that did it, so a cutlass guard can block or parry it (PlayerWeapons.ServerGuard).</summary>
    public void Damage(float amount, Component from = null)
    {
        if (!IsServerInitialized || downed.Value || amount <= 0f) return;
        amount = Guarded(amount, from);
        if (amount <= 0f) return;   // parried
        lastHurt = Time.time;
        float left = heart.Value - amount;
        if (left > 0f) { heart.Value = left; return; }
        heart.Value = 0f;
        downed.Value = true;
        downedAt = Time.time;
    }

    /// <summary>Host: hurt this player and throw them (a big hit, like Old Snapjaw's claws): `push` is the speed they
    /// fly off with (m/s). Not while downed (and a hit that downs you doesn't throw you).</summary>
    public void Hurt(float amount, Vector3 push, Component from = null)
    {
        if (!IsServerInitialized || downed.Value) return;
        float taken = Guarded(amount, from);
        if (taken <= 0f) return;   // parried: no damage and no throw
        Damage(taken);
        if (!downed.Value && push.sqrMagnitude > 0.01f) KnockTargetRpc(Owner, taken < amount ? push * 0.5f : push);   // blocked: half the throw
    }

    private PlayerWeapons weapons;
    // Host: what's left of a hit after this player's cutlass guard (all of it if they aren't guarding).
    private float Guarded(float amount, Component from)
    {
        if (from == null) return amount;
        if (weapons == null) weapons = GetComponent<PlayerWeapons>();
        return weapons != null ? weapons.ServerGuard(from, amount) : amount;
    }

    // Your own PC moves you (client-authoritative), so the throw happens there.
    [TargetRpc]
    private void KnockTargetRpc(NetworkConnection conn, Vector3 push)
    {
        if (movement != null) movement.Knock(push);
    }

    private void ServerTick(float dt)
    {
        if (downed.Value)
        {
            serverBreath = 1f;   // floating face up at the surface
            if (!waking && Time.time - downedAt >= Window(ServerManager.Clients.Count)) StartCoroutine(Wake());
            return;
        }
        bool under = HeadUnder();
        serverBreath = Mathf.Clamp01(serverBreath + (under ? -dt / breathSeconds : dt / breathRefillSeconds));
        if (under && serverBreath <= 0f) Damage(dt / drownSeconds);
        bool heal = heart.Value < 1f && Time.time - lastHurt >= healDelay;
        if (heal && !healing.Value) nextHealStep = Time.time + 0.6f;   // a moment for the teal glow to show first
        if (healing.Value != heal) healing.Value = heal;
        if (heal && Time.time >= nextHealStep)
        {
            // Up to the next notch: a part-heart (after drowning, say) lines up with the bar's quarters again.
            float steps = 1f / healStep;
            heart.Value = Mathf.Min(1f, (Mathf.Floor(heart.Value * steps + 0.001f) + 1f) / steps);
            nextHealStep = Time.time + healStepSeconds;
        }
    }

    private float Window(int players) => players <= 1 ? soloWindow : reviveWindow;

    // Test: select your player in the Hierarchy during Play (host), right-click PlayerHealth's header.
    [ContextMenu("Host: Hurt A Quarter Heart (test)")]
    private void HurtAQuarterForTesting()
    {
        if (!IsServerInitialized || downed.Value) return;
        Damage(0.25f);
    }

    // Nobody came: the screen fades, you're back on the boat, the heart's full.
    private IEnumerator Wake()
    {
        waking = true;
        WakeTargetRpc(Owner);
        yield return new WaitForSeconds(1.1f);   // their screen is dark and they're aboard by now
        downed.Value = false;
        heart.Value = 1f;
        serverBreath = 1f;
        lastHurt = -1000f;
        waking = false;
    }

    [ServerRpc(RequireOwnership = false)]
    private void ReviveServerRpc(NetworkConnection caller = null)
    {
        NetworkObject helper = caller?.FirstObject;
        if (helper == null || helper == NetworkObject || !downed.Value || waking) return;
        if (helper.TryGetComponent(out PlayerHealth helperHealth) && helperHealth.IsDowned) return;   // can't help from the floor
        if (Vector3.Distance(helper.transform.position, transform.position) > reviveDistance) return;
        downed.Value = false;
        heart.Value = reviveHeart;
        serverBreath = 1f;
        lastHurt = Time.time;   // a short wait before it starts refilling
        HelpedUpTargetRpc(Owner);
    }

    // ============ Your own PC ============
    // No messages (Chu, 24 Nov: few words): the fade and waking on the deck say it; being helped up is a warm flash.
    [TargetRpc]
    private void WakeTargetRpc(NetworkConnection conn) => StartCoroutine(WakeLocally());

    private IEnumerator WakeLocally()
    {
        GameHud.SetFade(true);
        yield return new WaitForSeconds(0.8f);
        if (movement != null) movement.ReturnToDeck();   // aboard already? you just get up where you are
        yield return new WaitForSeconds(0.7f);
        GameHud.SetFade(false);
    }

    [TargetRpc]
    private void HelpedUpTargetRpc(NetworkConnection conn) => edgeHelped = 1f;

    // Every PC: a downed crewmate can be helped up; your own PC: stop moving, dim the view, show the countdown.
    private void OnDownedChanged(bool before, bool now, bool asServer)
    {
        if (asServer) return;   // the host's own player gets the client call too
        reviveBox.enabled = now && !IsOwner;
        if (!IsOwner) return;
        if (movement != null) movement.SetDowned(now);
        if (interactor != null) interactor.Busy = now;
        downedShownAt = Time.time;
        if (!now) GameHud.SetDowned(-1);
        else GameHud.SetPrompt(null, false);
    }

    // Your own PC: losing heart flashes the screen edges red and shakes the bar (drowning ticks: at most twice a second).
    private void OnHeartChanged(float before, float now, bool asServer)
    {
        if (asServer || !IsOwner || now >= before - 0.0005f || Time.time - lastHurtShown < 0.5f) return;
        lastHurtShown = Time.time;
        edgeHurt = 1f;
        GameHud.Hurt();
    }

    private void Update()
    {
        if (IsServerInitialized) ServerTick(Time.deltaTime);

        // Every PC: the help-up box follows the lying Keeper (raised when floating in the water).
        if (reviveBox.enabled)
            reviveBox.center = new Vector3(0f, 0.3f + (keeper != null ? keeper.DownedLift : 0f), 0f);

        if (!IsOwner) return;
        float dt = Time.deltaTime;

        // Your breath ring: worked out here the same way as on the host, so it's smooth (the host's count decides).
        bool under = !downed.Value && HeadUnder();
        localBreath = Mathf.Clamp01(localBreath + (under ? -dt / breathSeconds : dt / breathRefillSeconds));
        GameHud.SetBreath(localBreath, !downed.Value && localBreath < 0.999f);
        GameHud.SetHeart(heart.Value);
        GameHud.SetHealing(healing.Value && !downed.Value);

        if (downed.Value)
        {
            if (Time.time >= nextCrewCount)   // how many of you are sailing (for the message and its countdown)
            {
                nextCrewCount = Time.time + 1f;
                crewCount = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None).Length;
            }
            // Just the seconds a crewmate has left; sailing solo there's nobody to wait for, so nothing.
            float left = Window(crewCount) - (Time.time - downedShownAt);
            GameHud.SetDowned(crewCount <= 1 ? -1 : Mathf.Max(0, Mathf.CeilToInt(left)));
        }
        UpdateDimView(dt);
        UpdateEdges(dt);
    }

    // The screen edges tell you how you're doing, no words: red after a hit; a slow red pulse when your heart is low;
    // dark teal closing in as your breath runs out; a warm amber flash when a crewmate helps you up.
    private void UpdateEdges(float dt)
    {
        edgeHurt = Mathf.MoveTowards(edgeHurt, 0f, dt * 2.5f);
        edgeHelped = Mathf.MoveTowards(edgeHelped, 0f, dt * 1.2f);
        float h = heart.Value;
        float low = !downed.Value && !healing.Value && h > 0f && h < 0.25f ?   // not while healing: that would read as hurting
                     0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2.2f) : 0f;
        float air = !downed.Value && localBreath < 0.3f && HeadUnder() ? 1f - localBreath / 0.3f : 0f;

        float hurtI = 0.5f * edgeHurt, lowI = 0.28f * low, airI = 0.45f * air, helpI = 0.45f * edgeHelped;
        float total = hurtI + lowI + airI + helpI;
        float intensity = Mathf.Max(Mathf.Max(hurtI, lowI), Mathf.Max(airI, helpI));
        if (edgeView == null)
        {
            if (intensity <= 0.01f) return;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            edge = profile.Add<Vignette>(true);
            edge.smoothness.Override(0.8f);
            edge.rounded.Override(false);
            var go = new GameObject("Screen Edges");
            go.transform.SetParent(transform, false);
            edgeView = go.AddComponent<Volume>();
            edgeView.isGlobal = true;
            edgeView.priority = 120f;   // over the underwater and downed looks, only while it shows something
            edgeView.sharedProfile = profile;
        }
        bool on = intensity > 0.01f;
        edgeView.enabled = on;   // off = it leaves the other looks' vignettes alone
        if (!on) return;
        // The colour is the mix of whatever is showing, weighted by how strongly each shows.
        Color colour = (HurtColour * (hurtI + lowI) + AirColour * airI + HelpedColour * helpI) / Mathf.Max(total, 0.0001f);
        edge.color.Override(colour);
        edge.intensity.Override(intensity);
    }

    // Downed: the world goes grey and dark round the edges (a post-processing volume made here, no asset needed).
    private void UpdateDimView(float dt)
    {
        dimWeight = Mathf.MoveTowards(dimWeight, downed.Value ? 1f : 0f, dt / 0.6f);
        if (dimView == null)
        {
            if (dimWeight <= 0f) return;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
            colour.saturation.Override(-65f);
            colour.postExposure.Override(-0.5f);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.85f);
            vignette.color.Override(new Color(0.02f, 0.05f, 0.08f));
            var go = new GameObject("Downed View");
            go.transform.SetParent(transform, false);
            dimView = go.AddComponent<Volume>();
            dimView.isGlobal = true;
            dimView.priority = 110f;   // over the underwater look
            dimView.sharedProfile = profile;
        }
        dimView.weight = dimWeight;
        dimView.enabled = dimWeight > 0f;
    }

    // ============ IInteractable / IHoldToUse: a crewmate looking at you while you're downed ============
    public float HoldSeconds => reviveSeconds;
    public bool CanInteract(PlayerInteractor who) => downed.Value && who != null && who.NetworkObject != NetworkObject;

    public string GetPrompt(PlayerInteractor who)
    {
        return downed.Value ? "Help up" : null;   // their name tag already says who it is
    }

    public void Interact(PlayerInteractor who) => ReviveServerRpc();
}
