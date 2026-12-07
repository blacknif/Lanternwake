// Lanternwake - Bearing
// The crew's companion: a little lantern spirit (the First Light's lost spark, GDD) that hops after the nearest
// crewmate on land, floats over the water, and rides the boat with you (it parents to the boat like players do).
// Walk up and press E ("Talk") for a hint about what to do next; everyone sees its words as subtitles.
// Step 1 (1 Dec): following + hints. Step 2: its voice (Kokoro clips, BearingLines) + lines on events (BearingEvents):
// 3D from Bearing up close, flat and quieter for crewmates far away, so everyone hears it. Step 3: what it learns
// at each relit lighthouse. The host moves it (NetworkTransform, parent synced); every PC animates its hop and glow.
// One scene object: Lanternwake → Bearing → Add Bearing At Scene View builds the placeholder.
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

public class Bearing : NetworkBehaviour, IInteractable
{
    [Header("Following")]
    [Tooltip("It sets off after you once you're further than this (m)...")]
    [SerializeField] private float startDistance = 3f;
    [Tooltip("...and stops this close to you (m), on whatever side it's on. In between it stays put and watches you.")]
    [SerializeField] private float stopDistance = 1.8f;
    [Tooltip("Closer than this (m) it steps back out of your way.")]
    [SerializeField] private float tooClose = 0.9f;
    [Tooltip("How quickly it gets up to speed and slows down (m/s²).")]
    [SerializeField] private float acceleration = 10f;
    [Tooltip("Hopping speed (m/s); you jog at 3.5, sprint at 5.5.")]
    [SerializeField] private float speed = 5f;
    [Tooltip("Further than this behind (m), it hurries.")]
    [SerializeField] private float hurryDistance = 10f;
    [SerializeField] private float hurrySpeed = 12f;
    [Tooltip("Further than this (m), it just appears beside you (you ran off, sailed off, or woke on the boat).")]
    [SerializeField] private float jumpDistance = 60f;
    [Tooltip("Over water it floats this high above the waves (m).")]
    [SerializeField] private float floatHeight = 0.35f;

    [Header("Talking")]
    [Tooltip("Seconds between hints (anyone asking).")]
    [SerializeField] private float askCooldown = 3f;
    [Tooltip("Every this many sales, Bearing remembers a place nobody has found yet and marks it on the chart.")]
    [SerializeField, Min(1)] private int salesPerPlaceHint = 3;
    [Tooltip("Host check: how close you must be to ask (m).")]
    [SerializeField] private float askDistance = 5f;

    [Header("Look (placeholder; found by name if empty)")]
    [Tooltip("What hops and sways (\"Body\").")]
    [SerializeField] private Transform body;
    [Tooltip("Its inner light: flickers, and brightens while it speaks.")]
    [SerializeField] private Light glow;

    public static Bearing Instance { get; private set; }
    private static readonly Color Amber = new Color(1f, 0.62f, 0.15f);

    // Host
    private Transform following;
    private float nextAsk, yVelocity, pace;
    private bool walking;
    // Every PC
    private Vector3 bodyRest, lastPosition;
    private float moving, hopPhase, speakingUntil, glowBase;
    private Renderer[] looks;
    private AudioSource near3D, far2D;
    private float busyUntil;   // host: still talking (events wait, hints are refused)

    // Host: lines waiting their turn, so a new line never cuts off the one he's saying. Important ones go to the front.
    // A line still waiting after 15 s is dropped (it's no longer about what's happening).
    private readonly List<(string id, float until)> queue = new List<(string, float)>();
    private const int QueueMax = 3;
    private int sales;         // host: sales since the session started (not saved: only paces the place hints)
    private bool placeNext;    // host: asking alternates story hint / a new place, while places are left
    private MaterialPropertyBlock block;

    private void Awake()
    {
        Instance = this;
        if (body == null) body = transform.Find("Body");
        if (glow == null) glow = GetComponentInChildren<Light>(true);
        if (body != null) bodyRest = body.localPosition;
        glowBase = glow != null ? glow.intensity : 1.5f;
        looks = GetComponentsInChildren<Renderer>(true);
        // Its voice: 3D from where it stands, and a flat copy that fades in for crewmates far away.
        near3D = gameObject.AddComponent<AudioSource>();
        near3D.playOnAwake = false;
        near3D.spatialBlend = 1f;
        near3D.rolloffMode = AudioRolloffMode.Linear;
        near3D.minDistance = 3f;
        near3D.maxDistance = 30f;
        far2D = gameObject.AddComponent<AudioSource>();
        far2D.playOnAwake = false;
        far2D.spatialBlend = 0f;
        far2D.volume = 0f;
        SoundMix.Route(near3D, SoundChannel.Bearing);   // Settings → AUDIO → Bearing
        SoundMix.Route(far2D, SoundChannel.Bearing);
        if (GetComponent<BearingEvents>() == null) gameObject.AddComponent<BearingEvents>();
        block = new MaterialPropertyBlock();
        lastPosition = transform.position;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (IsServerInitialized) { Follow(Time.deltaTime); NextInQueue(); }
        if (IsClientInitialized || IsServerInitialized) Show(Time.deltaTime);
    }

