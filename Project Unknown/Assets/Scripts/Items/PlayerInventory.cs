// Lanternwake - PlayerInventory
// Your 3-slot hotbar plus one heavy item carried in both hands. The host owns it all (synced, so everyone agrees and
// saves can store it later); your PC only asks: E picks up (via WorldItem), 1/2/3 or the scroll wheel switch slots
// (the number of the slot in your hand again puts it away: empty hand; with the hotbar full you can still pick up one
// more item, straight into that spare hand, and it's put down when you switch back to the hotbar),
// G drops (tap) or throws (hold), left mouse uses the item (ring the bell, light the lantern).
// The item you hold shows in your view (you) and in your Keeper's hands (everyone else).
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>One hotbar slot: which item ("" = empty), whether it's switched on (a lantern's light), how many are
/// stacked in it (items with Max Stack above 1, e.g. Repair Patches; 0 is read as 1 for a filled slot), and for a gun
/// its shots: Ammo = all it carries, Loaded = how many of those are in the magazine.</summary>
public struct ItemSlot
{
    public string Id;
    public bool On;
    public int Count;
    public int Ammo;
    public int Loaded;
    public int Grade;   // a creature part's stars + 1 (0 = not graded)
}

public class PlayerInventory : NetworkBehaviour
{
    public const int SlotCount = 3;
    /// <summary>The spare hand: selected = an empty hand, which can hold one more item when the hotbar is full.
    /// Never shown on the hotbar.</summary>
    public const int HandSlot = SlotCount;
    /// <summary>Hotbar slots plus the spare hand (for anything that looks through everything you carry).</summary>
    public const int AllSlots = SlotCount + 1;

    [Tooltip("Player (PlayerMovement): UI mode (Esc) blocks the keys; your speed is added to throws.")]
    [SerializeField] private PlayerMovement movement;
    [Tooltip("Player (KeeperAnimator): its hand sockets are where crewmates see your item.")]
    [SerializeField] private KeeperAnimator keeper;
    [Tooltip("Player/OwnerObjects/Camera/ViewModel: where YOU see your item if your first-person hands are missing.")]
    [SerializeField] private Transform viewModel;
    [Tooltip("Player (FirstPersonHands): your own view puts the item in these hands. Found by itself if left empty.")]
    [SerializeField] private FirstPersonHands hands;
    [Tooltip("Player (KeeperHold): heavy items sit on its carry point. Found by itself if left empty.")]
    [SerializeField] private KeeperHold hold;

    [Header("Dropping and throwing")]
    [Tooltip("Tap G shorter than this (s) = put it down; hold longer = throw.")]
    [SerializeField] private float tapTime = 0.25f;
    [Tooltip("Holding G this long (s) gives the strongest throw.")]
    [SerializeField] private float fullThrowTime = 1f;
    [Tooltip("Speed of the strongest throw (m/s).")]
    [SerializeField] private float maxThrowSpeed = 11f;
    [Tooltip("Heavy items are tossed this share of a normal throw.")]
    [SerializeField, Range(0f, 1f)] private float heavyThrowShare = 0.5f;
    [Tooltip("How far in front of your eyes a dropped item appears (m).")]
    [SerializeField] private float dropDistance = 0.7f;
    [Tooltip("Host check: how far away you may be from an item you pick up (m). A bit more than your reach, for lag.")]
    [SerializeField] private float pickupRange = 4f;
    [Tooltip("Host check: the bell can't be rung faster than this (s between rings).")]
    [SerializeField] private float ringCooldown = 0.35f;

    [Header("Your own view without hands (fallback)")]
    [Tooltip("Where the held item floats in your view if the first-person hands couldn't be built: right, up, forward (m).")]
    [SerializeField] private Vector3 viewOffset = new Vector3(0.28f, -0.25f, 0.55f);

    private readonly SyncList<ItemSlot> slots = new SyncList<ItemSlot>();
    private readonly SyncVar<int> selected = new SyncVar<int>(0);   // HandSlot = the spare hand (empty, or one extra item)
    private readonly SyncVar<string> carried = new SyncVar<string>("");   // a heavy item in both hands ("" = none)

