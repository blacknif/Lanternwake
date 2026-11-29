// Lanternwake - Creature
// What every creature shares (the eel, the crab, Old Snapjaw, and the test dummy): health, the white flash when hit,
// being stunned (the lantern, step 2d), being hooked and reeled in by the harpoon, being rammed by the boat, and
// dying: it sinks into fog wisps and leaves its parts, worth more for a cleaner kill. The host decides everything;
// guests see it through the SyncVars, its NetworkTransform and two small RPCs (flash, dissolve).
// Kill → value: stunned + harpoon ×2 · harpoon ×1.5 (a kill while hooked counts as the harpoon's) · hammer ×1 · ram ×0.5.
// Put it on a creature's root with a collider, a kinematic Rigidbody, a NetworkObject and a NetworkTransform.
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

    private readonly SyncVar<bool> alive = new SyncVar<bool>(true);
    private readonly SyncVar<bool> stunned = new SyncVar<bool>();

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

    public bool IsAlive => alive.Value;
    public bool IsStunned => stunned.Value;
    public bool IsHooked => hooks > 0;

    /// <summary>What a kill like this makes the parts worth.</summary>
    public static float Multiplier(KillType kind, bool wasStunned) =>
        kind == KillType.Harpoon ? (wasStunned ? 2f : 1.5f) : kind == KillType.Ram ? 0.5f : 1f;

    private void Awake()
    {
        looks = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();
        lookScales = new Vector3[looks.Length];
        for (int i = 0; i < looks.Length; i++) lookScales[i] = looks[i].transform.localScale;
        block = new MaterialPropertyBlock();
        alive.OnChange += (_, isAlive, _) => ShowAlive(isAlive);
        GetComponent<Rigidbody>().isKinematic = true;   // moved by its own code (and the reel), never knocked about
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
        if (flashUntil > 0f) UpdateFlash();
    }

    // ============ Host ============
    public void TakeHit(HitInfo hit)
    {
        if (!IsServerInitialized || !alive.Value) return;
        health -= hit.damage;
        FlashObserversRpc();
        if (health > 0f) return;
        KillType kind = hit.kind == KillType.Melee && IsHooked ? KillType.Harpoon : hit.kind;   // finished off on the line
        Die(kind, stunned.Value);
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
        Debug.Log($"[Creature] {name} killed by {kind}{(wasStunned ? " while stunned" : "")}: parts worth ×{multiplier:0.#}.", this);
        alive.Value = false;
        stunned.Value = false;
        hooks = 0;
        SpawnDrops(multiplier);
        Died?.Invoke(this);
        StartCoroutine(AfterDeath());
    }

    // Parts pop up out of where it died (their worth comes with step 2e's stars).
    private void SpawnDrops(float multiplier)
    {
        foreach (Drop drop in drops)
        {
            if (drop.item == null || drop.item.worldPrefab == null || UnityEngine.Random.value > drop.chance) continue;
            for (int i = 0; i < drop.count; i++)
            {
                Vector3 at = transform.position + Vector3.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.3f;
                GameObject go = Instantiate(drop.item.worldPrefab, at, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                ServerManager.Spawn(go);
                if (go.TryGetComponent(out WorldItem item))
                    item.Launch(Vector3.up * 3f + UnityEngine.Random.insideUnitSphere * 1.5f);
            }
        }
    }

    private IEnumerator AfterDeath()
    {
        if (respawnSeconds <= 0f)
        {
            yield return new WaitForSeconds(1.5f);   // let the dissolve play on every PC
            ServerManager.Despawn(gameObject);
            yield break;
        }
        yield return new WaitForSeconds(respawnSeconds);
        transform.SetPositionAndRotation(home, homeRotation);
        health = maxHealth;
        alive.Value = true;
    }

    // ============ Everyone: how it looks ============
    [ObserversRpc(RunLocally = true)]
    private void FlashObserversRpc() => flashUntil = Time.time + 0.15f;

    // A quick flash to white and back, without touching the shared materials.
    private void UpdateFlash()
    {
        float t = Mathf.Clamp01((flashUntil - Time.time) / 0.15f);
        foreach (Renderer r in looks)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", Color.white * (t * 2f));
            r.SetPropertyBlock(block);
            if (t > 0f) r.sharedMaterial.EnableKeyword("_EMISSION");
        }
        if (t <= 0f) flashUntil = 0f;
    }

    private void ShowAlive(bool isAlive)
    {
        if (dissolving != null) { StopCoroutine(dissolving); dissolving = null; }
        if (!isAlive) { dissolving = StartCoroutine(Dissolve()); return; }
        for (int i = 0; i < looks.Length; i++)
            if (looks[i] != null) { looks[i].enabled = true; looks[i].transform.localScale = lookScales[i]; }
        foreach (Collider c in colliders) if (c != null) c.enabled = true;
    }

    // Sinks a little and shrinks away while pale wisps rise out of it, then it's gone.
    private IEnumerator Dissolve()
    {
        foreach (Collider c in colliders) if (c != null) c.enabled = false;
        FogWisps.Puff(transform.position, 8);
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
    public void SetUpForTesting(float health, float respawn, ItemData drop)
    {
        maxHealth = health;
        respawnSeconds = respawn;
        drops.Clear();
        if (drop != null) drops.Add(new Drop { item = drop });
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