    // ============ Host: following ============
    private void Follow(float dt)
    {
        following = Nearest();
        if (following == null) return;

        // Ride the boat the crewmate is on (like players do), so it moves with the deck between updates.
        BoatDeck deck = following.GetComponentInParent<BoatDeck>();
        Transform wantParent = deck != null && deck.ParentTarget != null ? deck.ParentTarget.transform : null;
        if (transform.parent != wantParent)
        {
            if (wantParent != null) NetworkObject.SetParent(deck.ParentTarget);
            else NetworkObject.UnsetParent();
        }

        Vector3 here = transform.position;
        Vector3 toYou = Flat(following.position - here);
        float distance = toYou.magnitude;
        Vector3 direction = distance > 0.01f ? toYou / distance : transform.forward;
        if (distance > jumpDistance)
        {
            // Pops up beside you (you ran or sailed off, or woke on the boat).
            Vector3 beside = following.position - Flat(following.forward).normalized * stopDistance;
            transform.position = new Vector3(beside.x, StandHeight(beside, following.position.y), beside.z);
            yVelocity = pace = 0f;
            walking = false;
            return;
        }

        // Like a pet: it waits while you're near (turning your view doesn't move it), sets off once you're past
        // Start Distance, and stops at Stop Distance on the side it's already on. It never runs round you.
        if (distance > startDistance) walking = true;
        else if (distance <= stopDistance) walking = false;
        float wantPace = walking ? (distance > hurryDistance ? hurrySpeed : speed) : 0f;
        Vector3 heading = direction;
        if (!walking && distance < tooClose) { wantPace = 1.5f; heading = -direction; }   // you walked into it: step back
        if (walking) wantPace = Mathf.Min(wantPace, (distance - stopDistance) * 4f + 0.5f);   // ease in to the stop
        pace = Mathf.MoveTowards(pace, wantPace, acceleration * dt);

        Vector3 next = here + heading * (pace * dt);
        // Up and down: rises quickly onto steps and the deck, drops more gently.
        float wantY = StandHeight(next, Mathf.Max(here.y, following.position.y));
        float newY = Mathf.SmoothDamp(here.y, wantY, ref yVelocity, wantY > here.y ? 0.08f : 0.18f);
        transform.position = new Vector3(next.x, newY, next.z);

        // Always looks at you (it walks towards you anyway); turns calmly.
        if (toYou.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toYou), 1f - Mathf.Exp(-dt * 4f));
    }

    // The nearest crewmate who's up (or anyone, if all are downed).
    private Transform Nearest()
    {
        Transform best = null, any = null;
        float bestSq = float.MaxValue;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
        {
            if (p == null) continue;
            if (any == null) any = p.transform;
            if (p.TryGetComponent(out PlayerHealth h) && h.IsDowned) continue;
            float sq = (p.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p.transform; }
        }
        return best != null ? best : any;
    }

    // Where its feet go at this point: the ground (sand, rock, the deck, the dock), or floating on the sea. Looks from
    // a little above `near` (it or you), so it steps up onto docks and decks but never onto a roof over your head.
    private float StandHeight(Vector3 p, float near)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.GetHeight(p) : float.NegativeInfinity;
        float best = float.MaxValue, ground = float.NegativeInfinity;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, near + 1.2f, p.z), Vector3.down, 12f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Creature>() != null) continue;
            best = h.distance;
            ground = h.point.y;
        }
        return Mathf.Max(ground, sea + floatHeight);
    }

    // ============ Talking ============
    public bool CanInteract(PlayerInteractor who) => true;
    public string GetPrompt(PlayerInteractor who) => "Talk";
    public void Interact(PlayerInteractor who) => AskServerRpc();

    [ServerRpc(RequireOwnership = false)]
    private void AskServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (player == null || Time.time < nextAsk || Time.time < busyUntil) return;
        if (Vector3.Distance(player.transform.position, transform.position) > askDistance) return;
        nextAsk = Time.time + askCooldown;
        // While places are left to find, every other ask points one out; otherwise the story hint.
        placeNext = !placeNext;
        if (placeNext && PointOutPlace()) return;
        Say(BearingLines.Hint());
    }

    /// <summary>Host: still saying something?</summary>
    public bool IsTalking => Time.time < busyUntil;

    /// <summary>Host: Bearing says this line (an id from BearingLines.json) to the whole crew: its voice and the
    /// subtitles on every PC.</summary>
    // ============ Places to find (host) ============
    public override void OnStartServer()
    {
        base.OnStartServer();
        SellZone.Sold += OnSold;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        SellZone.Sold -= OnSold;
    }

    private void OnSold()
    {
        sales++;
        if (sales % salesPerPlaceHint == 0) PointOutPlace();
    }

    // The closest unfound place goes on the chart (its name pops up for everyone) and Bearing says it remembers one.
    private bool PointOutPlace()
    {
        if (CrewChart.Instance == null) return false;
        PointOfInterest place = PointOfInterest.NearestUnfound(transform.position);
        if (place == null) return false;
        CrewChart.Instance.RevealAndShow(place.PlaceName);
        Say(BearingLines.Pick("place"));
        return true;
    }

    /// <summary>Host: say this line now, or after the one he's saying (important = next in line).</summary>
    public void Say(string lineId, bool important = false)
    {
        if (!IsServerInitialized || BearingLines.Text(lineId) == null) return;
        if (IsTalking)
        {
            foreach (var q in queue) if (q.id == lineId) return;   // already waiting
            var entry = (lineId, Time.time + 15f);
            if (important) queue.Insert(0, entry); else queue.Add(entry);
            while (queue.Count > QueueMax) queue.RemoveAt(queue.Count - 1);
            return;
        }
        busyUntil = Time.time + LineSeconds(lineId);
        SayObserversRpc(lineId);
    }

    private void NextInQueue()
    {
        if (IsTalking) return;
        while (queue.Count > 0)
        {
            var (id, until) = queue[0];
            queue.RemoveAt(0);
            if (Time.time <= until) { Say(id); return; }
        }
    }

    // How long a line takes: its voice, or reading time.
    private static float LineSeconds(string id)
    {
        AudioClip clip = BearingLines.Voice(id);
        string text = BearingLines.Text(id) ?? "";
        return clip != null ? clip.length + 0.6f : 2.5f + text.Length * 0.055f;
    }

    [ObserversRpc(RunLocally = true)]
    private void SayObserversRpc(string lineId)
    {
        string text = BearingLines.Text(lineId);
        if (text == null) return;
        float seconds = LineSeconds(lineId);
        speakingUntil = Time.time + seconds;
        GameHud.ShowSubtitle("Bearing", text, seconds);
        AudioClip clip = BearingLines.Voice(lineId);
        if (clip == null) return;
        near3D.clip = far2D.clip = clip;
        SoundMix.DuckFor(clip.length + 0.3f);   // music and ambience step back while he talks
        near3D.Play();
        far2D.Play();
        HearFrom(Camera.main);
    }

    // Close by you hear it from where it stands; further off (15-30 m and beyond) a flat, quieter copy takes over,
    // so a crewmate on the island still hears what Bearing tells the crew on the boat.
    private void HearFrom(Camera listener)
    {
        if (far2D == null || !far2D.isPlaying) return;
        float d = listener != null ? Vector3.Distance(listener.transform.position, transform.position) : 0f;
        far2D.volume = Mathf.Clamp01((d - 15f) / 15f) * 0.5f;
    }

    // ============ Every PC: how it looks ============
    private void Show(float dt)
    {
        // How fast it's moving over the ground (not counting the boat it rides on).
        Vector3 local = transform.parent != null ? transform.localPosition : transform.position;
        float v = dt > 0f ? Flat(local - lastPosition).magnitude / dt : 0f;
        lastPosition = local;
        moving = Mathf.Lerp(moving, Mathf.Clamp01(v / 2f), 1f - Mathf.Exp(-dt * 8f));

        // Hops while it moves (little arcs), bobs gently while it waits; leans into the hop.
        hopPhase += dt * Mathf.Lerp(2.2f, 11f, moving);
        float hop = Mathf.Abs(Mathf.Sin(hopPhase)) * 0.2f * moving;
        float idle = Mathf.Sin(Time.time * 2f) * 0.03f * (1f - moving);
        bool speaking = Time.time < speakingUntil;
        HearFrom(Camera.main);
        float chatter = speaking ? Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.03f : 0f;
        if (body != null)
        {
            body.localPosition = bodyRest + Vector3.up * (hop + idle + chatter);
            body.localRotation = Quaternion.Euler(8f * moving * Mathf.Cos(hopPhase), 0f, Mathf.Sin(Time.time * 1.3f) * 3f);
        }

        // A warm flicker inside; brighter while it speaks.
        float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 3f, 0.5f);
        float bright = (speaking ? 1.6f : 1f) * flicker;
        if (glow != null) glow.intensity = glowBase * bright;
        foreach (Renderer r in looks)
        {
            if (r == null || !r.sharedMaterial.IsKeywordEnabled("_EMISSION")) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", Amber * (2.2f * bright));
            r.SetPropertyBlock(block);
        }
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: Say A Hint (test)")]
    private void HintForTesting() { if (IsServerInitialized) Say(BearingLines.Hint()); }

    [ContextMenu("Host: Say Every Line (test, one every 9 s)")]
    private void EveryLineForTesting() { if (IsServerInitialized) StartCoroutine(EveryLine()); }

    private System.Collections.IEnumerator EveryLine()
    {
        foreach (string id in new[] { "greet", "first_sail", "fog_1", "leak_1", "downed_1", "snapjaw_wake", "snapjaw_crack_1",
                                      "snapjaw_slam_tip", "snapjaw_burrow_tip", "snapjaw_pillar", "snapjaw_beaten", "heart_pickup", "relit",
                                      "route_unlocked", "shard_placed" })
        {
            Say(id);
            yield return new WaitForSeconds(Mathf.Max(4f, LineSeconds(id) + 1f));
        }
    }
}