    private GameObject handVisual;   // in the Keeper's hands: what crewmates see (on your own PC it only casts your shadow)
    private GameObject viewVisual;   // your own view (owner only)
    /// <summary>The copy of what you hold in your own view (owner only; null otherwise). PlayerWeapons moves its parts.</summary>
    public GameObject ViewVisual => viewVisual;
    /// <summary>The copy in the Keeper's hand that everyone sees.</summary>
    public GameObject HandVisual => handVisual;
    private string shownId = "";
    private float throwHeldSince = -1f, lastUseTime = -100f, lastRingServer = -100f;
    private AudioSource sound;
    private Camera view;
    private int dropMask;

    /// <summary>True while at least one hotbar slot is empty.</summary>
    public bool HasFreeSlot => FreeSlot() >= 0;
    /// <summary>The slot in your hand (HandSlot = the spare hand).</summary>
    public int Selected => selected.Value;
    public string SlotItem(int i) => i >= 0 && i < slots.Count ? slots[i].Id ?? "" : "";
    /// <summary>How many items are in slot i (0 = empty).</summary>
    public int SlotCountOf(int i) => i >= 0 && i < slots.Count ? CountOf(slots[i]) : 0;
    /// <summary>Everything about slot i (an empty slot if it doesn't exist yet).</summary>
    public ItemSlot Slot(int i) => i >= 0 && i < slots.Count ? slots[i] : new ItemSlot { Id = "" };
    private static int CountOf(ItemSlot slot) => string.IsNullOrEmpty(slot.Id) ? 0 : Mathf.Max(1, slot.Count);
    /// <summary>Carrying a heavy item in both hands (the hotbar is put away meanwhile).</summary>
    public bool CarryingHeavy => !string.IsNullOrEmpty(carried.Value);
    /// <summary>The item in your hands: the heavy one if carrying, else the selected slot's (null = empty). Same on every PC.</summary>
    public ItemData HeldItem => ItemData.Find(CarryingHeavy ? carried.Value : SlotItem(selected.Value));
    /// <summary>The held item is switched on (a lit lantern).</summary>
    public bool HeldOn => !CarryingHeavy && selected.Value >= 0 && selected.Value < slots.Count && slots[selected.Value].On;
    /// <summary>Owner only: 0 = not throwing (or still a tap), up to 1 = holding G for the strongest throw.</summary>
    public float ThrowCharge => throwHeldSince < 0f ? 0f
        : Mathf.Clamp01((Time.time - throwHeldSince - tapTime) / Mathf.Max(0.01f, fullThrowTime - tapTime));
    /// <summary>Seconds since this player last used their item (the bell swing plays off this, on every PC).</summary>
    public float UseAge => Time.time - lastUseTime;
    /// <summary>The held item is put away right now (same on every PC): small items while swimming or climbing; a heavy
    /// one only on the ladder — you swim holding on to it, and it's back in your arms once you're aboard.</summary>
    public bool IsPutAway
    {
        get
        {
            if (BoatHelm.IsSteering(NetworkObject)) return true;   // both hands on the wheel
            if (keeper == null) return false;
            ItemData held = HeldItem;
            return held != null && held.heavy ? keeper.OnLadder : keeper.HandsBusy;
        }
    }

    /// <summary>Why this item can't be picked up right now ("Hands full" / "Hotbar full"), or null if it can.</summary>
    public string PickupBlocked(ItemData item)
    {
        if (CarryingHeavy) return "Hands full";
        if (item != null && item.heavy) return null;   // heavy items don't need a hotbar slot
        return HasFreeSlot || StackSlot(item) >= 0 || SpareHandFree ? null : "Hotbar full";
    }

    // Nothing in the spare hand: with the hotbar full it can still take one more item (it goes straight into your hand).
    private bool SpareHandFree => slots.Count > HandSlot && string.IsNullOrEmpty(slots[HandSlot].Id);

    /// <summary>The bell's swing in the hand (degrees) this long after ringing: a quick flick that dies away.</summary>
    public static float BellSwing(float age) => age < 0f || age > 0.9f ? 0f : 40f * Mathf.Sin(age * Mathf.PI * 3f) * Mathf.Exp(-age * 5f);

    private bool shownOn;            // the held lantern was lit last frame (lighting it plays a sound)
    private float soundsFrom = 3f;   // no pickup sounds while the save fills your slots

