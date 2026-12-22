// Lanternwake - WorldItem
// An item lying in the world (on the deck, a dock, floating). Only the host simulates its physics; everyone else
// sees it through its NetworkTransform. Look at it and press E to pick it up (PlayerInventory asks the host).
// On a boat: once it has settled on the deck it becomes part of the boat (child of the boat, no more physics), so it
// rides along exactly through waves and turns and guests see it in the same spot. In the sea: it floats and bobs on
// the waves (the same waves on every PC). A lantern remembers whether it's lit (synced), so a lit lantern put down
// on the deck keeps lighting it.
// Optimisation (Jovan, 22 Dec): item objects come from FishNet's object pool (FromPool) and go back into it when picked
// up or sold, on every PC, so OnStartServer/OnStartClient put a reused one back to new. Loose ones sit under
// Items/<kind> in the Hierarchy. Far from every player a loose item rests (no physics) until someone comes near.
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class WorldItem : NetworkBehaviour, IInteractable
{
    [Tooltip("Which item this is (Assets/Resources/Items).")]
    [SerializeField] private ItemData data;

    [Header("On a boat")]
    [Tooltip("Seconds an item must lie still on a deck before it becomes part of the boat.")]
    [SerializeField] private float settleTime = 0.4f;
    [Tooltip("'Still' = moving slower than this compared with the deck under it (m/s).")]
    [SerializeField] private float settleSpeed = 0.25f;

    [Header("In the water")]
    [Tooltip("How strongly it floats. 2 = it floats half under water; higher = rides higher.")]
    [SerializeField] private float buoyancy = 2f;
    [Tooltip("How quickly bobbing up and down dies away. 1 = settles with no bounce; lower = bouncier.")]
    [SerializeField, Range(0f, 1.5f)] private float waterCalm = 0.8f;
    [Tooltip("How quickly the water slows it down sideways / spinning.")]
    [SerializeField] private float waterDrag = 1.5f, waterSpinDrag = 1.5f;
    [Tooltip("How strongly it turns the right way up while floating (a bell floats handle-up).")]
    [SerializeField] private float uprightStrength = 2f;

    private Rigidbody body;
    private RigidbodyInterpolation smoothing;   // the prefab's setting; only the host's own physics may use it
    private Collider[] colliders;
    private bool taken;            // host only: already picked up, so a second request in the same moment is refused
    private BoatDeck touchingDeck; // host only: the deck it's lying on, from the physics contacts
    private float lastDeckTouch = -1f, stillSince = -1f;
    private BoatDeck stuckOn;      // host only: the boat it has become part of
    private readonly SyncVar<bool> lit = new SyncVar<bool>();
    private readonly SyncVar<bool> washedUp = new SyncVar<bool>();   // lying on a beach (LootBeach): it glints
    private bool note;   // host only: a washed-up bottle with a note inside (LootBeach); read when picked up
    private readonly SyncVar<byte> grade = new SyncVar<byte>();   // a creature part's grade (ItemData.Stars), 0 = none   // a lantern's light (only used by Use = Light items)
    private bool parked;           // host only: resting, far from every player
    private float nextParkCheck;

    /// <summary>Host: which life this object is on (counts up each time it's spawned, as it's reused from the pool), so
    /// a list that remembers an item can tell it's been picked up even once the same object is back somewhere else.</summary>
    public int Life { get; private set; }

    /// <summary>Host: an item's world object at this spot, out of FishNet's object pool when one is spare (else made
    /// new). Not spawned yet: ServerManager.Spawn it as before.</summary>
    public static GameObject FromPool(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab.TryGetComponent(out NetworkObject nob) && InstanceFinder.NetworkManager != null)
            return InstanceFinder.NetworkManager.GetPooledInstantiated(nob, position, rotation, asServer: true).gameObject;
        return Instantiate(prefab, position, rotation);
    }

    public ItemData Data => data;
    public bool Lit => lit.Value;
    /// <summary>Host: the boat it has become part of (null while loose, floating or still settling).</summary>
    public BoatDeck StuckOn => stuckOn;
    /// <summary>Host: already picked up (about to disappear).</summary>
    public bool Taken => taken;
    /// <summary>Host: a gun's shots while it lies here (-1 = never fired = full). Only the host needs them: they
    /// go back into the hotbar slot on pickup.</summary>
    public int Ammo { get; private set; } = -1;
    public int Loaded { get; private set; } = -1;
    public void SetAmmo(int ammo, int loaded) { Ammo = ammo; Loaded = loaded; }
    /// <summary>A creature part's grade (0 = not graded). Same on every PC.</summary>
    public int Grade => grade.Value;
    /// <summary>Washed up on a beach and nobody has picked it up yet (its LootBeach keeps count of it, not the save).</summary>
    public bool WashedUp => washedUp.Value;
    /// <summary>Host: set a part's grade (its stars).</summary>
    public void SetGrade(int value) => grade.Value = (byte)Mathf.Clamp(value, 0, 4);

    /// <summary>Host: a freshly spawned item from a world save goes straight onto the boat, no settling.</summary>
    public void PlaceOnBoat(BoatDeck deck)
    {
        if (IsServerInitialized && deck != null && stuckOn == null) StickTo(deck);
    }

    /// <summary>Host: it washed up on a beach (LootBeach): it glints now and then on every PC, so it's easy to spot.</summary>
    public void SetWashedUp() => washedUp.Value = true;

    /// <summary>Host: a bottle with a note in it (LootBeach). Picking it up reads it: a place goes on the chart.</summary>
    public bool HasNote => note;
    public void SetNote() => note = true;

    /// <summary>Host: switch its light on/off (a lantern you put down keeps its state).</summary>
    public void SetLit(bool on) => lit.Value = on;

    private void Awake()
    {
        GameLayers.SetItemLayer(gameObject);   // players walk through items instead of standing on them
        body = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
        smoothing = body.interpolation;
        // Guests never simulate it: their NetworkTransform moves it. Rigidbody smoothing must be off there, or it keeps
        // putting the item back where its physics body last was — a settled item (whose NetworkTransform stops sending)
        // then stays put in the world while the boat moves and bobs around it. FishNet's own Rigidbody setting does the same.
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        // Despawned (picked up, sold) it goes back into the pool instead of being destroyed. Set as the default, not
        // per despawn: FishNet falls back to the default for an item stuck on the boat. Scene items are switched off.
        NetworkObject own = GetComponent<NetworkObject>();
        if (own != null && !own.IsSceneObject) own.SetDefaultDespawnType(DespawnType.Pool);
        lit.OnChange += (_, on, _) => ItemGlow.Apply(gameObject, data, on, withLight: true, withFlame: true);
        washedUp.OnChange += (_, on, _) => { if (on) Glint(); };
    }

    private void Glint()
    {
        if (TryGetComponent(out LootGlint glint)) glint.enabled = true;   // reused: it had one from an earlier life
        else gameObject.AddComponent<LootGlint>();
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        // Loose ones sit under Items/<kind> in the Hierarchy. Ones placed in the scene, or on the boat, stay put.
        if (!NetworkObject.IsSceneObject && transform.parent == null) HierarchyFolders.Put(transform, "Items", name);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        ItemGlow.Apply(gameObject, data, lit.Value, withLight: true, withFlame: true);
        if (washedUp.Value) Glint();
        else if (TryGetComponent(out LootGlint glint)) glint.enabled = false;   // reused, no longer washed up
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        // A reused item (from the pool) starts fresh: not taken, loose, no note, a gun full. (FishNet resets the SyncVars.)
        Life++;
        taken = note = parked = false;
        touchingDeck = stuckOn = null;
        lastDeckTouch = stillSince = -1f;
        nextParkCheck = Time.time + 3f;   // let it land first (a far beach's wash-up would rest in mid-air)
        Ammo = Loaded = -1;
        body.isKinematic = false;   // the host simulates it
        body.interpolation = smoothing;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
    }

    /// <summary>Host: give a freshly dropped/thrown item its speed.</summary>
    public void Launch(Vector3 velocity)
    {
        parked = false;
        body.isKinematic = false;
        body.interpolation = smoothing;
        body.linearVelocity = velocity;
    }

    /// <summary>Host: claim the item for one player. False if someone else already took it.</summary>
    public bool TryTake()
    {
        if (taken) return false;
        taken = true;
        return true;
    }

    // ============ Host physics ============
    private void OnCollisionStay(Collision collision)
    {
        if (!IsServerInitialized || stuckOn != null) return;
        // The deck itself, or cargo already stuck to it (it's a child of the boat too).
        BoatDeck deck = collision.collider.GetComponentInParent<BoatDeck>();
        if (deck == null) return;
        bool restingOnIt = false;   // lying ON it, not pressed against the hull's side while floating
        for (int i = 0; i < collision.contactCount && !restingOnIt; i++) restingOnIt = collision.GetContact(i).normal.y > 0.5f;
        if (!restingOnIt) return;
        touchingDeck = deck;
        lastDeckTouch = Time.time;
    }

    private void FixedUpdate()
    {
        if (!IsServerInitialized || stuckOn != null) return;
        if (Time.time >= nextParkCheck)
        {
            nextParkCheck = Time.time + 0.5f + Random.value * 0.2f;   // spread out, so they don't all check on one frame
            Park(!PlayerWithin(ParkRange));
        }
        if (parked || body.isKinematic) return;
        if (!Float()) TrySettle();   // never settles while floating
    }

    // Far from every player a loose item stops simulating (bobbing on the waves, sliding) and waits where it is until
    // someone comes near: nobody can see it move, and a lot of floating drops add up (Jovan, 22 Dec).
    private const float ParkRange = 150f;

    private void Park(bool far)
    {
        if (far == parked || (far && body.isKinematic)) return;
        parked = far;
        body.isKinematic = far;
        if (!far) body.interpolation = smoothing;
    }

    private bool PlayerWithin(float range)
    {
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && (p.transform.position - transform.position).sqrMagnitude < range * range) return true;
        return false;
    }

    // Archimedes, simply: the deeper the item's box is under the wave, the harder the water pushes it up.
    // True while it's in the water.
    private bool Float()
    {
        Ocean ocean = Ocean.Instance;
        if (ocean == null || colliders.Length == 0) return false;
        Bounds b = colliders[0].bounds;   // (the flame/light children have no colliders)
        for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
        float water = ocean.GetHeight(b.center);
        float submerged = Mathf.Clamp01((water - b.min.y) / Mathf.Max(0.05f, b.size.y));
        if (submerged <= 0.02f) return false;

        float dt = Time.fixedDeltaTime, height = Mathf.Max(0.05f, b.size.y);
        body.AddForce(Vector3.up * (-Physics.gravity.y * buoyancy * submerged), ForceMode.Acceleration);
        // The float acts like a spring (stiffer for small items). Damp its up/down motion by a share of "critical"
        // damping, so it settles on the surface instead of bouncing (was ~5 % of critical: very springy, Chu 16 Nov).
        float bobSpeed = Mathf.Sqrt(-Physics.gravity.y * buoyancy / height);   // rad/s it would bob at, undamped
        Vector3 v = body.linearVelocity;
        v.y /= 1f + 2f * waterCalm * bobSpeed * Mathf.Min(1f, submerged * 2f) * dt;
        float side = 1f + waterDrag * submerged * dt;                            // water is thick: no skimming along
        v.x /= side;
        v.z /= side;
        body.linearVelocity = v;
        body.angularVelocity /= 1f + waterSpinDrag * submerged * dt;
        Vector3 tilt = Vector3.Cross(transform.up, Vector3.up);         // grows the further it leans
        body.AddTorque(tilt * (uprightStrength * submerged), ForceMode.Acceleration);
        return true;
    }

    private void TrySettle()
    {
        bool onDeck = touchingDeck != null && Time.time - lastDeckTouch < 0.15f;
        if (!onDeck) { stillSince = -1f; return; }

        Vector3 relative = body.linearVelocity - touchingDeck.PointVelocity(body.worldCenterOfMass);
        Vector3 relativeSpin = body.angularVelocity - (touchingDeck.Body != null ? touchingDeck.Body.angularVelocity : Vector3.zero);
        if (relative.magnitude > settleSpeed || relativeSpin.magnitude > 1.5f) { stillSince = -1f; return; }

        if (stillSince < 0f) stillSince = Time.time;
        else if (Time.time - stillSince >= settleTime) StickTo(touchingDeck);
    }

    // Becomes part of the boat. It stops touching the boat's own colliders, or the (now immovable) item would shove the
    // boat around. Players still bump into it, and other items still land on it. Picking it up despawns it as usual.
    private void StickTo(BoatDeck deck)
    {
        stuckOn = deck;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;   // the boat's own smoothing now moves it
        foreach (Collider own in colliders)
            foreach (Collider hullPart in deck.HullColliders)
                Physics.IgnoreCollision(own, hullPart, true);
        base.NetworkObject.SetParent(deck.ParentTarget);    // world position stays; NetworkTransform syncs the parent
    }

    // ============ IInteractable (runs on the looking player's own PC) ============
    public bool CanInteract(PlayerInteractor who) => data != null && who.Inventory != null && who.Inventory.PickupBlocked(data) == null;

    public string GetPrompt(PlayerInteractor who)
    {
        if (data == null || who.Inventory == null) return null;
        return who.Inventory.PickupBlocked(data) ?? data.displayName;   // "E  Bottle": the key says take it (Chu, 24 Nov: few words)
    }

    public void Interact(PlayerInteractor who) => who.Inventory.RequestPickup(this);
}
