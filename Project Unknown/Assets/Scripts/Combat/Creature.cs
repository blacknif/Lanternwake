// Lanternwake - Creature
// What every creature shares (the eel, the crab, Old Snapjaw, and the test dummy): health, the white flash when hit,
// being stunned (the lantern, step 2d), being hooked and reeled in by the harpoon, being rammed by the boat, and
// dying: it sinks into fog wisps and leaves its parts, worth more for a cleaner kill. The host decides everything;
// guests see it through the SyncVars, its NetworkTransform and two small RPCs (flash, dissolve).
// Kill → value: stunned + harpoon ×2 · harpoon ×1.5 (a kill while hooked counts as the harpoon's) · hammer ×1 · ram ×0.5.
// Put it on a creature's root with a collider, a kinematic Rigidbody, a NetworkObject and a NetworkTransform.
// Optimisation (Jovan, 21 Dec): a dead one goes back into FishNet's object pool (on every PC) and is reused by the next
// spawn, so OnStartNetwork puts it back to new. Live ones sit under Creatures/<kind> in the Hierarchy; far from your
// camera their animators rest (NearView).
using System;
using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Creature : NetworkBehaviour, IDamageable
{
    [Serializable]
    public class Drop
    {
        public ItemData item;
        [Min(1)] public int count = 1;
        [Range(0f, 1f)] public float chance = 1f;
    }

    [Tooltip("Hits it takes, in weapon damage (the harpoon and the hammer each do 1).")]
    [SerializeField, Min(0.1f)] private float maxHealth = 3f;
    [Tooltip("What it leaves behind when it dies.")]
    [SerializeField] private List<Drop> drops = new List<Drop>();

    [Header("Ramming")]
    [Tooltip("The boat hurts it when it hits faster than this (m/s).")]
    [SerializeField] private float ramMinSpeed = 2.5f;
    [Tooltip("Damage per m/s of the boat's speed in a ram.")]
    [SerializeField] private float ramDamagePerSpeed = 0.5f;

    [Header("Being reeled in")]
    [Tooltip("Reeled in no closer than this to the player (m).")]
    [SerializeField] private float reelStopDistance = 1.5f;

    [Header("Testing")]
    [Tooltip("Comes back this many seconds after dying, where it started (the test dummy). 0 = gone for good " +
             "(real creatures respawn through their area's spawner instead).")]
    [SerializeField, Min(0f)] private float respawnSeconds;

    private static readonly List<Creature> all = new List<Creature>();
    /// <summary>Every creature in the game right now (the lantern's flare looks through these).</summary>
    public static IReadOnlyList<Creature> All => all;

    private readonly SyncVar<bool> alive = new SyncVar<bool>(true);
    private readonly SyncVar<bool> stunned = new SyncVar<bool>();
    private readonly SyncVar<byte> mode = new SyncVar<byte>();   // the brain's way of moving (e.g. EelMove), for the looks

    private float health, stunEnds;
    private int hooks;
    private Vector3 home;
    private Quaternion homeRotation;
    private Renderer[] looks;
    private Collider[] colliders;
    private Vector3[] lookScales;
    private MaterialPropertyBlock block;
    private float flashUntil;
    private Coroutine dissolving;

    /// <summary>Host: it just died (its spawner counts it).</summary>
    public event Action<Creature> Died;
    /// <summary>Every PC: a one-off move started (a bite, a ram...), in the brain's own numbers (e.g. EelMove).</summary>
    public event Action<byte> Acted;
    /// <summary>Every PC: it was hit; which way the hit was travelling (zero if not known).</summary>
    public event Action<Vector3> Hurt;
    /// <summary>Every PC: stunned (true) or back to itself (false).</summary>
    public event Action<bool> StunChanged;
    /// <summary>Every PC: it has just died; its looks fade away now.</summary>
    public event Action Dying;

    /// <summary>Every PC: what its brain is doing right now (the brain's own numbers, e.g. EelMove).</summary>
    public byte Mode => mode.Value;

    /// <summary>Host (its brain): how it's moving now. Only sent when it changes.</summary>
    public void SetMode(byte value)
    {
        if (IsServerInitialized && mode.Value != value) mode.Value = value;
    }

    /// <summary>Host (its brain): a one-off move every PC should show (a bite, a ram...).</summary>
    public void Act(byte move)
    {
        if (IsServerInitialized) ActObserversRpc(move);
    }

    public bool IsAlive => alive.Value;
    public bool IsStunned => stunned.Value;
    public bool IsHooked => hooks > 0;

    /// <summary>The parts' grade for a kill like this (ItemData.Stars): 3 stars stunned + harpoon, 2 harpoon or blade
    /// (a clean cut, up close and risky), 1 hammer or gun (a bullet spoils the shell; the harpoon stays the way to make
    /// money), 0 rammed.</summary>
    public static int Grade(KillType kind, bool wasStunned) =>
        1 + (kind == KillType.Harpoon ? (wasStunned ? 3 : 2) : kind == KillType.Blade ? 2 : kind == KillType.Ram ? 0 : 1);

    /// <summary>What a kill like this makes the parts worth.</summary>
    public static float Multiplier(KillType kind, bool wasStunned) =>
        kind == KillType.Harpoon ? (wasStunned ? 2f : 1.5f) : kind == KillType.Blade ? 1.5f : kind == KillType.Ram ? 0.5f : 1f;

    private void Awake()
    {
        looks = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();
        lookScales = new Vector3[looks.Length];
        for (int i = 0; i < looks.Length; i++) lookScales[i] = looks[i].transform.localScale;
        block = new MaterialPropertyBlock();
        // On the host these run twice (as server and as client): the events go out once, from the client side.
        alive.OnChange += (_, isAlive, asServer) =>
        {
            ShowAlive(isAlive);
            if (!asServer && !isAlive) Dying?.Invoke();
        };
        stunned.OnChange += (was, now, asServer) => { if (!asServer && was != now) StunChanged?.Invoke(now); };
        GetComponent<Rigidbody>().isKinematic = true;   // moved by its own code (and the reel), never knocked about
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // A creature is moved by setting its position (kinematic), so touching the boat's hull would shove the boat out
    // of the way as if the creature weighed a mountain: enough eels at the hull could roll the boat over (Chu, 30 Nov).
    // Its body never touches the boat's own colliders; harpoons and hammers still hit it (they cast rays).
    private void Start() => IgnoreHulls();

    // Run again whenever its colliders come back on: Unity forgets an ignored pair once a collider is switched off.
    private void IgnoreHulls()
    {
        foreach (BoatDeck deck in BoatDeck.All)
            if (deck != null)
                foreach (Collider hull in deck.HullColliders)
                    foreach (Collider own in colliders)
                        if (hull != null && own != null) Physics.IgnoreCollision(own, hull, true);
    }

    // Every PC, each time it's spawned. A creature reused from the pool comes back as it was put away (shrunk, hidden,
    // perhaps glowing), so put it back to new; FishNet has already reset its SyncVars.
    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        flashUntil = 0f;
        stunEnds = 0f;
        hooks = 0;
        dissolving = null;   // stopped when it was switched off
        if (alive.Value) ShowAlive(true);
        UpdateGlow();        // clears any glow it was put away with
        // Shots still stuck in it from its last life go back to the EffectPool (their timer would, but maybe too late).
        // Done here, not as it's put away: Unity won't move children while their parent is being switched off.
        foreach (HarpoonFlight shot in GetComponentsInChildren<HarpoonFlight>(true)) EffectPool.Release(shot.gameObject);
        Group();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        health = maxHealth;
        home = transform.position;
        homeRotation = transform.rotation;
    }

    private void Update()
    {
        if (IsServerInitialized && stunned.Value && Time.time >= stunEnds) stunned.Value = false;
        if (flashUntil > 0f || stunned.Value || glowing) UpdateGlow();
    }

    // ============ Host ============
    public HitResult TakeHit(HitInfo hit)
    {
        if (!IsServerInitialized || !alive.Value) return HitResult.None;
        health -= hit.damage;
        FlashObserversRpc(hit.direction);
        if (health > 0f) return HitResult.Hit;
        KillType kind = hit.kind == KillType.Melee && IsHooked ? KillType.Harpoon : hit.kind;   // finished off on the line
        Die(kind, stunned.Value);
        return HitResult.Kill;
    }

    /// <summary>Host: stunned for this long (the lantern, step 2d).</summary>
    public void Stun(float seconds)
    {
        if (!IsServerInitialized || !alive.Value) return;
        stunEnds = Mathf.Max(stunEnds, Time.time + seconds);
        stunned.Value = true;
    }

    /// <summary>Host: a harpoon caught it (true) or let go (false).</summary>
    public void SetHooked(bool on) => hooks = Mathf.Max(0, hooks + (on ? 1 : -1));

    /// <summary>Host: the rope pulls it toward `towards` at `speed` m/s, stopping a little short.</summary>
    public void Pull(Vector3 towards, float speed, float dt)
    {
        if (!IsServerInitialized || !alive.Value) return;
        Vector3 to = towards - transform.position;
        float gap = to.magnitude - reelStopDistance;
        if (gap <= 0f) return;
        transform.position += to.normalized * Mathf.Min(gap, speed * dt);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServerInitialized || !alive.Value || collision.collider.GetComponentInParent<BoatDeck>() == null) return;
        float speed = collision.relativeVelocity.magnitude;
        if (speed < ramMinSpeed) return;
        TakeHit(new HitInfo { damage = speed * ramDamagePerSpeed, kind = KillType.Ram, point = collision.GetContact(0).point,
                              direction = -collision.relativeVelocity.normalized });
    }

    private void Die(KillType kind, bool wasStunned)
    {
        float multiplier = Multiplier(kind, wasStunned);
        Debug.Log($"[Creature] {name} killed by {kind}{(wasStunned ? " while stunned" : "")}: " +
                  $"{ItemData.Stars(Grade(kind, wasStunned))} stars, parts worth ×{multiplier:0.#}.", this);
        alive.Value = false;
        stunned.Value = false;
        hooks = 0;
        SpawnDrops(Grade(kind, wasStunned));
        Died?.Invoke(this);
        StartCoroutine(AfterDeath());
    }

    // Parts pop up out of where it died, graded by how cleanly it was taken.
    private void SpawnDrops(int grade)
    {
        foreach (Drop drop in drops)
        {
            if (drop.item == null || drop.item.worldPrefab == null || UnityEngine.Random.value > drop.chance) continue;
            for (int i = 0; i < drop.count; i++)
            {
                Vector3 at = transform.position + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f;
                GameObject go = WorldItem.FromPool(drop.item.worldPrefab, at, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                ServerManager.Spawn(go);
                if (go.TryGetComponent(out WorldItem item))
                {
                    item.Launch(Vector3.up * 3f + UnityEngine.Random.insideUnitSphere * 1.5f);
                    if (drop.item.graded) item.SetGrade(grade);
                }
            }
        }
    }

    private IEnumerator AfterDeath()
    {
        if (respawnSeconds <= 0f)
        {
            yield return new WaitForSeconds(1.5f);   // let the dissolve play on every PC
            ServerManager.Despawn(gameObject, DespawnType.Pool);   // kept for the next spawn, on every PC
            yield break;
        }
        yield return new WaitForSeconds(respawnSeconds);
        transform.SetPositionAndRotation(home, homeRotation);
        health = maxHealth;
        alive.Value = true;
    }

    // ============ Everyone: how it looks ============
    [ObserversRpc(RunLocally = true)]
    private void FlashObserversRpc(Vector3 direction)
    {
        flashUntil = Time.time + 0.15f;
        Hurt?.Invoke(direction);
        Sfx.Play("creature_hit", transform.position + Vector3.up * 0.5f, 0.8f, 30f, 0.1f);
    }

    [ObserversRpc(RunLocally = true)]
    private void ActObserversRpc(byte move)
    {
        Acted?.Invoke(move);
        Vector3 at = transform.position + Vector3.up * 0.5f;
        if (GetComponent<EelBrain>() != null) Sfx.Play("eel_hiss", at, 0.8f, 25f, 0.1f);
        else if (GetComponent<CrabBrain>() != null) Sfx.Play("crab_click", at, 0.7f, 20f, 0.1f);
    }

    private bool glowing;
    private static readonly Color StunGlow = new Color(1f, 0.62f, 0.15f);   // lantern amber: "shoot it now"

    // A quick flash to white when hit; a soft pulsing amber glow while stunned. Through a property block, so the
    // shared materials aren't changed.
    private void UpdateGlow()
    {
        float flash = Mathf.Clamp01((flashUntil - Time.time) / 0.15f);
        float stun = stunned.Value ? 0.35f + 0.15f * Mathf.Sin(Time.time * 4f) : 0f;
        Color glow = Color.white * (flash * 2f) + StunGlow * stun;
        glowing = flash > 0f || stun > 0f;
        foreach (Renderer r in looks)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", glow);
            r.SetPropertyBlock(block);
            if (glowing) r.sharedMaterial.EnableKeyword("_EMISSION");
        }
        if (flash <= 0f) flashUntil = 0f;
    }

    private void ShowAlive(bool isAlive)
    {
        if (dissolving != null) { StopCoroutine(dissolving); dissolving = null; }
        if (!isAlive) { dissolving = StartCoroutine(Dissolve()); return; }
        for (int i = 0; i < looks.Length; i++)
            if (looks[i] != null) { looks[i].enabled = true; looks[i].transform.localScale = lookScales[i]; }
        foreach (Collider c in colliders) if (c != null) c.enabled = true;
        IgnoreHulls();
    }

    // ============ Far away, and the Hierarchy ============
    /// <summary>How far from this PC's camera a creature is still animated (m). Further off it's lost in the fog.</summary>
    public const float AnimateRange = 80f;
    private static Vector3 viewPoint;
    private static float viewReach;
    private static int viewFrame = -1;

    /// <summary>Every PC: close enough to this PC's camera to be worth animating? (Worked out once a frame; a zoomed
    /// view, aiming down the sights, reaches further.)</summary>
    public static bool NearView(Vector3 point)
    {
        if (viewFrame != Time.frameCount)
        {
            viewFrame = Time.frameCount;
            Camera cam = Camera.main;
            viewReach = cam != null ? AnimateRange * Mathf.Max(1f, GameSettings.FieldOfView / Mathf.Max(1f, cam.fieldOfView)) : -1f;
            if (cam != null) viewPoint = cam.transform.position;
        }
        return viewReach < 0f || (point - viewPoint).sqrMagnitude <= viewReach * viewReach;
    }

    // Play Mode starts without a domain reload in this project, so forget the last session's camera.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => viewFrame = -1;

    // Live creatures sit under Creatures/<kind> (Eel, Crab) in the Hierarchy. Ones placed in the scene, or under
    // something else, stay put.
    private void Group()
    {
        if (!NetworkObject.IsSceneObject && transform.parent == null) HierarchyFolders.Put(transform, "Creatures", name);
    }

    // Sinks a little and shrinks away while pale wisps rise out of it, then it's gone.
    private IEnumerator Dissolve()
    {
        foreach (Collider c in colliders) if (c != null) c.enabled = false;
        FogWisps.Puff(transform.position, 8);
        Sfx.Play("creature_die", transform.position + Vector3.up * 0.5f, 0.9f, 35f, 0.1f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            float s = 1f - t * t;
            for (int i = 0; i < looks.Length; i++) if (looks[i] != null) looks[i].transform.localScale = lookScales[i] * s;
            yield return null;
        }
        foreach (Renderer r in looks) if (r != null) r.enabled = false;
        dissolving = null;
    }

#if UNITY_EDITOR
    /// <summary>Editor (Add Test Creature): health, seconds until it comes back, and one drop.</summary>
    public void SetUpForTesting(float health, float respawn, params ItemData[] dropItems)
    {
        maxHealth = health;
        respawnSeconds = respawn;
        drops.Clear();
        foreach (ItemData d in dropItems) if (d != null) drops.Add(new Drop { item = d });
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    // Test tools: right-click the component's header during Play, as the host.
    [ContextMenu("Host: Stun 5 s (test)")]
    private void StunForTesting()
    {
        if (IsServerInitialized) Stun(5f);
        else Debug.Log("[Creature] Only the host, during Play.");
    }

    [ContextMenu("Host: Kill by Harpoon (test)")]
    private void KillForTesting()
    {
        if (IsServerInitialized && alive.Value) Die(KillType.Harpoon, stunned.Value);
    }
}