    private void PickupSound(string before, string after, bool asServer)
    {
        if (!asServer && base.IsOwner && Time.time > soundsFrom && string.IsNullOrEmpty(before) && !string.IsNullOrEmpty(after))
            Sfx.Play2D("pickup", 0.6f);
    }

    private void Awake()
    {
        if (hands == null) hands = GetComponent<FirstPersonHands>();
        if (hold == null) hold = GetComponent<KeeperHold>();
        slots.OnChange += (_, _, _, _, _) => ShowHud();
        selected.OnChange += (_, _, _) => ShowHud();
        carried.OnChange += (_, _, _) => ShowHud();
        // Your own pickups and purchases: a little sound when something lands in your hands (not when a save loads).
        slots.OnChange += (_, _, before, after, asServer) => PickupSound(before.Id, after.Id, asServer);
        carried.OnChange += (before, after, asServer) => PickupSound(before, after, asServer);
        dropMask = ~LayerMask.GetMask("Player");   // a dropped item must not stop at your own capsule
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        while (slots.Count < AllSlots) slots.Add(new ItemSlot { Id = "" });
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!base.IsOwner) return;
        view = GetComponentInChildren<Camera>(true);   // Player/OwnerObjects/Camera
        ShowHud();
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (base.IsOwner) GameHud.SetHotbar(null, -1);
    }

    private void Update()
    {
        RefreshHeldVisual();   // every PC: show the held item in the right place (cheap when nothing changed)
        if (base.IsOwner) ReadInput();
    }

    // ============ Your keys (owner only) ============
    private void ReadInput()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (movement != null && movement.InUIMode) { throwHeldSince = -1f; return; }
        // Your view is on the radar or the map table: the scroll wheel is the radar's zoom there, and nothing else in
        // your hands should happen meanwhile.
        if (movement != null && (movement.ViewFocused || movement.IsDowned)) { throwHeldSince = -1f; return; }   // downed: hands off too

        if (!CarryingHeavy)   // the hotbar is put away while both hands are full
        {
            if (Keybinds.Pressed(Bind.Slot1)) Select(0);
            else if (Keybinds.Pressed(Bind.Slot2)) Select(1);
            else if (Keybinds.Pressed(Bind.Slot3)) Select(2);

            // The wheel only goes round the slots; from an empty hand it takes out the first (down) or last (up).
            float scroll = mouse.scroll.ReadValue().y;
            int at = selected.Value >= SlotCount ? -1 : selected.Value;   // the spare hand isn't on the wheel
            if (scroll > 0.01f) Select(at < 0 ? SlotCount - 1 : (at + SlotCount - 1) % SlotCount, toggle: false);   // wheel up = previous slot
            else if (scroll < -0.01f) Select(at < 0 ? 0 : (at + 1) % SlotCount, toggle: false);
        }

        // G: tap = put down, hold = throw (stronger the longer, up to fullThrowTime).
        if (Keybinds.Pressed(Bind.Drop)) throwHeldSince = Time.time;
        if (Keybinds.Released(Bind.Drop) && throwHeldSince >= 0f)
        {
            float held = Time.time - throwHeldSince;
            throwHeldSince = -1f;
            if (HeldItem != null && !IsPutAway)   // nothing to drop while it's put away (steering, climbing)
            {
                float strength = held < tapTime ? 0f : Mathf.Clamp01((held - tapTime) / Mathf.Max(0.01f, fullThrowTime - tapTime));
                DropServerRpc(strength, Aim(), movement != null ? movement.Velocity : Vector3.zero);
            }
        }

        // Left mouse: use it. The bell swings and rings on your PC straight away; the host tells everyone else.
        ItemData item = HeldItem;
        bool handsFree = (keeper == null || !keeper.HandsBusy) && !BoatHelm.IsSteering(NetworkObject);   // not while swimming, climbing or steering
        if (Keybinds.Pressed(Bind.Use) && item != null && item.use != ItemUse.None && !CarryingHeavy && handsFree)
        {
            if (item.use == ItemUse.Ring)
            {
                if (UseAge < ringCooldown) return;
                PlayUse(item);
            }
            UseServerRpc();
        }
    }

    private Vector3 Aim() => view != null ? view.transform.forward : transform.forward;

    // A number key on the slot already in your hand puts it away (empty hand); pressed again, it comes back out.
    private void Select(int slot, bool toggle = true)
    {
        if (toggle && slot == selected.Value) slot = HandSlot;
        if (slot != selected.Value) SelectServerRpc(slot);
    }

    /// <summary>Called by WorldItem when you press E on it.</summary>
    public void RequestPickup(WorldItem item)
    {
        if (item != null && PickupBlocked(item.Data) == null) PickupServerRpc(item.NetworkObject);
    }

    // ============ Host ============
    [ServerRpc]
    private void SelectServerRpc(int slot)
    {
        if (slot < 0) slot = HandSlot;
        if (slot > HandSlot || CarryingHeavy) return;
        // Back to the hotbar with something in the spare hand: there's no slot for it, so it's put down.
        if (selected.Value == HandSlot && slot != HandSlot && !string.IsNullOrEmpty(SlotItem(HandSlot)))
            DropHeld(false, HandSlot, 0f, transform.forward, Vector3.zero);
        selected.Value = slot;
    }

    [ServerRpc]
    private void PickupServerRpc(NetworkObject itemObject)
    {
        if (itemObject == null || !itemObject.TryGetComponent(out WorldItem item) || item.Data == null) return;
        if (Vector3.Distance(item.transform.position, transform.position) > pickupRange) return;   // too far: refuse
        if (PickupBlocked(item.Data) != null) return;                                               // hands / hotbar full
        int stack = item.Data.heavy ? -1 : StackSlot(item.Data);                                    // a pile with room first
        int slot = item.Data.heavy ? -1 : stack >= 0 ? stack : FreeSlot();
        if (!item.Data.heavy && slot < 0) slot = HandSlot;                                          // hotbar full: the spare hand
        if (slot == HandSlot) selected.Value = HandSlot;                                            // ...so it's in your hand now
        if (!item.TryTake()) return;                                                                 // someone was quicker
        string id = item.Data.Id;
        bool note = item.HasNote;
        Vector3 foundAt = item.transform.position;
        if (item.Data.heavy) carried.Value = id;
        else if (stack >= 0) slots[slot] = new ItemSlot { Id = id, On = slots[slot].On, Count = CountOf(slots[slot]) + 1 };
        else slots[slot] = WithAmmo(new ItemSlot { Id = id, On = item.Lit, Count = 1, Grade = item.Grade }, item.Data, item.Ammo, item.Loaded);   // a lit lantern stays lit
        if (!item.Data.heavy && selected.Value == HandSlot && slot != HandSlot && string.IsNullOrEmpty(SlotItem(HandSlot)))
            selected.Value = slot;   // (a spare item already in hand stays there; the new one waits in the hotbar)   // empty-handed: you just grabbed it, so it's in your hand
        base.ServerManager.Despawn(itemObject);   // gone from the world for everyone (a scene item is just switched off)
        PickedUpTargetRpc(base.Owner, id);
        if (note) ReadNote(foundAt);
    }

    // Host: a message in a bottle. It tells of the closest place the crew hasn't found (from where it washed up): the
    // reader sees the note, the place goes on the chart and its name pops up for everyone. The bottle stays a Bottle.
    private void ReadNote(Vector3 foundAt)
    {
        PointOfInterest place = PointOfInterest.NearestUnfound(foundAt);
        string name = place != null ? place.PlaceName : "";
        NoteTargetRpc(base.Owner, name);
        if (place != null && CrewChart.Instance != null) CrewChart.Instance.RevealAndShow(name);
    }

    [TargetRpc]
    private void NoteTargetRpc(NetworkConnection conn, string place) => GameHud.ShowNote(BottleNotes.For(place));

    // strength 0 = put down in front of you; 1 = the strongest throw. aim = where your camera looks.
    [ServerRpc]
    private void DropServerRpc(float strength, Vector3 aim, Vector3 ownVelocity) => DropHeld(CarryingHeavy, selected.Value, strength, aim, ownVelocity);

    // Host: put down (or throw) the heavy item, or one from this slot.
    private void DropHeld(bool heavy, int slot, float strength, Vector3 aim, Vector3 ownVelocity)
    {
        ItemData data = ItemData.Find(heavy ? carried.Value : SlotItem(slot));
        if (data == null || data.worldPrefab == null) return;
        bool on = !heavy && slots[slot].On;
        ItemSlot droppedSlot = heavy ? default : slots[slot];

        aim = aim.sqrMagnitude > 0.01f ? aim.normalized : transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
        if (flat.sqrMagnitude < 0.001f) flat = transform.forward;
        flat.Normalize();
        // Small items appear in front of your eyes; a heavy one in front of your chest, straight ahead (not in the floor).
        Vector3 from = transform.position + Vector3.up * (heavy ? 0.9f : 1.35f);
        Vector3 dir = heavy ? flat : aim;
        float reach = heavy ? dropDistance + 0.15f : dropDistance;
        // Never put it inside a wall: stop short of anything right in front of you.
        float distance = reach;
        if (Physics.Raycast(from, dir, out RaycastHit hit, reach + 0.25f, dropMask, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0.05f, hit.distance - 0.25f);
        Vector3 at = from + dir * distance;

        GameObject go = WorldItem.FromPool(data.worldPrefab, at, Quaternion.LookRotation(flat));
        base.ServerManager.Spawn(go);

        // Keep the motion you (and the boat under you) had, plus the throw.
        Vector3 motion = Vector3.ClampMagnitude(ownVelocity, 10f);
        Rigidbody boat = transform.parent != null ? transform.parent.GetComponentInParent<Rigidbody>() : null;
        if (boat != null) motion += boat.GetPointVelocity(at);
        float speed = maxThrowSpeed * strength * (heavy ? heavyThrowShare : 1f);
        Vector3 throwVelocity = strength > 0f ? (aim + Vector3.up * 0.15f).normalized * speed : Vector3.zero;
        if (go.TryGetComponent(out WorldItem dropped))
        {
            dropped.Launch(motion + throwVelocity);
            dropped.SetLit(on);
            if (data.weapon != null) dropped.SetAmmo(droppedSlot.Ammo, droppedSlot.Loaded);   // a gun keeps its shots
            if (data.graded) dropped.SetGrade(droppedSlot.Grade);                              // a part keeps its stars
        }

        if (heavy) carried.Value = "";
        else RemoveOne(slot);   // a stack drops one at a time
    }

    // ============ Host: shops and selling (Shop calls these after its own checks) ============
    /// <summary>Host: put an item straight into this player's hands or hotbar (a purchase). Joins a stack with room,
    /// else a free slot; a heavy item needs empty arms. False = no room (the shop puts it on its counter instead).</summary>
    public bool Give(ItemData item)
    {
        if (!IsServerStarted || item == null) return false;
        if (item.heavy)
        {
            if (CarryingHeavy) return false;
            carried.Value = item.Id;
            return true;
        }
        if (CarryingHeavy) return false;   // both hands full: the hotbar is put away
        int stack = StackSlot(item);
        if (stack >= 0) { slots[stack] = new ItemSlot { Id = item.Id, On = slots[stack].On, Count = CountOf(slots[stack]) + 1 }; return true; }
        int free = FreeSlot();
        if (free < 0 && SpareHandFree) free = HandSlot;   // bought with a full hotbar: into your spare hand
        if (free < 0) return false;
        if (free == HandSlot) selected.Value = HandSlot;
        slots[free] = WithAmmo(new ItemSlot { Id = item.Id, Count = 1 }, item, -1, -1);   // bought: fully loaded
        return true;
    }

    /// <summary>The grade of what's in your hands (a creature part's stars + 1; 0 = not graded).</summary>
    public int HeldGrade => CarryingHeavy ? 0 : Slot(selected.Value).Grade;

    /// <summary>Host: take ONE of what this player holds, to sell it (the shopkeeper). Null (and nothing taken) if
    /// the hands are empty or it can't be sold (worth 0: tools). grade = a part's stars + 1.</summary>
    public ItemData TakeHeldForSale(out int grade)
    {
        grade = 0;
        if (!IsServerStarted) return null;
        ItemData held = HeldItem;
        grade = HeldGrade;
        if (held == null || held.seaGlassValue <= 0) return null;
        if (CarryingHeavy) carried.Value = "";
        else RemoveOne(selected.Value);
        return held;
    }

    /// <summary>Host: use up ONE of the small item in this player's hand (a Repair Patch on a leak). False if the
    /// hands are empty or carry something heavy.</summary>
    public bool UseUpHeld()
    {
        if (!IsServerStarted || CarryingHeavy || HeldItem == null) return false;
        RemoveOne(selected.Value);
        return true;
    }

    /// <summary>Host: take the heavy thing this player is carrying, if it's this item (the Ember Heart into the
    /// lighthouse lamp). False if they carry something else or nothing.</summary>
    public bool TakeCarried(ItemData item)
    {
        if (!IsServerStarted || item == null || !CarryingHeavy || carried.Value != item.Id) return false;
        carried.Value = "";
        return true;
    }

    /// <summary>Up to max of this item from what this player carries (arms first, then the hotbar and spare hand), each
    /// one's grade added to grades (0 = not graded). take = false only counts (your PC, for the prompt's price);
    /// take = true removes them (host only: handing in a shop order). Returns how many.</summary>
    public int CollectForOrder(string id, int max, System.Collections.Generic.List<int> grades, bool take)
    {
        if (string.IsNullOrEmpty(id) || max <= 0 || (take && !IsServerStarted)) return 0;
        int n = 0;
        if (carried.Value == id)
        {
            grades?.Add(0);
            if (take) carried.Value = "";
            n++;
        }
        for (int i = 0; i < slots.Count && n < max; i++)
        {
            if (slots[i].Id != id) continue;
            int grade = slots[i].Grade;
            int here = Mathf.Min(CountOf(slots[i]), max - n);
            for (int k = 0; k < here; k++)
            {
                grades?.Add(grade);
                if (take) RemoveOne(i);
            }
            n += here;
        }
        return n;
    }

    // ============ Host: weapons (PlayerWeapons calls these) ============
    /// <summary>Host: set a gun's shots in slot i (firing, reloading, a box of rounds from the shop).</summary>
    public void SetAmmo(int i, int ammo, int loaded)
    {
        if (!IsServerStarted || i < 0 || i >= slots.Count || string.IsNullOrEmpty(slots[i].Id)) return;
        ItemSlot s = slots[i];
        s.Ammo = Mathf.Max(0, ammo);
        s.Loaded = Mathf.Clamp(loaded, 0, s.Ammo);
        slots[i] = s;
    }

    // A gun's shots in a new slot: what it had (from the world, -1 = never set = full), or full.
    private static ItemSlot WithAmmo(ItemSlot slot, ItemData item, int ammo, int loaded)
    {
        WeaponData w = item != null ? item.weapon : null;
        if (w == null || !w.UsesAmmo) return slot;
        slot.Ammo = ammo >= 0 ? Mathf.Min(ammo, w.maxAmmo) : w.FullAmmo;
        slot.Loaded = loaded >= 0 ? Mathf.Clamp(loaded, 0, Mathf.Min(slot.Ammo, w.magazineSize)) : Mathf.Min(slot.Ammo, w.magazineSize);
        return slot;
    }

    // ============ Host: the world save ============
    /// <summary>Host: this player's hotbar and arms, for the world save.</summary>
    public PlayerItemsSave SaveItems(string playerName)
    {
        var save = new PlayerItemsSave { name = playerName, selected = selected.Value, carried = carried.Value ?? "" };
        foreach (ItemSlot s in slots)
            save.slots.Add(new SlotSave { id = s.Id ?? "", on = s.On, count = CountOf(s), ammo = s.Ammo, loaded = s.Loaded, grade = s.Grade });
        return save;
    }

    /// <summary>Host: give back a saved hotbar (replaces whatever is in it). Unknown items are left out.</summary>
    public void LoadItems(PlayerItemsSave save)
    {
        if (!IsServerStarted || save == null) return;
        while (slots.Count < AllSlots) slots.Add(new ItemSlot { Id = "" });
        for (int i = 0; i < AllSlots; i++)
        {
            SlotSave s = save.slots != null && i < save.slots.Count ? save.slots[i] : null;
            ItemData item = s != null ? ItemData.Find(s.id) : null;
            slots[i] = item == null ? new ItemSlot { Id = "" }
                                    : WithAmmo(new ItemSlot { Id = item.Id, On = s.on, Count = Mathf.Clamp(s.count, 1, Mathf.Max(1, item.maxStack)),
                                                              Grade = item.graded ? s.grade : 0 }, item, s.ammo, s.loaded);
        }
        ItemData heavy = ItemData.Find(save.carried);
        carried.Value = heavy != null && heavy.heavy ? heavy.Id : "";
        selected.Value = save.selected < 0 ? HandSlot : Mathf.Min(save.selected, HandSlot);
    }

    // One fewer in a slot: the stack shrinks, or the slot empties.
    private void RemoveOne(int slot)
    {
        if (slot < 0 || slot >= slots.Count) return;
        ItemSlot s = slots[slot];
        slots[slot] = CountOf(s) > 1 ? new ItemSlot { Id = s.Id, On = s.On, Count = CountOf(s) - 1 } : new ItemSlot { Id = "" };
    }

    // A slot already holding this item with room for one more (the selected slot first), or -1.
    private int StackSlot(ItemData item)
    {
        if (item == null || item.maxStack <= 1 || slots.Count < SlotCount) return -1;
        if (selected.Value < slots.Count && slots[selected.Value].Id == item.Id && CountOf(slots[selected.Value]) < item.maxStack) return selected.Value;
        for (int i = 0; i < SlotCount; i++)
            if (slots[i].Id == item.Id && CountOf(slots[i]) < item.maxStack) return i;
        return -1;
    }

    [ServerRpc]
    private void UseServerRpc()
    {
        if (CarryingHeavy || (keeper != null && keeper.HandsBusy) || BoatHelm.IsSteering(NetworkObject)) return;
        int slot = selected.Value;
        ItemData data = ItemData.Find(SlotItem(slot));
        if (data == null) return;   // empty hand: nothing to use
        if (data.use == ItemUse.Light)
        {
            slots[slot] = new ItemSlot { Id = data.Id, On = !slots[slot].On, Count = slots[slot].Count };   // synced: everyone sees the light change
        }
        else if (data.use == ItemUse.Ring && Time.time - lastRingServer >= ringCooldown)
        {
            lastRingServer = Time.time;
            RingObserversRpc();
        }
    }

    [ObserversRpc(ExcludeOwner = true)]   // the ringer already heard it the moment they clicked
    private void RingObserversRpc()
    {
        ItemData data = HeldItem;
        if (data != null && data.use == ItemUse.Ring) PlayUse(data);
    }

    private int FreeSlot()
    {
        if (slots.Count < SlotCount) return -1;                                         // not set up by the host yet
        if (selected.Value < SlotCount && string.IsNullOrEmpty(slots[selected.Value].Id)) return selected.Value;   // the slot you're on, if it's empty
        for (int i = 0; i < SlotCount; i++) if (string.IsNullOrEmpty(slots[i].Id)) return i;
        return -1;
    }

    [TargetRpc]
    private void PickedUpTargetRpc(NetworkConnection conn, string id)
    {
        // Nothing to say: the item appears in your hotbar (Chu, 24 Nov: few words).
    }

    // ============ What everyone sees and hears ============
    // Swing (FirstPersonHands / KeeperHold read UseAge) and ring at this player's hand.
    private void PlayUse(ItemData data)
    {
        lastUseTime = Time.time;
        if (sound == null)
        {
            Transform at = keeper != null && keeper.RightHandSocket != null ? keeper.RightHandSocket : transform;
            sound = new GameObject("ItemSound").AddComponent<AudioSource>();
            sound.transform.SetParent(at, false);
            sound.playOnAwake = false;
            sound.spatialBlend = 1f;                       // 3D: louder the closer you are
            sound.rolloffMode = AudioRolloffMode.Linear;   // fades out completely at Sound Range
            sound.minDistance = 3f;
            sound.dopplerLevel = 0f;
            SoundMix.Route(sound, SoundChannel.Effects);
        }
        sound.maxDistance = Mathf.Max(sound.minDistance + 1f, data.soundRange);
        sound.pitch = Random.Range(0.97f, 1.03f);          // no two rings quite the same
        sound.PlayOneShot(data.useSound != null ? data.useSound : BellSound.Clip);
    }

    private void ShowHud()
    {
        if (!base.IsOwner) return;
        var items = new ItemData[SlotCount];
        var counts = new int[SlotCount];
        var ammo = new bool[SlotCount];
        var grades = new int[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            items[i] = ItemData.Find(SlotItem(i));
            ammo[i] = items[i] != null && items[i].weapon != null && items[i].weapon.UsesAmmo;
            counts[i] = ammo[i] ? slots[i].Ammo : SlotCountOf(i);   // a gun shows its shots instead of a stack
            grades[i] = items[i] != null && items[i].graded ? slots[i].Grade : 0;
        }
        GameHud.SetHotbar(items, CarryingHeavy ? -1 : selected.Value, locked: CarryingHeavy, counts: counts, ammo: ammo, grades: grades);
    }

    // The held item, on every PC: in your Keeper's hands (crewmates see it; on your own PC it only casts a shadow), and
    // on your own PC also in your first-person hands. Placed every frame from the ItemData, so changing an item's
    // numbers during Play shows straight away.
    private void RefreshHeldVisual()
    {
        string id = CarryingHeavy ? carried.Value : SlotItem(selected.Value);
        if (id != shownId)
        {
            if (handVisual != null) Destroy(handVisual);
            if (viewVisual != null) Destroy(viewVisual);
            handVisual = viewVisual = null;
            shownId = id;
        }
        ItemData data = ItemData.Find(id);
        if (data == null || data.heldModel == null) return;
        bool mine = base.IsOwner, on = HeldOn;
        if (on && !shownOn && data.use == ItemUse.Light) Sfx.Play("lantern_on", transform.position + Vector3.up * 1.3f, 0.6f, 14f);
        shownOn = on;
        bool busy = IsPutAway;   // swimming / on the ladder (a heavy item: only on the ladder)

        // A heavy item rests on KeeperHold's carry point between both hands; anything else hangs in the right fist.
        Transform socket = data.heavy ? (hold != null ? hold.CarryAnchor : null)
                                      : keeper != null ? keeper.RightHandSocket : null;   // made in KeeperAnimator.Start
        if (handVisual == null && socket != null)
            handVisual = MakeVisual(data, socket, mine ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On);
        if (handVisual != null)
        {
            Place(handVisual.transform, data, HoldPoint(data), data.holdRotation, 1f);
            if (handVisual.activeSelf == busy) handVisual.SetActive(!busy);
            ItemGlow.Apply(handVisual, data, on, withLight: true, withFlame: !mine);   // this real-size copy lights the world
        }

        if (!mine) return;
        Transform grip = hands != null ? (data.heavy ? hands.CarryPoint : hands.RightGrip) : null;   // null until built
        Transform parent = grip != null ? grip : viewModel;
        if (parent == null) return;
        if (viewVisual == null) viewVisual = MakeVisual(data, parent, ShadowCastingMode.Off);   // your body's shadow is enough
        if (viewVisual.transform.parent != parent) viewVisual.transform.SetParent(parent, false);
        if (grip != null)
        {
            Place(viewVisual.transform, data, HoldPoint(data), data.holdRotation, data.viewScale);
            if (viewVisual.activeSelf == busy) viewVisual.SetActive(!busy);   // e.g. your hand is on the wheel
        }
        else
        {
            Place(viewVisual.transform, data, viewOffset, Vector3.zero, data.viewScale);
            if (viewVisual.activeSelf == busy) viewVisual.SetActive(!busy);
        }
        ItemGlow.Apply(viewVisual, data, on, withLight: false, withFlame: true);
    }

    // Where the item sits in the fist: its Hold Position, moved palm-wards for a thick handle so it rests on the palm
    // (ArmRig.HandleOffset; the right palm faces the fist's -X). Heavy items sit between both palms, as set.
    private static Vector3 HoldPoint(ItemData data) =>
        data.heavy ? data.holdPosition : data.holdPosition + Vector3.left * ArmRig.HandleOffset(data.handleRadius);

    private static GameObject MakeVisual(ItemData data, Transform parent, ShadowCastingMode shadows)
    {
        GameObject visual = Instantiate(data.heldModel, parent);
        foreach (Collider c in visual.GetComponentsInChildren<Collider>(true)) Destroy(c);   // looks only
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = shadows;
        return visual;
    }

    // On top of the model's own turn and size (an imported model's root can carry them).
    private static void Place(Transform t, ItemData data, Vector3 position, Vector3 rotation, float scale)
    {
        Transform model = data.heldModel.transform;
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(rotation) * model.localRotation;
        t.localScale = model.localScale * scale;
    }
}
