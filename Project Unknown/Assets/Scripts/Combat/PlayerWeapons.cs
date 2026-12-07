// Lanternwake - PlayerWeapons
// Left mouse with a weapon in your hand:
//  · the Harpoon Gun fires its one harpoon on a rope. Hit a creature and it's hooked: hold left mouse to reel it in,
//    right mouse to let go. A miss (or letting go) reels the harpoon back by itself; past the rope's length it comes
//    back too, and a hooked creature can't swim further than the rope.
//  · other guns (pistols later) fire free shots that use ammo; R reloads early, an empty magazine reloads by itself.
//  · a melee weapon (the Repair Hammer) swings.
//  · a lit lantern: hold right mouse to raise it; after a moment it flares and stuns creatures in front of you.
// Your PC shows it at once; the host checks it, flies the shot that counts, deals the damage and keeps the harpoon's
// state (SyncVars), so everyone sees the same rope. Friendly fire is off: shots and swings pass through players.
// On the Player prefab next to PlayerInventory (Lanternwake → Combat → Create Harpoon Gun adds it).
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWeapons : NetworkBehaviour
{
    private enum Harpoon : byte { Ready, Flying, Hooked, Stuck, Returning }

    [Tooltip("Host check: the shot must start this close to your head (m). A bit more than needed, for lag.")]
    [SerializeField] private float maxOriginDistance = 3f;
    [Tooltip("How far the shot appears in front of your eyes (m), so it doesn't start inside your own view.")]
    [SerializeField] private float muzzleForward = 0.6f;
    [Tooltip("A harpoon stuck in rock or wood comes back after this long (s).")]
    [SerializeField] private float stuckSeconds = 0.6f;

    [Header("Lantern flare (hold right mouse with a lit lantern)")]
    [Tooltip("Seconds of holding it up before it flares.")]
    [SerializeField] private float flareWindUp = 0.5f;
    [Tooltip("Seconds before it can flare again.")]
    [SerializeField] private float flareCooldown = 8f;
    [Tooltip("Stuns creatures this close (m)...")]
    [SerializeField] private float flareRange = 8f;
    [Tooltip("...within this many degrees of where you look.")]
    [SerializeField] private float flareAngle = 60f;
    [Tooltip("How long they stay stunned (s).")]
    [SerializeField] private float stunSeconds = 4f;

    private PlayerInventory inventory;
    private PlayerMovement movement;
    private KeeperAnimator keeper;
    private Camera view;
    private AudioSource sound;

    private float lastFire = -100f;   // every PC: when this player last fired / swung (the hand motion plays off it)
    private WeaponData lastWeapon;
    private float nextShotLocal;      // owner
    private int localLoaded = -1, seenLoaded = -1;   // owner: shots left in the magazine, counted down before the host replies
    private float serverNextShot;     // host
    private float reloadDoneAt = -1f; // host
    private int reloadSlot = -1;

    // ---- the harpoon on its rope ----
    private readonly SyncVar<byte> harpoon = new SyncVar<byte>();
    private readonly SyncVar<NetworkObject> hookedOn = new SyncVar<NetworkObject>();
    private readonly SyncVar<Vector3> anchor = new SyncVar<Vector3>();   // hooked: point in the target's space; stuck: world point
    private bool reelHeld;                       // host: the owner is holding left mouse
    private bool reelSent;                       // owner: what we last told the host
    private WeaponData harpoonWeapon;            // the weapon the harpoon belongs to
    private Vector3 sPos, sVel;                  // host: the harpoon that counts
    private float sFlown, sUnder, stuckAt;
    private Creature hookedCreature;             // host
    private bool localFlying;                    // every PC: flying its own copy (from the shot), until the host's state arrives
    private Vector3 lPos, lVel;
    private float lFlown, lUnder, localFiredAt = -100f;
    private bool lLanded;
    private Vector3 head;                        // every PC: where the harpoon is drawn
    private bool headShown;
    private GameObject headLook;
    private LineRenderer rope;
    private static Material ropeMaterial;

    private Harpoon State => (Harpoon)harpoon.Value;
    // For the control hints (ControlHints): what the harpoon can do right now.
    public bool HarpoonReady => State == Harpoon.Ready && !localFlying;
    public bool HarpoonHooked => State == Harpoon.Hooked;
    public bool HarpoonStuck => State == Harpoon.Stuck;

    // ---- the lantern ----
    private float raise;                 // owner: 0 = lantern down, 1 = held up (right mouse)
    private float raiseHeldSince = -1f;  // owner
    private float nextFlareLocal;        // owner
    private float serverNextFlare;       // host
    private float lastFlare = -100f;     // every PC: the lift at the moment it flares

    /// <summary>How far up the lantern is lifted right now, in the view (owner) or the hand (everyone): view-space metres.</summary>
    public Vector3 LanternLift(ItemData held)
    {
        if (held == null || held.use != ItemUse.Light) return Vector3.zero;
        float pulse = Mathf.Clamp01(1f - (Time.time - lastFlare) / 0.5f);
        float up = Mathf.Max(raise, pulse);
        return new Vector3(-0.05f, 0.16f, 0.12f) * up;
    }

    /// <summary>How the held weapon moves in the hand right now (swing / recoil), on every PC.</summary>
    public Quaternion HandMotion(ItemData held) =>
        held != null && held.weapon != null && held.weapon == lastWeapon ? held.weapon.HandMotion(Time.time - lastFire) : Quaternion.identity;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        movement = GetComponent<PlayerMovement>();
        keeper = GetComponent<KeeperAnimator>();
        // Guests keep flying their own copy while the host's is in the air; once it lands (or comes back) the host's word counts.
        harpoon.OnChange += (_, next, _) => { if (next != (byte)Harpoon.Flying && next != (byte)Harpoon.Ready) localFlying = false; };
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (base.IsOwner) view = GetComponentInChildren<Camera>(true);   // Player/OwnerObjects/Camera
    }

    private void OnDestroy()
    {
        if (headLook != null) Destroy(headLook);
        if (rope != null) Destroy(rope.gameObject);
    }

    private void Update()
    {
        if (IsServerInitialized) { FinishReload(); ServerHarpoon(Time.deltaTime); }
        if (base.IsOwner) ReadInput();
        UpdateReelSound();
    }

    private void LateUpdate() => DrawHarpoon(Time.deltaTime);   // after the hands have moved

    // Weapons are put away while steering, swimming, climbing, downed, in a menu or looking at the radar / map.
    private bool HandsBlocked =>
        inventory == null || inventory.IsPutAway || inventory.CarryingHeavy ||
        (movement != null && (movement.InUIMode || movement.ViewFocused || movement.IsDowned)) ||
        (keeper != null && keeper.HandsBusy) || BoatHelm.IsSteering(NetworkObject);

    private WeaponData HeldWeapon => inventory != null && inventory.HeldItem != null ? inventory.HeldItem.weapon : null;

    // ============ Your keys (owner only) ============
    private void ReadInput()
    {
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        WeaponData w = HeldWeapon;
        bool blocked = mouse == null || kb == null || w == null || view == null || HandsBlocked;

        LanternInput(mouse);
        if (w != null && w.tethered) { HarpoonInput(w, mouse, blocked); return; }
        if (reelSent) { reelSent = false; ReelServerRpc(false); }
        if (blocked) return;

        ItemSlot slot = inventory.Slot(inventory.Selected);
        if (slot.Loaded != seenLoaded) { seenLoaded = slot.Loaded; localLoaded = slot.Loaded; }   // the host's count arrived

        if (w.UsesAmmo && Keybinds.Pressed(Bind.Reload)) ReloadServerRpc();

        bool pull = w.automatic ? Keybinds.Held(Bind.Use) : Keybinds.Pressed(Bind.Use);
        if (!pull || Time.time < nextShotLocal) return;
        if (w.UsesAmmo && localLoaded <= 0)
        {
            if (slot.Ammo > 0 && Keybinds.Pressed(Bind.Use)) ReloadServerRpc();   // empty: click = reload
            return;
        }

        nextShotLocal = Time.time + w.shotInterval;
        if (w.UsesAmmo) localLoaded--;
        Vector3 origin = view.transform.position + view.transform.forward * muzzleForward;
        Vector3 dir = view.transform.forward;
        Show(w, origin, dir, visible: true, authoritative: false);   // your own shot, straight away
        FireServerRpc(origin, dir);
    }

    // Ready: Use (left mouse) fires. Hooked: hold Use to reel, Aim (right mouse) lets go. Stuck: Use pulls it free.
    private void HarpoonInput(WeaponData w, Mouse mouse, bool blocked)
    {
        bool wantReel = !blocked && State == Harpoon.Hooked && Keybinds.Held(Bind.Use);
        if (wantReel != reelSent) { reelSent = wantReel; ReelServerRpc(wantReel); }
        if (blocked) return;

        if (State == Harpoon.Ready && !localFlying && Keybinds.Pressed(Bind.Use) && Time.time >= nextShotLocal)
        {
            nextShotLocal = Time.time + w.shotInterval;
            Vector3 origin = view.transform.position + view.transform.forward * muzzleForward;
            Vector3 dir = view.transform.forward;
            StartLocalFlight(w, origin, dir);
            FireServerRpc(origin, dir);
        }
        else if ((State == Harpoon.Hooked && Keybinds.Pressed(Bind.Aim)) ||
                 (State == Harpoon.Stuck && Keybinds.Pressed(Bind.Use)))
            LetGoServerRpc();
    }

    // A lit lantern in hand: hold right mouse to lift it; after the wind-up it flares (then needs a rest).
    private void LanternInput(Mouse mouse)
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        bool lantern = held != null && held.use == ItemUse.Light && inventory.HeldOn && mouse != null && view != null && !HandsBlocked;
        bool holding = lantern && Keybinds.Held(Bind.Aim);
        raise = Mathf.MoveTowards(raise, holding ? 1f : 0f, Time.deltaTime * 6f);
        if (!holding) { raiseHeldSince = -1f; return; }
        if (raiseHeldSince < 0f) raiseHeldSince = Time.time;
        if (Time.time - raiseHeldSince < flareWindUp || Time.time < nextFlareLocal) return;
        nextFlareLocal = Time.time + flareCooldown;
        raiseHeldSince = Time.time + flareCooldown;   // one flare per hold
        Vector3 at = view.transform.position + view.transform.forward * 0.5f + view.transform.up * 0.05f;
        ShowFlare(held, at);
        FlareServerRpc(view.transform.position, view.transform.forward);
    }

    [ServerRpc]
    private void FlareServerRpc(Vector3 eyes, Vector3 look)
    {
        ItemData held = inventory.HeldItem;
        if (held == null || held.use != ItemUse.Light || !inventory.HeldOn || HandsBlocked) return;
        if (Time.time < serverNextFlare - 0.25f) return;   // faster than the lantern allows
        if (Vector3.Distance(eyes, transform.position + Vector3.up * 1.5f) > maxOriginDistance) return;
        serverNextFlare = Time.time + flareCooldown;
        look = look.sqrMagnitude > 0.01f ? look.normalized : transform.forward;

        int stunnedCount = 0;
        foreach (Creature c in Creature.All)
        {
            if (c == null || !c.IsAlive) continue;
            Vector3 to = c.transform.position - eyes;
            if (to.magnitude > flareRange || Vector3.Angle(look, to) > flareAngle) continue;
            c.Stun(stunSeconds);
            stunnedCount++;
        }
        foreach (SnapjawBoss boss in SnapjawBoss.All)
        {
            if (boss == null) continue;
            Vector3 to = boss.transform.position - eyes;
            // He's big: measured to the edge of his shell, not his middle.
            if (to.magnitude - 2f > flareRange || Vector3.Angle(look, to) > flareAngle + 15f) continue;
            boss.Stun(stunSeconds);
            stunnedCount++;
        }
        if (stunnedCount > 0) Debug.Log($"[Weapons] Lantern flare stunned {stunnedCount} creature(s).");
        FlareObserversRpc(eyes + look * 0.5f);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void FlareObserversRpc(Vector3 at)
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        Transform hand = keeper != null ? keeper.RightHandSocket : null;
        ShowFlare(held, hand != null ? hand.position : at);
    }

    private void ShowFlare(ItemData lantern, Vector3 at)
    {
        lastFlare = Time.time;
        Sfx.Play("lantern_flare", at, 0.8f, 30f);
        LanternFlare.Play(at, lantern != null ? lantern.lightColour : new Color(1f, 0.72f, 0.4f), flareRange);
    }

    // ============ Host ============
    [ServerRpc]
    private void FireServerRpc(Vector3 origin, Vector3 dir)
    {
        WeaponData w = HeldWeapon;
        if (w == null || HandsBlocked) return;
        if (Time.time < serverNextShot - 0.1f) return;                                       // faster than the weapon allows
        if (Vector3.Distance(origin, transform.position + Vector3.up * 1.5f) > maxOriginDistance) return;
        if (dir.sqrMagnitude < 0.01f) return;
        dir.Normalize();

        if (w.tethered)
        {
            if (State != Harpoon.Ready) return;   // the harpoon is still out
            harpoonWeapon = w;
            sPos = origin; sVel = dir * w.projectileSpeed; sFlown = sUnder = 0f;
            harpoon.Value = (byte)Harpoon.Flying;
            serverNextShot = Time.time + w.shotInterval;
            lastFire = Time.time; lastWeapon = w;
            PlaySound(FireClip(w));
            ShotObserversRpc(origin, dir);
            return;
        }

        int i = inventory.Selected;
        if (w.UsesAmmo)
        {
            if (reloadDoneAt >= 0f && reloadSlot == i) return;   // still loading
            ItemSlot s = inventory.Slot(i);
            if (s.Loaded <= 0) return;
            inventory.SetAmmo(i, s.Ammo - 1, s.Loaded - 1);
            if (s.Loaded - 1 <= 0 && s.Ammo - 1 > 0) StartReload(i, w);
        }
        serverNextShot = Time.time + w.shotInterval;

        // The shot that counts. The host sees it fly, unless it's the host's own (already showing on this PC).
        Show(w, origin, dir, visible: !base.IsOwner, authoritative: true);
        ShotObserversRpc(origin, dir);
    }

    [ServerRpc]
    private void ReelServerRpc(bool on) => reelHeld = on;

    [ServerRpc]
    private void LetGoServerRpc()
    {
        if (State == Harpoon.Hooked || State == Harpoon.Stuck) StartReturn();
    }

    // The harpoon that counts: it flies, hooks a creature or sticks, and comes back.
    private void ServerHarpoon(float dt)
    {
        if (State == Harpoon.Ready) return;
        WeaponData w = harpoonWeapon;
        // Put away, swapped or dropped: the harpoon is wound straight back in.
        if (w == null || HeldWeapon != w || HandsBlocked) { Unhook(); harpoon.Value = (byte)Harpoon.Ready; return; }
        Vector3 me = ServerMuzzle();

        switch (State)
        {
            case Harpoon.Flying:
                if (HarpoonFlight.Step(w, ref sPos, ref sVel, ref sFlown, ref sUnder, dt, out RaycastHit hit, out bool ended))
                    Land(w, hit);
                else if (ended || Vector3.Distance(sPos, me) > w.ropeLength) StartReturn();
                break;

            case Harpoon.Hooked:
                if (hookedCreature == null || !hookedCreature.IsAlive) { StartReturn(); break; }
                sPos = hookedCreature.transform.TransformPoint(anchor.Value);
                float distance = Vector3.Distance(sPos, me);
                if (reelHeld) hookedCreature.Pull(me, w.reelSpeed, dt);
                if (distance > w.ropeLength) hookedCreature.Pull(me, (distance - w.ropeLength) / Mathf.Max(dt, 0.001f), dt);   // the rope holds
                break;

            case Harpoon.Stuck:
                if (Time.time - stuckAt > stuckSeconds) StartReturn();
                break;

            case Harpoon.Returning:
                sPos = Vector3.MoveTowards(sPos, me, w.returnSpeed * dt);
                if (Vector3.Distance(sPos, me) < 0.6f) harpoon.Value = (byte)Harpoon.Ready;
                break;
        }
    }

    private void Land(WeaponData w, RaycastHit hit)
    {
        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        target?.TakeHit(new HitInfo { damage = w.damage, kind = w.killType, point = hit.point, direction = sVel.normalized, attacker = NetworkObject });
        SoundMix.PlayAt(w.hitSound, hit.point);
        Creature creature = hit.collider.GetComponentInParent<Creature>();
        Debug.Log($"[Weapons] Harpoon hit {hit.collider.name}{(creature != null && creature.IsAlive ? " (hooked)" : "")}.");
        if (creature != null && creature.IsAlive)
        {
            hookedCreature = creature;
            creature.SetHooked(true);
            hookedOn.Value = creature.NetworkObject;
            anchor.Value = creature.transform.InverseTransformPoint(hit.point);
            harpoon.Value = (byte)Harpoon.Hooked;
        }
        else
        {
            anchor.Value = hit.point;
            stuckAt = Time.time;
            harpoon.Value = (byte)Harpoon.Stuck;
        }
    }

    private void StartReturn()
    {
        Unhook();
        harpoon.Value = (byte)Harpoon.Returning;
    }

    private void Unhook()
    {
        if (hookedCreature != null) hookedCreature.SetHooked(false);
        hookedCreature = null;
        hookedOn.Value = null;
        reelHeld = false;
    }

    private Vector3 ServerMuzzle() => transform.position + Vector3.up * 1.4f + transform.forward * 0.4f;

    [ServerRpc]
    private void ReloadServerRpc()
    {
        WeaponData w = HeldWeapon;
        if (w == null || !w.UsesAmmo || reloadDoneAt >= 0f) return;
        ItemSlot s = inventory.Slot(inventory.Selected);
        if (s.Loaded < Mathf.Min(w.magazineSize, s.Ammo)) StartReload(inventory.Selected, w);
    }

    private void StartReload(int slot, WeaponData w)
    {
        reloadSlot = slot;
        reloadDoneAt = Time.time + w.reloadSeconds;
    }

    private void FinishReload()
    {
        if (reloadDoneAt < 0f || Time.time < reloadDoneAt) return;
        reloadDoneAt = -1f;
        ItemSlot s = inventory.Slot(reloadSlot);
        ItemData item = ItemData.Find(s.Id);
        if (item == null || item.weapon == null || !item.weapon.UsesAmmo) return;   // swapped out meanwhile
        inventory.SetAmmo(reloadSlot, s.Ammo, Mathf.Min(item.weapon.magazineSize, s.Ammo));
    }

    /// <summary>Owner: refill every gun you carry at the Supply Chest (SupplyChest calls this).</summary>
    public void RequestRefill() => RefillServerRpc();

    [ServerRpc]
    private void RefillServerRpc()
    {
        if (!SupplyChest.IsNear(transform.position)) return;
        for (int i = 0; i < PlayerInventory.AllSlots; i++)   // the spare hand's gun too
        {
            ItemData item = ItemData.Find(inventory.Slot(i).Id);
            if (item != null && item.weapon != null && item.weapon.UsesAmmo)
                inventory.SetAmmo(i, item.weapon.FullAmmo, item.weapon.FullLoad);
        }
    }

    /// <summary>True if some gun you carry isn't full (the Supply Chest only offers a refill then).</summary>
    public bool NeedsAmmo()
    {
        if (inventory == null) return false;
        for (int i = 0; i < PlayerInventory.AllSlots; i++)
        {
            ItemSlot s = inventory.Slot(i);
            ItemData item = ItemData.Find(s.Id);
            if (item != null && item.weapon != null && item.weapon.UsesAmmo && s.Ammo < item.weapon.maxAmmo) return true;
        }
        return false;
    }

    // ============ Everyone ============
    [ObserversRpc(ExcludeOwner = true)]
    private void ShotObserversRpc(Vector3 origin, Vector3 dir)
    {
        if (IsServerInitialized) return;   // the host already flies the real one
        WeaponData w = HeldWeapon;
        if (w == null) return;
        if (w.tethered) StartLocalFlight(w, origin, dir);
        else Show(w, origin, dir, visible: true, authoritative: false);
    }

    private void Show(WeaponData w, Vector3 origin, Vector3 dir, bool visible, bool authoritative)
    {
        lastFire = Time.time;
        lastWeapon = w;
        if (visible) PlaySound(FireClip(w));
        if (w.IsGun) HarpoonFlight.Launch(w, origin, dir, authoritative, visible, NetworkObject);
        else if (authoritative) Swing(w, origin - dir * muzzleForward, dir);
    }

    // This PC's own copy of the harpoon's flight, shown until the host says where it landed.
    private void StartLocalFlight(WeaponData w, Vector3 origin, Vector3 dir)
    {
        harpoonWeapon = w;
        lastFire = localFiredAt = Time.time;
        lastWeapon = w;
        localFlying = true;
        lPos = origin; lVel = dir.normalized * w.projectileSpeed; lFlown = lUnder = 0f;
        lLanded = false;
        if (!IsServerInitialized) PlaySound(FireClip(w));
    }

    // Where the harpoon is drawn on this PC, and the rope from the gun to it.
    private void DrawHarpoon(float dt)
    {
        WeaponData w = harpoonWeapon != null ? harpoonWeapon : HeldWeapon;
        Harpoon state = State;
        bool show = true;

        if (state == Harpoon.Ready && localFlying)
        {
            StepLocal(w, dt);                                          // fired, the host hasn't answered yet
            if (Time.time - localFiredAt > 3f) localFlying = false;   // the host never took the shot
        }
        else if (state == Harpoon.Flying)
        {
            if (IsServerInitialized) head = sPos;                     // the host draws the one that counts
            else if (localFlying) StepLocal(w, dt);
            else head = Muzzle();                                     // a guest who missed the shot itself
        }
        else if (state == Harpoon.Hooked)
        {
            NetworkObject on = hookedOn.Value;
            if (on != null) head = on.transform.TransformPoint(anchor.Value);
            else show = false;
        }
        else if (state == Harpoon.Stuck) head = anchor.Value;
        else if (state == Harpoon.Returning) head = Vector3.MoveTowards(head, Muzzle(), (w != null ? w.returnSpeed : 35f) * dt);
        else { show = false; localFlying = false; }

        show &= w != null;
        if (!show) { SetHarpoonVisible(false); return; }
        SetHarpoonVisible(true, w);
        Vector3 from = Muzzle();
        Vector3 along = head - from;
        if (along.sqrMagnitude > 0.0004f) headLook.transform.rotation = Quaternion.LookRotation(state == Harpoon.Returning ? -along : along);
        headLook.transform.position = head;
        rope.SetPosition(0, from);
        rope.SetPosition(1, head);
    }

    // This PC's copy flies on; once it lands or is spent it waits there for the host's word.
    private void StepLocal(WeaponData w, float dt)
    {
        if (w != null && !lLanded && HarpoonFlight.Step(w, ref lPos, ref lVel, ref lFlown, ref lUnder, dt, out _, out bool spent) | spent)
            lLanded = true;
        head = lPos;
    }

    // Where the rope leaves the gun: in front of your view for you, at the gun hand for everyone else.
    private Vector3 Muzzle()
    {
        if (base.IsOwner && view != null)
            return view.transform.position + view.transform.forward * 0.5f - view.transform.up * 0.12f + view.transform.right * 0.15f;
        Transform hand = keeper != null ? keeper.RightHandSocket : null;
        return hand != null ? hand.position + transform.forward * 0.45f : ServerMuzzle();
    }

    private void SetHarpoonVisible(bool on, WeaponData w = null)
    {
        if (on && headLook == null && w != null)
        {
            headLook = new GameObject("Harpoon");
            HarpoonFlight.MakeLook(w, headLook.transform);
            if (ropeMaterial == null)
            {
                ropeMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ropeMaterial.SetColor("_BaseColor", new Color(0.55f, 0.45f, 0.3f));
            }
            rope = new GameObject("HarpoonRope").AddComponent<LineRenderer>();
            rope.sharedMaterial = ropeMaterial;
            rope.positionCount = 2;
            rope.startWidth = rope.endWidth = 0.015f;
            rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (headLook == null || headShown == on) return;
        headShown = on;
        headLook.SetActive(on);
        rope.gameObject.SetActive(on);
    }

    // Host: the first thing a swing reaches that can take a hit (players and our own boat don't count).
    private void Swing(WeaponData w, Vector3 eyes, Vector3 dir)
    {
        RaycastHit[] hits = Physics.SphereCastAll(eyes, w.meleeRadius, dir, w.meleeRange, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        IDamageable target = null;
        RaycastHit chosen = default;
        foreach (RaycastHit h in hits)
        {
            IDamageable d = h.collider.GetComponentInParent<IDamageable>();
            if (d == null || h.distance >= best) continue;
            best = h.distance;
            target = d;
            chosen = h;
        }
        if (target == null) return;
        Vector3 point = chosen.point == Vector3.zero ? eyes + dir * chosen.distance : chosen.point;
        target.TakeHit(new HitInfo { damage = w.damage, kind = w.killType, point = point, direction = dir, attacker = NetworkObject });
        if (w.hitSound != null) SoundMix.PlayAt(w.hitSound, point);
        else Sfx.Play("hammer_hit", point, 0.8f, 25f);
        Debug.Log($"[Weapons] {w.name} hit {chosen.collider.name} (damaged).");
    }

    // The weapon's own sound if it has one, else the shared one by name (Assets/Resources/Audio/Effects).
    private static AudioClip FireClip(WeaponData w) =>
        w.fireSound != null ? w.fireSound : w.tethered || w.UsesAmmo ? Sfx.Clip("harpoon_fire") : null;

    // The rope winding in: while the harpoon comes back by itself (everyone), or while you hold to reel (you).
    private AudioSource reelSound;
    private void UpdateReelSound()
    {
        bool reeling = State == Harpoon.Returning || (base.IsOwner && reelSent);
        if (reelSound == null) { if (!reeling || !Sfx.Has("harpoon_reel")) return; reelSound = Sfx.Loop("harpoon_reel", transform, 20f); }
        if (reelSound != null) reelSound.volume = Mathf.MoveTowards(reelSound.volume, reeling ? 0.5f : 0f, Time.deltaTime * 4f);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        if (sound == null)
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 1f;
            sound.minDistance = 3f;
            sound.maxDistance = 60f;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.dopplerLevel = 0f;
            SoundMix.Route(sound, SoundChannel.Effects);
        }
        sound.pitch = Random.Range(0.96f, 1.04f);
        sound.PlayOneShot(clip);
    }
}
