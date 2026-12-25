// Lanternwake - PlayerWeapons
// Left mouse with a weapon in your hand:
//  · the Harpoon Gun fires its one harpoon on a rope. Hit a creature and it's hooked: hold left mouse to reel it in,
//    right mouse to let go. A miss (or letting go) reels the harpoon back by itself; past the rope's length it comes
//    back too, and a hooked creature can't swim further than the rope.
//  · other guns (pistols later) fire free shots that use ammo; R reloads early, an empty magazine reloads by itself.
//    A shotgun fires a spread of pellets and reloads shell by shell (CoachGun shows it): it breaks open, each shell
//    goes in by hand, it snaps shut; click while it's loading to stop after the shell in hand.
//  · a melee weapon (the Repair Hammer) swings. A blade (knife, cutlass) chains a combo: swipe left, swipe right, stab;
//    the hand sweeps out along each arc and the arm follows it, in your view and on your Keeper for everyone else.
//  · a cutlass: hold right mouse to guard. A creature's hit just after you raise it is parried (no damage, the
//    creature stunned, your next swing a riposte); later it's blocked (half damage). Old Snapjaw is only blocked/parried,
//    never stunned by it (his shell opening stays the flare's job).
//  · an axe: hold left mouse to raise it (the longer, up to its charge time, the harder), let go to chop; a full-power
//    chop shoves the creature back.
//  · a lit lantern: hold right mouse to raise it; after a moment it flares and stuns creatures in front of you.
// Your PC shows it at once; the host checks it, flies the shot that counts, deals the damage and keeps the harpoon's
// state (SyncVars), so everyone sees the same rope. Friendly fire is off: shots and swings pass through players.
// On the Player prefab next to PlayerInventory (Lanternwake → Combat → Create Harpoon Gun adds it).
using System.Collections.Generic;
using FishNet.Connection;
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
    private int comboStep;            // every PC: which swing of a blade's combo that was (0 = first swipe)
    private int serverComboStep;      // host: the same, as the host counts it
    private Vector3 swingReach;       // every PC: how far that swing bends toward a creature (view metres, looks only)
    private float nextShotLocal;      // owner
    private int localLoaded = -1, seenLoaded = -1;   // owner: shots left in the magazine, counted down before the host replies
    private int seenSlot = -1;                        // owner: the slot those counts are for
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
    private HarpoonLooks.Rope rope;
    private float ropeSag;                       // every PC: how much it hangs, as a share of its length
    private Vector3 flightShift;                 // every PC: shots start at your eyes, so it's drawn leaving the barrel instead at first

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
    public Quaternion HandMotion(ItemData held)
    {
        Quaternion swing = held != null && held.weapon != null && held.weapon == lastWeapon ? held.weapon.HandMotion(Time.time - lastFire, comboStep) : Quaternion.identity;
        BladeExtras(held, out _, out Quaternion turn);
        return swing * turn;
    }

    /// <summary>Where a blade's swing has moved the hand to right now (view metres), on every PC; zero otherwise.</summary>
    public Vector3 HandOffset(ItemData held)
    {
        Vector3 swing = held != null && held.weapon != null && held.weapon == lastWeapon ? held.weapon.HandOffset(Time.time - lastFire, comboStep, swingReach) : Vector3.zero;
        BladeExtras(held, out Vector3 extra, out _);
        return swing + extra;
    }

    // ---- the cutlass: guard, parry and its twirl when drawn ----
    // ---- the axe: raised, then the chop ----
    private readonly SyncVar<bool> raising = new SyncVar<bool>();   // host says: the axe is up (everyone shows it rising)
    private bool localRaising;              // owner: holding it up right now
    private float localRaiseStart;          // owner
    private float raiseSeenAt = -100f;      // everyone else: when we heard it went up
    private float serverRaiseStart;         // host: when it went up (caps how charged a chop can be)
    private float chopAt = -100f, chopCharge;   // every PC: the last chop, and how hard
    private Creature shoved;                // host: a creature being shoved back by a full chop
    private Vector3 shoveDir;
    private float shoveUntil, shoveSpeed;

    private readonly SyncVar<bool> guard = new SyncVar<bool>();   // host says: guarding (everyone shows the pose)
    private bool localGuard;                // owner: guarding right now (shown at once, before the host hears)
    private float serverGuardSince;         // host: when the guard went up (a hit soon after is a perfect parry)
    private float riposteUntil = -1f;       // host: a swing before this hits harder
    private float guardBlend;               // every PC: 0 = blade in the normal hold, 1 = up across you
    private float parriedAt = -100f;        // every PC: the blade knocked back by a parry / block
    private bool parryWasPerfect;
    private ItemData drawnItem;             // every PC: what's in hand, to spot a cutlass being drawn
    private float drawnAt = -100f;
    private bool Guarding => base.IsOwner ? localGuard : guard.Value;

    // Guard: the blade raised and held across you, edge out. Parry: knocked up and back for a moment. Draw: a full
    // twirl round the wrist. In the same view metres / hand frame as a swing, so your view and your Keeper match.
    private void BladeExtras(ItemData held, out Vector3 offset, out Quaternion turn)
    {
        offset = Vector3.zero;
        turn = Quaternion.identity;
        WeaponData w = held != null ? held.weapon : null;
        if (w == null) return;
        if (w.IsGun)
        {
            // Aiming: the gun comes up to the middle of your view, its sights on what you're looking at.
            if (w.aimDownSights && aimBlend > 0f)
            {
                float k = aimBlend * aimBlend * (3f - 2f * aimBlend);
                offset += (w.aimHandPosition - held.handPosition) * k;
                turn *= Quaternion.Euler(-w.aimPitch * k, 0f, 0f);
            }
            ShowPose(w, lastFire < drawnAt, ref offset, ref turn);   // pulled out, and the inspect
            if (w.tethered && !harpoonOut) offset += HarpoonLooks.HomePush(Time.time - homeAt);
            // The Revolver being loaded: brought up and turned so you look into its open cylinder.
            if (w.reloadPerShell && w.shellLoad == ShellLoad.TopBreak)
            {
                RevolverLooks.ReloadTilt(ShownStep(w, out float ra), ra, w, out Vector3 ro, out Quaternion rt);
                offset += ro;
                turn *= rt;
            }
            // A lever rifle being loaded: rolled over to show its gate.
            if (w.reloadPerShell && w.shellLoad == ShellLoad.LoadingGate)
            {
                LeverRifle.ReloadTilt(ShownStep(w, out float age), age, w, out Vector3 o, out Quaternion t);
                offset += o;
                turn *= t;
            }
            return;
        }
        if (w.IsCharged)
        {
            bool up = base.IsOwner ? localRaising : raising.Value;
            Quaternion rest = Quaternion.Euler(held.handRotation);   // the poses are whole turns; the hands add this on top
            Quaternion whole;
            if (up) w.RaisePose(Mathf.Clamp01((Time.time - (base.IsOwner ? localRaiseStart : raiseSeenAt)) / w.chargeSeconds), rest, out offset, out whole);
            else w.ChopPose(Time.time - chopAt, chopCharge, rest, out offset, out whole);
            // Pulled out, and the inspect: turned about your view's own axes, as it's held leaning over.
            Quaternion shown = Quaternion.identity;
            ShowPose(w, !up && chopAt < drawnAt, ref offset, ref shown);
            turn = Quaternion.Inverse(rest) * shown * whole;
            return;
        }
        // A blade sits turned a little in the hand, so you see its flat. That fades out for a swing, a guard and the inspect.
        WeaponShow blade = WeaponShow.For(w);
        if (blade != null)
        {
            float age = lastWeapon == w ? Time.time - lastFire : 99f, swing = w.SwingSeconds(comboStep);
            float share = age < swing ? Mathf.Max(1f - age / 0.12f, 1f - (swing - age) / 0.15f, 0f) : 1f;
            share *= 1f - guardBlend;
            if (inspectBlend > 0f) share *= 1f - blade.Taken(inspectAge) * inspectBlend;
            turn = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(blade.rest), share * share * (3f - 2f * share));
        }
        if (w.canParry)
        {
            float k = guardBlend * guardBlend * (3f - 2f * guardBlend);
            // A natural parry: the hand up in front of your chest, the blade upright and leaning across, the elbow out
            // to the right (GuardElbow) so the arm comes in from the side.
            offset += w.guardHandMove * k;
            turn *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(w.guardBladeAngle), k);
            float r = 1f - (Time.time - parriedAt) / 0.3f;
            if (r > 0f && r <= 1f)
            {
                float hit = r * r * (parryWasPerfect ? 1f : 0.6f);
                offset += new Vector3(0.04f, 0.06f, -0.1f) * hit;
                turn *= Quaternion.Euler(-30f * hit, 0f, 10f * hit);
            }
        }
        if (w.drawFlourish)
        {
            float a = (Time.time - drawnAt) / 0.55f;
            if (a >= 0f && a < 1f)
            {
                float e = a * a * (3f - 2f * a);
                turn *= Quaternion.Euler(0f, 0f, 360f * e);   // round the wrist, so the blade stays out of your face
                offset += new Vector3(0f, 0.05f, 0.05f) * Mathf.Sin(a * Mathf.PI);
            }
        }
        ShowPose(w, lastFire < drawnAt && !Guarding, ref offset, ref turn);
    }

    // Being pulled out (drawing: nothing has cut that short), and the inspect, added to the hand's pose.
    private void ShowPose(WeaponData w, bool drawing, ref Vector3 offset, ref Quaternion turn)
    {
        WeaponShow show = WeaponShow.For(w);
        if (show == null) return;
        if (drawing && Time.time - drawnAt < WeaponShow.DrawSeconds)
        {
            show.Draw(Time.time - drawnAt, out Vector3 dm, out Vector3 dt);
            offset += dm;
            turn *= Quaternion.Euler(dt);
        }
        if (inspectBlend <= 0f) return;
        show.Inspect(inspectAge, out Vector3 im, out Vector3 it);
        offset += im * inspectBlend;
        turn *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(it), inspectBlend);
    }

    /// <summary>How closed the right hand's fingers are round it (1 = tight): open while a knife is in the air.</summary>
    public float GripClosed(ItemData held)
    {
        WeaponShow show = held != null && inspectBlend > 0f ? WeaponShow.For(held.weapon) : null;
        if (show == null) return 1f;
        show.InHand(inspectAge, out _, out _, out _, out float closed);
        return Mathf.Lerp(1f, closed, inspectBlend);
    }

    // Every PC: a blade tossed, or an axe rolled in the palms, moves by itself on both held copies. (PlayerInventory has
    // just put them back in the fist this frame.)
    private void PoseInHand()
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        WeaponData w = held != null ? held.weapon : null;
        WeaponShow show = w != null && (inspectBlend > 0f || w.IsCharged) ? WeaponShow.For(w) : null;
        if (show == null) return;
        Quaternion q = Quaternion.identity;
        Vector3 about = Vector3.zero;
        float lift = 0f;
        if (inspectBlend > 0f)
        {
            show.InHand(inspectAge, out q, out about, out lift, out _);
            q = Quaternion.Slerp(Quaternion.identity, q, inspectBlend);
        }
        if (w.IsCharged)   // at rest its cheek is turned to you; edge forward again as it goes up
        {
            bool up = base.IsOwner ? localRaising : raising.Value;
            float age = Time.time - chopAt;
            float share = up ? 1f - (Time.time - (base.IsOwner ? localRaiseStart : raiseSeenAt)) / 0.2f
                        : age < w.chopSeconds ? 1f - (w.chopSeconds - age) / 0.15f : 1f;
            share = Mathf.Clamp01(share);
            if (!up && age < w.chopSeconds && chopCharge < 0.35f) share = Mathf.Max(share, Mathf.Clamp01(1f - age / 0.1f));   // a quick tap: not all the way round yet
            q = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(show.rest), share * share * (3f - 2f * share)) * q;
        }
        Quaternion hold = Quaternion.Euler(held.holdRotation);
        Vector3 thrown = Quaternion.Inverse(Quaternion.Euler(held.handRotation) * HandMotion(held)) * Vector3.up * (lift * inspectBlend);
        Turn(inventory.ViewVisual, held.viewScale);
        Turn(inventory.HandVisual, 1f);

        void Turn(GameObject copy, float scale)
        {
            if (copy == null) return;
            Transform t = copy.transform;
            t.localPosition += thrown + hold * (about - q * about) * scale;
            t.localRotation = hold * q * Quaternion.Inverse(hold) * t.localRotation;
        }
    }

    /// <summary>Which way the right elbow points right now (the hands' own frame), given its normal way: swung out to the
    /// side while guarding with a cutlass.</summary>
    public Vector3 GuardElbow(ItemData held, Vector3 normal)
    {
        WeaponData w = held != null ? held.weapon : null;
        if (w != null && w.CanInspect && inspectBlend > 0f)
        {
            // Turning the gun over: the elbow swings the other way to the muzzle, so the wrist isn't doing it all.
            WeaponShow.For(w).Inspect(inspectAge, out _, out Vector3 t);
            normal += Vector3.left * (t.y / 75f * 0.8f * inspectBlend);
        }
        if (w == null || !w.canParry || guardBlend <= 0f) return normal;
        return Vector3.Lerp(normal, w.guardElbow, guardBlend * guardBlend * (3f - 2f * guardBlend));
    }

    // Every PC: ease the guard pose in and out, and spot a cutlass being taken out.
    private void UpdateBladeLooks()
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        if (held != drawnItem)
        {
            drawnItem = held;
            if (held != null && held.weapon != null && (held.weapon.drawFlourish || held.weapon.CanInspect)) drawnAt = Time.time;
            harpoonOut = false;   // put away while it was out: it's simply loaded, no knock
            hammerShown = barrelHammers[0] = barrelHammers[1] = 0f;   // the thumb cocks it as it comes out
        }
        UpdateInspect(held);
        bool up = Guarding && held != null && held.weapon != null && held.weapon.canParry;
        guardBlend = Mathf.MoveTowards(guardBlend, up ? 1f : 0f, Time.deltaTime / 0.12f);
    }

    // ---- the inspect (F): press to show the gun off once; hold to keep turning it over until you let go ----
    private bool inspecting, inspectHeld;   // every PC
    private float inspectAge, inspectStart = -100f, inspectBlend;
    private int inspectWay = 1;             // held: which way through the turn it's going
    private ItemData inspected;

    private void InspectInput(WeaponData w)
    {
        if (!w.CanInspect) return;
        // Wanting to shoot (even an empty gun) or aim comes first: the inspect ends there and then.
        bool shoot = Keybinds.Pressed(Bind.Use), aim = localAim || Keybinds.Pressed(Bind.Aim);
        if (inspecting && (shoot || aim)) { SetInspect(false, false); InspectServerRpc(false, false); }
        if (shoot && w.IsGun) inspectBlend = 0f;   // the gun's straight before the shot leaves it
        if (shoot || aim) return;
        if (!inspecting && Keybinds.Pressed(Bind.Inspect) && Time.time - Mathf.Max(lastFire, chopAt) > Mathf.Max(w.SwingSeconds(comboStep), w.IsCharged ? w.chopSeconds : 0f)) { SetInspect(true, true); InspectServerRpc(true, true); }
        else if (inspecting && inspectHeld && !Keybinds.Held(Bind.Inspect)) { SetInspect(true, false); InspectServerRpc(true, false); }
    }

    // It's only looks, so the host just passes it on.
    [ServerRpc]
    private void InspectServerRpc(bool on, bool holding) => InspectObserversRpc(on, holding);
    [ObserversRpc(ExcludeOwner = true)]
    private void InspectObserversRpc(bool on, bool holding) => SetInspect(on, holding);

    private void SetInspect(bool on, bool holding)
    {
        if (on && !inspecting && holding)
        {
            inspectAge = 0f; inspectWay = 1; inspectStart = Time.time;
            inspected = inventory != null ? inventory.HeldItem : null;
            inspecting = true;
        }
        if (!on) inspecting = false;
        inspectHeld = on && holding;
        if (!inspectHeld) inspectWay = 1;   // let go: on to the end from here
    }

    // Every PC: move it along. A shot, aiming, a reload or swapping item ends it at once (each PC sees those for itself).
    private void UpdateInspect(ItemData held)
    {
        if (inspecting)
        {
            WeaponData w = held != null ? held.weapon : null;
            bool stop = w == null || !w.CanInspect || held != inspected || lastFire >= inspectStart || chopAt >= inspectStart ||
                        (w.reloadPerShell && ShownStep(w, out _) != CoachGun.Step.None) ||
                        (w.canParry && Guarding) || (w.IsCharged && (base.IsOwner ? localRaising : raising.Value));
            if (!stop && base.IsOwner && HandsBlocked) { stop = true; InspectServerRpc(false, false); }   // only you know you're in a menu
            if (!stop && !base.IsOwner && aiming.Value) stop = true;   // yours ends in InspectInput
            if (stop) { inspecting = false; inspectHeld = false; }
        }
        if (inspecting)
        {
            WeaponShow show = WeaponShow.For(held.weapon);
            float was = inspectAge, shut = show.shutAt + WeaponShow.ShutSeconds;
            inspectAge += Time.deltaTime * inspectWay;
            if (inspectHeld && inspectAge >= show.holdTo) { inspectAge = show.holdTo; inspectWay = -1; }
            else if (inspectHeld && inspectWay < 0 && inspectAge <= show.holdFrom) { inspectAge = show.holdFrom; inspectWay = 1; }
            if (was < show.breakAt && inspectAge >= show.breakAt) PlaySound(WeaponSounds.Click(0));
            if (was < shut && inspectAge >= shut) PlaySound(WeaponSounds.Click(2));
            foreach (float at in show.swishes) if (was < at && inspectAge >= at) PlaySound(WeaponSounds.Swish);
            if (inspectAge >= show.Seconds) inspecting = false;
        }
        // Cut short, it eases back in a blink; otherwise it's simply all there.
        inspectBlend = inspecting ? 1f : Mathf.MoveTowards(inspectBlend, 0f, Time.deltaTime / 0.1f);
        // A shot: straight at once. (A swing's wind-up has time to ease out of it.)
        if (held != inspected || (lastFire >= inspectStart && held != null && held.weapon != null && held.weapon.IsGun)) inspectBlend = 0f;
    }

    // Owner: hold right mouse with a cutlass to guard (no swinging while you do, and you walk at half speed).
    private void GuardInput(WeaponData w, bool blocked)
    {
        bool want = !blocked && w.canParry && Keybinds.Held(Bind.Aim);
        if (want != localGuard)
        {
            localGuard = want;
            GuardServerRpc(want);
        }
        if (movement != null) movement.GuardSlow = localGuard ? 0.5f : 1f;
    }

    // ---- aiming down the sights (a rifle: hold right mouse) ----
    private readonly SyncVar<bool> aiming = new SyncVar<bool>();   // host says: aiming (everyone sees the gun raised)
    private bool localAim;          // owner
    private float aimBlend;         // every PC: 0 = held normally, 1 = sights on the middle of the view
    private float aimZoom = 1f;     // owner: the zoom of the gun last aimed (kept so the view eases back if it's put away)
    private bool zoomed;            // owner: the view's field of view is ours right now

    /// <summary>0 = held normally, 1 = aiming down the sights (FirstPersonHands calms the sway with it).</summary>
    public float AimBlend => aimBlend;

    // Owner: hold right mouse with a rifle to aim (not while it's being loaded). Slower walk; the view zooms in.
    private void AimInput(WeaponData w, bool blocked)
    {
        bool want = !blocked && w.aimDownSights && Keybinds.Held(Bind.Aim) && !BreakOpenBusy(w);
        if (want != localAim)
        {
            localAim = want;
            AimServerRpc(want);
        }
        if (localAim && movement != null) movement.GuardSlow = Mathf.Min(movement.GuardSlow, w.aimWalk);
    }

    [ServerRpc]
    private void AimServerRpc(bool on)
    {
        WeaponData w = HeldWeapon;
        aiming.Value = on && w != null && w.aimDownSights && !HandsBlocked;
    }

    // Every PC: ease the aim pose; owner: zoom the view with it (from the Field Of View setting, and back to it).
    private void UpdateAim()
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        WeaponData w = held != null ? held.weapon : null;
        bool up = (base.IsOwner ? localAim : aiming.Value) && w != null && w.aimDownSights;
        aimBlend = Mathf.MoveTowards(aimBlend, up ? 1f : 0f, Time.deltaTime / 0.15f);
        if (IsServerInitialized && aiming.Value && (w == null || !w.aimDownSights || HandsBlocked)) aiming.Value = false;
        if (!base.IsOwner || view == null) return;
        if (!up && localAim) { localAim = false; AimServerRpc(false); }
        if (w != null && w.aimDownSights) aimZoom = w.aimZoom;
        if (aimBlend <= 0f)
        {
            // Not aiming: the view is the Field Of View setting's again (set once, then left alone).
            if (zoomed) { zoomed = false; view.fieldOfView = GameSettings.FieldOfView; }
            return;
        }
        zoomed = true;
        view.fieldOfView = GameSettings.FieldOfView / Mathf.Lerp(1f, aimZoom, aimBlend * aimBlend * (3f - 2f * aimBlend));
    }

    [ServerRpc]
    private void GuardServerRpc(bool on)
    {
        WeaponData w = HeldWeapon;
        if (on && (w == null || !w.canParry || HandsBlocked)) on = false;
        if (on && !guard.Value) serverGuardSince = Time.time;
        guard.Value = on;
    }

    /// <summary>Host (PlayerHealth): what's left of a hit from this creature after your guard. Raised just before it
    /// landed: a perfect parry (nothing; a creature is stunned; your next swing is a riposte). Raised earlier: a block
    /// (blockShare of it). Not guarding, or hit from behind: all of it.</summary>
    public float ServerGuard(Component from, float amount)
    {
        WeaponData w = HeldWeapon;
        if (!guard.Value || w == null || !w.canParry || HandsBlocked || from == null) return amount;
        Vector3 to = from.transform.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > 80f) return amount;   // the guard only covers your front
        Vector3 at = transform.position + Vector3.up * 1.2f + (to.sqrMagnitude > 0.01f ? to.normalized : transform.forward) * 0.6f;

        bool perfect = Time.time - serverGuardSince <= w.parryWindow + 0.1f;   // a little extra for lag
        ParryObserversRpc(at, perfect);
        if (!perfect) return amount * w.blockShare;
        Creature creature = from.GetComponentInParent<Creature>();
        if (creature != null) creature.Stun(w.parryStunSeconds);
        riposteUntil = Time.time + w.riposteSeconds;
        Debug.Log($"[Weapons] {name} parried {from.name}{(creature != null ? " (stunned)" : "")}.");
        return 0f;
    }

    // Everyone: the clang, a spark and the blade knocked back.
    [ObserversRpc]
    private void ParryObserversRpc(Vector3 at, bool perfect)
    {
        parriedAt = Time.time;
        parryWasPerfect = perfect;
        PlaySound(WeaponSounds.Clang);
        MuzzleFlash.Play(at, Vector3.up);
    }

    // Furthest a swing bends toward a creature (view metres): sideways, and down / up.
    private const float ReachSide = 0.3f, ReachDown = 0.28f, ReachUp = 0.2f;

    // Owner: how far this swing's hand should bend so the arm reaches toward the nearest creature in front and in reach
    // (a little beyond the blade's reach, so it reaches for things just out of range too). Zero if there's none, and
    // the swing goes across the middle as usual. It only changes how it looks; the host decides what's hit.
    private Vector3 ReachToward(Transform eyes, WeaponData w)
    {
        float range = w.meleeRange * 1.4f, best = float.MaxValue;
        Vector3 bestPoint = Vector3.zero;
        bool found = false;
        void Consider(Component target)
        {
            if (target == null) return;
            Collider body = target.GetComponentInChildren<Collider>();
            Vector3 p = body != null && body.enabled ? body.bounds.ClosestPoint(eyes.position) : target.transform.position;
            Vector3 to = p - eyes.position;
            float d = to.magnitude;
            if (d > range || d >= best || Vector3.Angle(eyes.forward, to) > 50f) return;
            best = d; bestPoint = p; found = true;
        }
        foreach (Creature c in Creature.All) if (c != null && c.IsAlive) Consider(c);
        foreach (SnapjawBoss boss in SnapjawBoss.All) Consider(boss);
        if (!found) return Vector3.zero;

        // Where the target's line crosses the hand's distance out (about 0.8 m from the eyes when the arm is out).
        Vector3 local = eyes.InverseTransformPoint(bestPoint);
        float z = Mathf.Max(0.3f, local.z);
        return new Vector3(Mathf.Clamp(local.x / z * 0.8f, -ReachSide, ReachSide),
                           Mathf.Clamp(local.y / z * 0.8f, -ReachDown, ReachUp), 0f);
    }

    // Host: a sent reach is only looks, but keep it within what a real one could be.
    private static Vector3 ClampReach(Vector3 r) =>
        new Vector3(Mathf.Clamp(r.x, -ReachSide, ReachSide), Mathf.Clamp(r.y, -ReachDown, ReachUp), 0f);

    // Which swing of the combo comes next: the one after the last, unless you stopped long enough to start again.
    private static int NextStep(WeaponData w, WeaponData last, int lastStep, float sinceLast, float slack) =>
        last != w || sinceLast > w.SwingSeconds(lastStep) + w.comboResetSeconds + slack ? 0 : (lastStep + 1) % w.comboLength;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        movement = GetComponent<PlayerMovement>();
        keeper = GetComponent<KeeperAnimator>();
        // Guests keep flying their own copy while the host's is in the air; once it lands (or comes back) the host's word counts.
        harpoon.OnChange += (_, next, _) => { if (next != (byte)Harpoon.Flying && next != (byte)Harpoon.Ready) localFlying = false; };
        raising.OnChange += (_, next, _) => { if (next) raiseSeenAt = Time.time; };
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (base.IsOwner) view = GetComponentInChildren<Camera>(true);   // Player/OwnerObjects/Camera
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (!base.IsOwner) return;
        // Leaving: the HUD's rounds away and the view to its own field of view.
        GameHud.SetRounds(0, 0, false);
        if (zoomed && view != null) view.fieldOfView = GameSettings.FieldOfView;
        zoomed = false;
    }

    // ---- the hit marker ----
    private float nextMarker;   // host: a shotgun's pellets landing together send one marker, not eight

    /// <summary>Host: one of this player's hits landed (bullets call it from HarpoonFlight). It hurt something: a small
    /// amber × in the middle of their screen; it finished it off: a big one.</summary>
    public void ServerHitLanded(HitResult result)
    {
        if (!IsServerInitialized || result == HitResult.None || Owner == null || !Owner.IsValid) return;
        if (result != HitResult.Kill && Time.time < nextMarker) return;
        nextMarker = Time.time + 0.06f;
        HitMarkerTargetRpc(Owner, result == HitResult.Kill);
    }

    [TargetRpc]
    private void HitMarkerTargetRpc(NetworkConnection conn, bool kill) => GameHud.ShowHitMarker(kill ? GameHud.HitMark.Kill : GameHud.HitMark.Hit);

    // Owner: the ring in the middle of the screen: an axe's charge filling as you raise it, or how much of the harpoon's rope is
    // out while it's hooked (coral near the end). Nothing otherwise (a gun's reload shows in the rounds column: Jovan
    // 21 Dec, a reload ring was one thing too many).
    private void UpdateRingHud(WeaponData w)
    {
        if (w == null || HandsBlocked) { GameHud.SetActionRing(GameHud.Ring.None, 0f); return; }
        if (w.IsCharged && localRaising)
        {
            GameHud.SetActionRing(GameHud.Ring.Charge, Mathf.Clamp01((Time.time - localRaiseStart) / w.chargeSeconds));
            return;
        }
        if (w.tethered && State == Harpoon.Hooked)
        {
            GameHud.SetActionRing(GameHud.Ring.Rope, Mathf.Clamp01(Vector3.Distance(transform.position, head) / Mathf.Max(1f, w.Rope)));
            return;
        }
        GameHud.SetActionRing(GameHud.Ring.None, 0f);
    }

    // Owner: shots in the selected gun's magazine: the host's count when it changes (or you pick another slot),
    // otherwise your own count-down since your last shot.
    private int LoadedNow()
    {
        ItemSlot slot = inventory.Slot(inventory.Selected);
        if (slot.Loaded != seenLoaded || inventory.Selected != seenSlot)
        {
            seenLoaded = slot.Loaded;
            seenSlot = inventory.Selected;
            localLoaded = slot.Loaded;
        }
        return localLoaded;
    }

    // Owner: the held gun's rounds beside the hotbar. No crosshair: you aim with the gun's own sights.
    private void UpdateGunHud()
    {
        WeaponData w = HeldWeapon;
        bool gun = w != null && w.IsGun && !HandsBlocked;
        int loaded = 0;
        bool loading = false;
        if (gun && w.UsesAmmo)
        {
            loaded = Mathf.Max(0, LoadedNow());
            loading = BreakOpenBusy(w);
        }
        GameHud.SetRounds(loaded, gun && w.UsesAmmo ? w.magazineSize : 0, gun && w.pellets > 1, loading);
        UpdateRingHud(w);
    }

    private void OnDestroy()
    {
        if (headLook != null) Destroy(headLook);
        if (rope != null) rope.Destroy();
    }

    private void Update()
    {
        if (IsServerInitialized) { FinishReload(); ServerHarpoon(Time.deltaTime); ServerBladeLand(); ServerShove(Time.deltaTime); }
        // Host: the axe comes down if it's put away mid-raise (the owner says so too; this is just in case).
        if (IsServerInitialized && raising.Value && (HeldWeapon == null || !HeldWeapon.IsCharged || HandsBlocked)) raising.Value = false;
        if (base.IsOwner) { ReadInput(); LocalBladeLand(); }
        // Host: the guard drops if the cutlass is put away or swapped (the owner says so too, this is just in case).
        if (IsServerInitialized && guard.Value && (HeldWeapon == null || !HeldWeapon.canParry || HandsBlocked)) guard.Value = false;
        UpdateBladeLooks();
        UpdateAim();
        if (base.IsOwner) UpdateGunHud();
        UpdateReelSound();
    }

    private void LateUpdate()
    {
        DrawHarpoon(Time.deltaTime);   // after the hands have moved
        PoseInHand();
        PoseBreakOpen();
        ShowHarpoonTier();
    }

    // Every PC: brass bands on a held Harpoon Gun for the crew's Harpoon tier (2 at Tier 2; 3 and a muzzle ring at
    // Tier 3), on your view's copy and your Keeper's. Placed on the real model's bare barrel (build_harpoongun.py): between
    // the fore-end, the reel's collar and the front sight.
    private static readonly Dictionary<Transform, int> tierShown = new Dictionary<Transform, int>();
    private static Material bandBrass;
    private void ShowHarpoonTier()
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        if (held == null || held.weapon == null || !held.weapon.tethered) return;
        int tier = BoatUpgrades.Tier(UpgradeLine.Harpoon);
        Bands(inventory.ViewVisual, tier);
        Bands(inventory.HandVisual, tier);
        PoseHarpoonGun(held);
    }

    // Every PC: the gun's own moving parts (HarpoonLooks) on both held copies: the hammer and trigger, the reel turning
    // with the rope, the harpoon sliding home and the hammer drawn back after it.
    private float reelTurn, ropeWas;          // the reel's turn (degrees); how much rope was out last frame
    private bool harpoonOut, harpoonCocked;
    private float homeAt = -100f;             // when the harpoon last came home
    private void PoseHarpoonGun(ItemData held)
    {
        bool loaded = State == Harpoon.Ready && !localFlying;
        if (loaded && harpoonOut) { homeAt = Time.time; harpoonCocked = false; PlaySound(WeaponSounds.Click(2)); }   // it knocks home
        harpoonOut = !loaded;
        float sinceHome = Time.time - homeAt;
        if (loaded && !harpoonCocked && sinceHome > HarpoonLooks.CockAfter)
        {
            harpoonCocked = true;
            if (sinceHome < 1f) PlaySound(WeaponSounds.Click(1));
        }
        if (loaded) reelTurn = HarpoonLooks.Settle(reelTurn, Time.deltaTime);
        float cocked = HarpoonLooks.Hammer(lastWeapon == held.weapon ? Time.time - lastFire : 99f, loaded, sinceHome, Time.time - drawnAt, out float pulled);
        hammerShown = Mathf.MoveTowards(hammerShown, cocked, Time.deltaTime * (cocked > hammerShown ? RevolverLooks.DropSpeed : RevolverLooks.CockSpeed));
        float turn = reelTurn;
        if (inspectBlend > 0f) turn += WeaponShow.For(held.weapon).Open(inspectAge) * inspectBlend;   // thumbed round against its spring
        float outBy = HarpoonLooks.Out(sinceHome);
        HarpoonLooks.Pose(inventory.ViewVisual, loaded, outBy, hammerShown, pulled, turn);
        HarpoonLooks.Pose(inventory.HandVisual, loaded, outBy, hammerShown, pulled, turn);
    }

    private static void Bands(GameObject visual, int tier)
    {
        if (visual == null) return;
        Transform v = visual.transform;
        if (tierShown.TryGetValue(v, out int shown) && shown == tier) return;
        if (tierShown.Count > 16) { var dead = new List<Transform>(); foreach (var k in tierShown.Keys) if (k == null) dead.Add(k); foreach (var k in dead) tierShown.Remove(k); }
        tierShown[v] = tier;
        Transform old = v.Find("Tier Bands");
        if (old != null) Destroy(old.gameObject);
        if (tier <= 1) return;
        if (bandBrass == null) bandBrass = CoachGun.Paint(new Color(0.76f, 0.56f, 0.22f));
        var root = new GameObject("Tier Bands").transform;
        root.gameObject.layer = visual.layer;
        root.SetParent(v, false);
        float[] zs = tier >= 3 ? new[] { 0.262f, 0.318f, 0.342f } : new[] { 0.262f, 0.33f };
        foreach (float z in zs) Band(root, new Vector3(0f, 0.08f, z), 0.054f, 0.005f);
        if (tier >= 3) Band(root, new Vector3(0f, 0.08f, 0.3825f), 0.06f, 0.006f);   // muzzle ring
        CoachGun.MatchShadows(root.gameObject, visual);   // your own Keeper's copy is shadow-only: so are its bands
    }

    private static void Band(Transform parent, Vector3 at, float width, float thick)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(g.GetComponent<Collider>());
        g.layer = parent.gameObject.layer;
        g.transform.SetParent(parent, false);
        g.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
        g.transform.localScale = new Vector3(width, thick, width);
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = bandBrass;
    }

    /// <summary>Where the left hand holds a two-handed weapon right now, in the right fist's Grip space (scale = the
    /// item's size there: its View Scale in your view, 1 on your Keeper), and how it's turned from the fist. A shotgun's
    /// left hand also does the reload.</summary>
    public void SecondHand(ItemData held, float scale, out Vector3 inGrip, out Quaternion turn)
    {
        WeaponData w = held.weapon;
        Quaternion holdTurn = Quaternion.Euler(held.holdRotation);
        turn = holdTurn * Quaternion.Euler(w.secondHandTurn);
        Vector3 fist = Vector3.left * ArmRig.HandleOffset(held.handleRadius);   // the handle's middle, at the right fist
        if (w.secondHandAlong != 0f)   // along the handle from the fist (the axe)
        {
            inGrip = fist + holdTurn * (Vector3.up * (w.secondHandAlong * scale));
            return;
        }
        Vector3 point = w.secondHandPoint;   // a point on the item (the shotgun's fore-end)
        if (w.reloadPerShell)
        {
            CoachGun.Step step = ShownStep(w, out float age);
            point = w.shellLoad == ShellLoad.LoadingGate ? LeverRifle.LeftHand(step, age, w, insertFromForeEnd, out _, out _, out _)
                  : w.shellLoad == ShellLoad.TopBreak ? RevolverLooks.LeftHand(step, age, w, insertChamber, insertFromForeEnd, cylinderShown * 360f / RevolverLooks.Chambers, out _, out _, out _)
                  : CoachGun.LeftHand(step, age, w, insertChamber, insertFromForeEnd, out _, out _, out _);
            // The barrels dropped for show: the left hand goes down with them.
            if (inspectBlend > 0f && w.shellLoad == ShellLoad.BreakOpen) point = CoachGun.ForeAt(w, WeaponShow.For(w).Open(inspectAge) * inspectBlend);
        }
        if (SupportHand(w) > 0f)   // aiming a Revolver: round the right hand
        {
            float k = SupportHand(w);
            point = Vector3.Lerp(point, RevolverLooks.SupportAt, k);
            turn = Quaternion.Slerp(turn, holdTurn * RevolverLooks.SupportTurn, k);
        }
        inGrip = fist + held.holdPosition + holdTurn * (point * scale);
    }

    // How far the left hand has come up to steady a Revolver being aimed (0..1).
    private float SupportHand(WeaponData w) =>
        w.aimDownSights && w.reloadPerShell && w.shellLoad == ShellLoad.TopBreak && w == HeldWeapon ? aimBlend * aimBlend * (3f - 2f * aimBlend) : 0f;

    /// <summary>How thick what the left hand closes round is (m): the handle, or the right hand on it.</summary>
    public float SecondRadius(ItemData held) => held.weapon.tethered ? HarpoonLooks.ForeEndRadius : Mathf.Lerp(held.handleRadius, RevolverLooks.SupportRadius, SupportHand(held.weapon));

    // ---- a break-open gun's shell-by-shell reload ----
    private CoachGun.Step serverStep;         // host: where the reload is
    private float serverStepEnds;
    private bool stopAfterShell;              // host: you clicked while loading, so it shuts after this shell
    private CoachGun.Step shownStep;          // every PC: what the host last said it's doing, and when
    private float shownStepAt = -100f;
    private int insertChamber;
    private bool insertFromForeEnd, insertClicked;
    private int ejectFrom, ejectCount;        // every PC: spent shells still to throw out as it opens
    private bool reloadStartedEmpty;          // every PC: nothing was in it (a lever rifle works its lever at the end)
    private float caseAt = -1f;               // every PC: a lever rifle's spent case flies out at this time
    private readonly float[] barrelHammers = new float[2];   // every PC: the Coach Shotgun's, left and right
    private float hammerShown;   // every PC: the Revolver's hammer (degrees back = minus)
    private float cylinderTurns, cylinderShown;   // every PC: chambers the Revolver's cylinder has clicked round (one a shot)

    // What the reload looks like right now (a finished Closing counts as nothing).
    private CoachGun.Step ShownStep(WeaponData w, out float age)
    {
        age = Time.time - shownStepAt;
        if (shownStep == CoachGun.Step.Closing && age >= w.closeSeconds) return CoachGun.Step.None;
        return shownStep;
    }

    // Owner: the gun's still open or loading (no shots till it's shut).
    private bool BreakOpenBusy(WeaponData w) => w.reloadPerShell && ShownStep(w, out _) != CoachGun.Step.None;

    // Host: run the reload one step at a time. Each shell goes in at the end of its step.
    private void ServerShellReload(WeaponData w)
    {
        ItemSlot s = inventory.Slot(reloadSlot);
        if (w == null || inventory.Selected != reloadSlot || HeldWeapon != w || HandsBlocked)
        {
            // Put away or swapped mid-reload: it's dropped, the shells already in stay in.
            serverStep = CoachGun.Step.None;
            reloadDoneAt = -1f;
            ReloadStepObserversRpc((byte)CoachGun.Step.None, 0, 0);
            return;
        }
        if (Time.time < serverStepEnds) return;
        int full = Mathf.Min(w.magazineSize, s.Ammo);
        switch (serverStep)
        {
            case CoachGun.Step.Opening:
                if (s.Loaded < full && !(stopAfterShell && s.Loaded > 0)) BeginShell(w, s.Loaded, true);
                else BeginClose(w);
                break;
            case CoachGun.Step.Inserting:
                inventory.SetAmmo(reloadSlot, s.Ammo, s.Loaded + 1);
                if (s.Loaded + 1 < full && !stopAfterShell) BeginShell(w, s.Loaded + 1, false);
                else BeginClose(w);
                break;
            case CoachGun.Step.Closing:
                serverStep = CoachGun.Step.None;
                reloadDoneAt = -1f;
                break;
        }
    }

    private void BeginShell(WeaponData w, int chamber, bool first)
    {
        serverStep = CoachGun.Step.Inserting;
        serverStepEnds = Time.time + w.shellSeconds;
        ReloadStepObserversRpc((byte)CoachGun.Step.Inserting, (byte)chamber, (byte)(first ? 1 : 0));
    }

    private void BeginClose(WeaponData w)
    {
        serverStep = CoachGun.Step.Closing;
        serverStepEnds = Time.time + w.closeSeconds;
        ReloadStepObserversRpc((byte)CoachGun.Step.Closing, 0, 0);
    }

    [ServerRpc]
    private void StopReloadServerRpc()
    {
        if (serverStep == CoachGun.Step.Inserting || serverStep == CoachGun.Step.Opening) stopAfterShell = true;
    }

    // Everyone (the owner too): the reload moved on. Opening: a = spent shells to throw out, b = shells still in.
    // Inserting: a = the chamber, b = 1 if the hand comes from the fore-end (the first shell).
    [ObserversRpc]
    private void ReloadStepObserversRpc(byte step, byte a, byte b)
    {
        shownStep = (CoachGun.Step)step;
        shownStepAt = Time.time;
        WeaponData w = HeldWeapon;
        switch (shownStep)
        {
            case CoachGun.Step.Opening:
                ejectFrom = b; ejectCount = a;
                reloadStartedEmpty = b == 0;
                if (w == null || w.shellLoad != ShellLoad.LoadingGate) PlaySound(WeaponSounds.Click(0));   // a lever rifle just turns over
                break;
            case CoachGun.Step.Inserting:
                insertChamber = a; insertFromForeEnd = b == 1; insertClicked = false;
                break;
            case CoachGun.Step.Closing:
                if (w == null || w.shellLoad != ShellLoad.LoadingGate || reloadStartedEmpty) PlaySound(WeaponSounds.Click(2));   // shut, or a work of the lever
                break;
        }
    }

    // Every PC: the barrels, shells and the shell in hand on both held copies, the spent shells flying out, and the
    // click as each shell goes home.
    private void PoseBreakOpen()
    {
        ItemData held = inventory != null ? inventory.HeldItem : null;
        WeaponData w = held != null ? held.weapon : null;
        if (w == null || !(w.reloadPerShell || w.leverAction)) return;
        float age = 0f;
        CoachGun.Step step = w.reloadPerShell ? ShownStep(w, out age) : CoachGun.Step.None;
        if (w.reloadPerShell && w.shellLoad == ShellLoad.TopBreak) { PoseRevolver(w, step, age); return; }
        if (w.leverAction && caseAt >= 0f && Time.time >= caseAt)
        {
            caseAt = -1f;
            PlaySound(WeaponSounds.Click(2));   // the lever's clack
            if (base.IsOwner) LeverRifle.EjectCase(inventory.ViewVisual, inView: true, w.roundModel);
            else LeverRifle.EjectCase(inventory.HandVisual, inView: false, w.roundModel);
        }
        if (w.shellLoad == ShellLoad.LoadingGate || !w.reloadPerShell)
        {
            float lever = LeverRifle.LeverAngle(lastWeapon == w ? Time.time - lastFire : 99f, step, age, reloadStartedEmpty);
            LeverRifle.LeftHand(step, age, w, insertFromForeEnd, out bool hasRound, out Vector3 roundAt, out Quaternion roundTurn);
            WeaponShow show = inspectBlend > 0f ? WeaponShow.For(w) : null;
            if (show != null) lever += show.Open(inspectAge) * inspectBlend;   // the lever worked for show: nothing's thrown out
            float cocked = LeverRifle.Hammer(lastWeapon == w ? Time.time - lastFire : 99f, Time.time - drawnAt > 0.28f, out float pulled);
            hammerShown = Mathf.MoveTowards(hammerShown, cocked, Time.deltaTime * (cocked > hammerShown ? RevolverLooks.DropSpeed : RevolverLooks.CockSpeed));
            LeverRifle.Pose(inventory.ViewVisual, lever, hasRound, roundAt, roundTurn, hammerShown, pulled, w.roundModel);
            LeverRifle.Pose(inventory.HandVisual, lever, hasRound, roundAt, roundTurn, hammerShown, pulled, w.roundModel);
            if (step == CoachGun.Step.Inserting && !insertClicked && age >= w.shellSeconds * 0.9f) { insertClicked = true; PlaySound(WeaponSounds.Click(1)); }
            return;
        }
        float angle = CoachGun.BarrelAngle(step, age, w);
        CoachGun.LeftHand(step, age, w, insertChamber, insertFromForeEnd, out bool inHand, out Vector3 shellAt, out Quaternion shellTurn);
        int loaded = inventory.Slot(inventory.Selected).Loaded;
        if (inspectBlend > 0f) angle += WeaponShow.For(w).Open(inspectAge) * inspectBlend;
        // Each barrel's hammer sits back while it has a shell to fire (the right one goes first). Your own count: the
        // host's reply comes a moment after the shot.
        int toFire = base.IsOwner && localLoaded >= 0 ? localLoaded : loaded;
        float sinceShot = Time.time - lastFire;
        for (int i = 0; i < 2; i++)
        {
            float hammer = step == CoachGun.Step.None && i < toFire && Time.time - drawnAt > 0.28f ? RevolverLooks.CockedAngle : 0f;
            barrelHammers[i] = Mathf.MoveTowards(barrelHammers[i], hammer, Time.deltaTime * (hammer > barrelHammers[i] ? RevolverLooks.DropSpeed : RevolverLooks.CockSpeed));
        }
        RevolverLooks.Hammer(sinceShot, 0f, false, out float trigger);
        CoachGun.Pose(inventory.ViewVisual, angle, loaded, inHand, shellAt, shellTurn, barrelHammers, toFire, trigger, w.roundModel);
        CoachGun.Pose(inventory.HandVisual, angle, loaded, inHand, shellAt, shellTurn, barrelHammers, toFire, trigger, w.roundModel);
        if (ejectCount > 0 && step == CoachGun.Step.Opening && age >= w.openSeconds * 0.6f)
        {
            if (base.IsOwner) CoachGun.Eject(inventory.ViewVisual, ejectFrom, ejectCount, inView: true, w.roundModel);
            else CoachGun.Eject(inventory.HandVisual, ejectFrom, ejectCount, inView: false, w.roundModel);
            ejectCount = 0;
        }
        if (step == CoachGun.Step.Inserting && !insertClicked && age >= w.shellSeconds * 0.9f)
        {
            insertClicked = true;
            PlaySound(WeaponSounds.Click(1));
        }
    }

    // Every PC: the top-break Revolver. Shut, its cylinder clicks round a chamber a shot. Reloading: tipped open, the
    // spent cases thrown out, the left hand loading each chamber (a click as each goes home), snapped shut.
    private void PoseRevolver(WeaponData w, CoachGun.Step step, float age)
    {
        if (step == CoachGun.Step.None)
        {
            if (cylinderShown >= RevolverLooks.Chambers && cylinderTurns >= RevolverLooks.Chambers)   // keep the counts small
            {
                cylinderShown -= RevolverLooks.Chambers;
                cylinderTurns -= RevolverLooks.Chambers;
            }
            cylinderShown = Mathf.MoveTowards(cylinderShown, cylinderTurns, Time.deltaTime * 12f);   // a quick click round
        }
        float spin = cylinderShown * 360f / RevolverLooks.Chambers;   // held still while it's open
        float angle = RevolverLooks.BreakAngle(step, age, w);
        if (inspectBlend > 0f)   // flicked open and spun for show: nothing's thrown out
        {
            angle += WeaponShow.For(w).Open(inspectAge) * inspectBlend;
            spin += WeaponShow.For(w).Spin(inspectAge) * inspectBlend;
        }
        bool open = step != CoachGun.Step.None && !(step == CoachGun.Step.Opening && age < w.openSeconds * 0.85f);
        if (ejectCount > 0 && step == CoachGun.Step.Opening && age >= w.openSeconds * 0.85f)
        {
            if (base.IsOwner) RevolverLooks.Eject(inventory.ViewVisual, ejectFrom, ejectCount, spin, inView: true, w.roundModel);
            else RevolverLooks.Eject(inventory.HandVisual, ejectFrom, ejectCount, spin, inView: false, w.roundModel);
            ejectCount = 0;
        }
        bool casesOut = open || step == CoachGun.Step.Inserting || step == CoachGun.Step.Closing;
        bool home = step == CoachGun.Step.Inserting && age >= w.shellSeconds * 0.9f;
        int live = inventory.Slot(inventory.Selected).Loaded;
        RevolverLooks.LeftHand(step, age, w, insertChamber, insertFromForeEnd, spin, out bool inHand, out Vector3 roundAt, out Quaternion roundTurn);
        // (Your own count: the host's reply to your last shot comes a moment later, and would cock an empty gun.)
        bool ready = step == CoachGun.Step.None && Time.time - drawnAt > 0.28f && (base.IsOwner && localLoaded >= 0 ? localLoaded : live) > 0;
        float hammer = RevolverLooks.Hammer(Time.time - lastFire, w.shotInterval, ready, out float trigger);
        // Never a jump: after a reload it's drawn back at the thumb's pace.
        hammerShown = Mathf.MoveTowards(hammerShown, hammer, Time.deltaTime * (hammer > hammerShown ? RevolverLooks.DropSpeed : RevolverLooks.CockSpeed));
        RevolverLooks.Pose(inventory.ViewVisual, angle, spin, live, casesOut, home ? insertChamber : -1, inHand, roundAt, roundTurn, hammerShown, trigger, w.roundModel);
        RevolverLooks.Pose(inventory.HandVisual, angle, spin, live, casesOut, home ? insertChamber : -1, inHand, roundAt, roundTurn, hammerShown, trigger, w.roundModel);
        if (home && !insertClicked) { insertClicked = true; PlaySound(WeaponSounds.Click(1)); }
    }

    /// <summary>Which way the left elbow points (the hands' own frame), given its normal way: tucked down while it loads
    /// the Revolver, so the forearm comes up from below instead of across your view.</summary>
    public Vector3 SecondElbow(ItemData held, Vector3 normal)
    {
        WeaponData w = held != null ? held.weapon : null;
        if (w == null || w.HasSecondHand || !UsesSecondHand(held)) return normal;
        return Vector3.Lerp(new Vector3(-0.5f, -1f, -0.2f), normal, SupportHand(w));
    }

    /// <summary>Whether the left hand is on this weapon right now: a two-handed one always, the Revolver while it's
    /// being loaded or aimed (FirstPersonHands, KeeperHold).</summary>
    public bool UsesSecondHand(ItemData held)
    {
        WeaponData w = held != null ? held.weapon : null;
        if (w == null) return false;
        if (w.HasSecondHand) return true;
        return w.reloadPerShell && w.shellLoad == ShellLoad.TopBreak && w == HeldWeapon && (aimBlend > 0f || ShownStep(w, out _) != CoachGun.Step.None);
    }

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
        GuardInput(w, blocked);
        AimInput(w, blocked);
        if (localGuard) return;   // guarding: no swings
        if (w != null && w.tethered) { HarpoonInput(w, mouse, blocked); return; }
        if (reelSent) { reelSent = false; ReelServerRpc(false); }
        if (localRaising && (blocked || !w.IsCharged)) { localRaising = false; RaiseServerRpc(false); }   // put away mid-raise
        if (blocked) return;
        if (w.IsCharged) { InspectInput(w); AxeInput(w); return; }

        ItemSlot slot = inventory.Slot(inventory.Selected);
        LoadedNow();   // the host's count, if it arrived

        if (BreakOpenBusy(w))
        {
            // Open and loading: a click shuts it after the shell in your hand (if there'll be one to fire).
            if (Keybinds.Pressed(Bind.Use) && (slot.Loaded > 0 || ShownStep(w, out _) == CoachGun.Step.Inserting)) StopReloadServerRpc();
            return;
        }
        if (w.UsesAmmo && Keybinds.Pressed(Bind.Reload)) ReloadServerRpc();
        InspectInput(w);

        bool pull = w.automatic ? Keybinds.Held(Bind.Use) : Keybinds.Pressed(Bind.Use);
        if (!pull || Time.time < nextShotLocal) return;
        if (w.IsCombo)
        {
            // A blade: show the next swing of the combo at once; the host checks it and deals the hit.
            int step = NextStep(w, lastWeapon, comboStep, Time.time - lastFire, 0f);
            nextShotLocal = Time.time + w.SwingSeconds(step);
            comboStep = step;
            lastFire = Time.time;
            lastWeapon = w;
            swingReach = ReachToward(view.transform, w);
            PlaySound(WeaponSounds.Swish);
            localLand = new PendingSwing { weapon = w, step = step, eyes = view.transform.position, dir = view.transform.forward, at = Time.time + w.HitDelay(step) };
            BladeServerRpc(view.transform.position, view.transform.forward, (byte)step, swingReach);
            return;
        }
        if (w.UsesAmmo && localLoaded <= 0)
        {
            if (Keybinds.Pressed(Bind.Use)) GameHud.RoundsEmpty();                // the empty shells blink
            if (slot.Ammo > 0 && Keybinds.Pressed(Bind.Use)) ReloadServerRpc();   // empty: click = reload
            return;
        }

        nextShotLocal = Time.time + w.shotInterval;
        if (w.UsesAmmo) localLoaded--;
        Vector3 origin = view.transform.position + view.transform.forward * muzzleForward;
        Vector3 dir = view.transform.forward;
        if (w.hipSpreadDegrees > 0f && aimBlend < 1f)   // from the hip it wanders a little; down the sights it's dead on
        {
            Vector2 r = Random.insideUnitCircle * (w.hipSpreadDegrees * (1f - aimBlend));
            dir = Quaternion.AngleAxis(r.x, view.transform.up) * Quaternion.AngleAxis(r.y, view.transform.right) * dir;
        }
        Show(w, origin, dir, visible: true, authoritative: false);   // your own shot, straight away
        if (w.recoilDegrees > 0f && movement != null) movement.Kick(w.recoilDegrees);
        FireServerRpc(origin, dir);
    }

    // Ready: Use (left mouse) fires. Hooked: hold Use to reel, Aim (right mouse) lets go. Stuck: Use pulls it free.
    private void HarpoonInput(WeaponData w, Mouse mouse, bool blocked)
    {
        bool wantReel = !blocked && State == Harpoon.Hooked && Keybinds.Held(Bind.Use);
        if (wantReel != reelSent) { reelSent = wantReel; ReelServerRpc(wantReel); }
        if (blocked) return;
        if (State == Harpoon.Ready && !localFlying && Time.time - homeAt > 0.5f) InspectInput(w);   // F: only with the harpoon home

        if (State == Harpoon.Ready && !localFlying && Keybinds.Pressed(Bind.Use) && Time.time >= nextShotLocal)
        {
            nextShotLocal = Time.time + w.shotInterval;
            Vector3 origin = view.transform.position + view.transform.forward * muzzleForward;
            Vector3 dir = view.transform.forward;
            StartLocalFlight(w, origin, dir);
            if (movement != null) movement.Kick(HarpoonLooks.KickDegrees);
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

    // A blade's swing. The host keeps its own count of the combo and only takes the step sent if it's the next one or
    // a fresh start (lag can make the two clocks differ a little), so nobody can send stab after stab.
    [ServerRpc]
    private void BladeServerRpc(Vector3 eyes, Vector3 dir, byte step, Vector3 reach)
    {
        reach = ClampReach(reach);
        WeaponData w = HeldWeapon;
        if (w == null || !w.IsCombo || HandsBlocked || guard.Value) return;
        if (Time.time < serverNextShot - 0.1f) return;                                       // faster than the blade allows
        if (Vector3.Distance(eyes, transform.position + Vector3.up * 1.5f) > maxOriginDistance) return;
        if (dir.sqrMagnitude < 0.01f) return;
        dir.Normalize();

        int expected = NextStep(w, serverBladeWeapon, serverComboStep, Time.time - serverLastSwing, 0.25f);
        int s = step % w.comboLength;
        if (s != 0 && s != expected) s = expected;
        serverComboStep = s;
        serverLastSwing = Time.time;
        serverBladeWeapon = w;
        serverNextShot = Time.time + w.SwingSeconds(s);
        if (!base.IsOwner) { comboStep = s; lastFire = Time.time; lastWeapon = w; swingReach = reach; PlaySound(WeaponSounds.Swish); }

        // The hit lands as the blade cuts through, after the wind-up (ServerBladeLand), aimed where you looked as you swung.
        bool riposte = Time.time <= riposteUntil;   // the first swing after a perfect parry
        riposteUntil = -1f;
        serverLand = new PendingSwing { weapon = w, step = s, eyes = eyes, dir = dir, at = Time.time + w.HitDelay(s), riposte = riposte };
        BladeObserversRpc((byte)s, reach);
    }

    // A blade swing waiting for its moment to land (see WeaponData.HitDelay).
    private struct PendingSwing { public WeaponData weapon; public int step; public Vector3 eyes, dir; public float at; public bool riposte; public float charge; }
    private PendingSwing serverLand, localLand;   // host: the one that counts; owner: the one you feel

    // Swipes are wide (as wide as the arm's sweep looks) and a little short; the stab is narrow and reaches further.
    private static void BladeShape(WeaponData w, int step, out float width, out float reach)
    {
        if (w.IsCharged) { width = 0.9f; reach = 1f; return; }   // a chop: straight down in front, fairly narrow
        bool finisher = w.IsFinisher(step);
        width = finisher ? 0.6f : 1.7f;
        reach = finisher ? 1.15f : 1f;
    }

    // Host: the swing lands, if you're still holding that blade.
    private void ServerBladeLand()
    {
        PendingSwing p = serverLand;
        if (p.weapon == null || Time.time < p.at) return;
        serverLand = default;
        if (HeldWeapon != p.weapon || HandsBlocked) return;
        BladeShape(p.weapon, p.step, out float width, out float reach);
        WeaponData w = p.weapon;
        float damage = w.IsCharged ? w.damage * Mathf.Lerp(w.tapShare, 1f, p.charge)
                     : w.damage * (w.IsFinisher(p.step) ? w.finisherMultiplier : 1f) * (p.riposte ? w.riposteMultiplier : 1f);
        if (!FindSwingTarget(w, p.eyes, p.dir, width, reach, out IDamageable target, out Vector3 point)) return;
        ServerHitLanded(target.TakeHit(new HitInfo { damage = damage, kind = w.killType, point = point, direction = p.dir, attacker = NetworkObject }));
        PlayHitSound(w, point);
        BladeHitObserversRpc(point);
        Debug.Log($"[Weapons] {w.name} hit something at {point} for {damage:0.#}.");
        // A full-power chop knocks the creature back (over a quarter of a second, so it slides rather than jumps).
        if (w.IsCharged && p.charge >= 0.99f && w.shoveDistance > 0f && target is Creature c && c.IsAlive)
        {
            shoved = c;
            shoveDir = Vector3.ProjectOnPlane(p.dir, Vector3.up).normalized;
            shoveSpeed = w.shoveDistance / 0.25f;
            shoveUntil = Time.time + 0.25f;
        }
    }

    // Host: keep shoving the creature a full chop hit.
    private void ServerShove(float dt)
    {
        if (shoved == null) return;
        if (Time.time > shoveUntil || !shoved.IsAlive || shoveDir.sqrMagnitude < 0.01f) { shoved = null; return; }
        shoved.Pull(shoved.transform.position + shoveDir * 5f, shoveSpeed, dt);
    }

    // Owner: hold left mouse to raise the axe; let go to chop. How long it was held (up to its charge time) sets how
    // hard. Shown at once; the host checks the charge against its own clock and deals the hit.
    private void AxeInput(WeaponData w)
    {
        if (!localRaising)
        {
            if (Keybinds.Pressed(Bind.Use) && Time.time >= nextShotLocal)
            {
                localRaising = true;
                localRaiseStart = Time.time;
                RaiseServerRpc(true);
            }
            return;
        }
        if (Keybinds.Held(Bind.Use)) return;   // still raising / holding it up

        float charge = Mathf.Clamp01((Time.time - localRaiseStart) / w.chargeSeconds);
        localRaising = false;
        chopAt = Time.time;
        chopCharge = charge;
        nextShotLocal = Time.time + w.chopSeconds;
        PlaySound(WeaponSounds.Swish);
        localLand = new PendingSwing { weapon = w, eyes = view.transform.position, dir = view.transform.forward, at = Time.time + w.ChopHitDelay, charge = charge };
        ChopServerRpc(view.transform.position, view.transform.forward, charge);
    }

    [ServerRpc]
    private void RaiseServerRpc(bool on)
    {
        WeaponData w = HeldWeapon;
        if (on && (w == null || !w.IsCharged || HandsBlocked || Time.time < serverNextShot - 0.1f)) on = false;
        if (on && !raising.Value) serverRaiseStart = Time.time;
        raising.Value = on;
    }

    [ServerRpc]
    private void ChopServerRpc(Vector3 eyes, Vector3 dir, float charge)
    {
        WeaponData w = HeldWeapon;
        bool wasUp = raising.Value;
        raising.Value = false;
        if (w == null || !w.IsCharged || HandsBlocked || !wasUp) return;
        if (Vector3.Distance(eyes, transform.position + Vector3.up * 1.5f) > maxOriginDistance) return;
        if (dir.sqrMagnitude < 0.01f) return;
        dir.Normalize();
        // No more charge than the host saw it held for (plus a little for lag).
        charge = Mathf.Min(Mathf.Clamp01(charge), Mathf.Clamp01((Time.time - serverRaiseStart + 0.15f) / w.chargeSeconds));
        serverNextShot = Time.time + w.chopSeconds;
        if (!base.IsOwner) { chopAt = Time.time; chopCharge = charge; PlaySound(WeaponSounds.Swish); }
        serverLand = new PendingSwing { weapon = w, eyes = eyes, dir = dir, at = Time.time + w.ChopHitDelay, charge = charge };
        ChopObserversRpc(charge);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ChopObserversRpc(float charge)
    {
        if (IsServerInitialized) return;   // the host has shown it already
        chopAt = Time.time;
        chopCharge = charge;
        PlaySound(WeaponSounds.Swish);
    }

    // Owner: the moment your swing lands, felt straight away (a guest doesn't wait for the host): if the blade meets a
    // creature it stops dead for a moment (hit-stop) and you hear it. Looks and sound only; the host's ServerBladeLand
    // deals the damage. (No view shake: Jovan, 16 Dec.)
    private const float HitStopSeconds = 0.09f;
    private void LocalBladeLand()
    {
        PendingSwing p = localLand;
        if (p.weapon == null || Time.time < p.at) return;
        localLand = default;
        if (HeldWeapon != p.weapon || HandsBlocked) return;
        BladeShape(p.weapon, p.step, out float width, out float reach);
        if (!FindSwingTarget(p.weapon, p.eyes, p.dir, width, reach, out _, out Vector3 point)) return;
        if (p.weapon.IsCharged) chopAt += HitStopSeconds;          // the axe bites and sticks for a moment
        else if (lastWeapon == p.weapon) lastFire += HitStopSeconds;   // the swing's clock stops: the blade sticks for a moment
        if (!IsServerInitialized) PlayHitSound(p.weapon, point);   // the host hears it from its own hit
    }

    // Everyone else hears the blade land.
    [ObserversRpc(ExcludeOwner = true)]
    private void BladeHitObserversRpc(Vector3 point)
    {
        if (IsServerInitialized) return;   // the host played it already
        WeaponData w = HeldWeapon;
        if (w != null) PlayHitSound(w, point);
    }

    private float serverLastSwing = -100f;
    private WeaponData serverBladeWeapon;

    [ObserversRpc(ExcludeOwner = true)]
    private void BladeObserversRpc(byte step, Vector3 reach)
    {
        if (IsServerInitialized) return;   // the host has shown it already
        WeaponData w = HeldWeapon;
        if (w == null) return;
        comboStep = step;
        swingReach = reach;
        lastFire = Time.time;
        lastWeapon = w;
        PlaySound(WeaponSounds.Swish);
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
                else if (ended || Vector3.Distance(sPos, me) > w.Rope) StartReturn();
                break;

            case Harpoon.Hooked:
                if (hookedCreature == null || !hookedCreature.IsAlive) { StartReturn(); break; }
                sPos = hookedCreature.transform.TransformPoint(anchor.Value);
                float distance = Vector3.Distance(sPos, me);
                if (reelHeld) hookedCreature.Pull(me, w.Reel, dt);
                if (distance > w.Rope) hookedCreature.Pull(me, (distance - w.Rope) / Mathf.Max(dt, 0.001f), dt);   // the rope holds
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
        if (target != null) ServerHitLanded(target.TakeHit(new HitInfo { damage = w.HitDamage, kind = w.killType, point = hit.point, direction = sVel.normalized, attacker = NetworkObject }));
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
        if (w.reloadPerShell)
        {
            // Shell by shell: break it open (the spent ones fly out), then ServerShellReload loads them one at a time.
            ItemSlot s = inventory.Slot(slot);
            reloadDoneAt = float.MaxValue;   // "loading" until it's shut
            stopAfterShell = false;
            serverStep = CoachGun.Step.Opening;
            serverStepEnds = Time.time + w.openSeconds;
            int spent = w.shellLoad != ShellLoad.LoadingGate ? Mathf.Max(0, w.magazineSize - s.Loaded) : 0;   // a lever rifle threw its cases out as it fired
            ReloadStepObserversRpc((byte)CoachGun.Step.Opening, (byte)spent, (byte)s.Loaded);
            return;
        }
        reloadDoneAt = Time.time + w.reloadSeconds;
    }

    private void FinishReload()
    {
        if (reloadDoneAt < 0f) return;
        if (serverStep != CoachGun.Step.None) { ServerShellReload(ItemData.Find(inventory.Slot(reloadSlot).Id)?.weapon); return; }
        if (Time.time < reloadDoneAt) return;
        reloadDoneAt = -1f;
        ItemSlot s = inventory.Slot(reloadSlot);
        ItemData item = ItemData.Find(s.Id);
        if (item == null || item.weapon == null || !item.weapon.UsesAmmo) return;   // swapped out meanwhile
        inventory.SetAmmo(reloadSlot, s.Ammo, Mathf.Min(item.weapon.magazineSize, s.Ammo));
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
        if (visible && w.killType == KillType.Gun) MuzzleFlash.Play(Muzzle(), dir);
        if (visible && w.leverAction) caseAt = Time.time + LeverRifle.CycleSeconds * 0.45f;   // out as the lever comes down
        if (visible && w.shellLoad == ShellLoad.TopBreak && w.reloadPerShell) cylinderTurns += 1f;   // the hammer turns the cylinder on
        if (w.IsGun)
            for (int p = 0; p < Mathf.Max(1, w.pellets); p++)   // a shotgun: its pellets, in the same spread on every PC
                HarpoonFlight.Launch(w, origin, w.PelletDirection(dir, p), authoritative, visible, NetworkObject, p);
        else if (authoritative) Swing(w, origin - dir * muzzleForward, dir, w.damage, 1f, 1f);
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
            else head = HarpoonHome();                                // a guest who missed the shot itself
        }
        else if (state == Harpoon.Hooked)
        {
            NetworkObject on = hookedOn.Value;
            if (on != null) head = on.transform.TransformPoint(anchor.Value);
            else show = false;
        }
        else if (state == Harpoon.Stuck) head = anchor.Value;
        else if (state == Harpoon.Returning) head = Vector3.MoveTowards(head, HarpoonHome(), (w != null ? w.returnSpeed : 35f) * dt);
        else { show = false; localFlying = false; }

        show &= w != null;
        if (!show) { SetHarpoonVisible(false); return; }
        bool justFired = !headShown;
        SetHarpoonVisible(true, w);
        GameObject gun = GunShown(out Vector3 eye, out float handScale);
        Vector3 home = HarpoonHome();
        if (justFired) { flightShift = home - head; ropeWas = 0f; ropeSag = 0f; }
        flightShift *= Mathf.Exp(-10f * dt);
        if (state != Harpoon.Ready && state != Harpoon.Flying) flightShift = Vector3.zero;
        Vector3 at = head + flightShift;

        // Its point always away from the gun: it's wound in by the ring behind its head, tail first, back into the barrel.
        Vector3 along = at - home;
        if (along.sqrMagnitude > 0.04f) headLook.transform.rotation = Quaternion.LookRotation(along);
        else if (gun != null) headLook.transform.rotation = gun.transform.rotation;
        Vector3 ring = at + headLook.transform.rotation * HarpoonLooks.Ring;
        Vector3 from = Muzzle();
        if (gun != null) from = LifeSize(gun.transform.TransformPoint(HarpoonLooks.OffReel(gun.transform.InverseTransformPoint(ring))), eye, handScale);
        float size = HarpoonLooks.Rope.DrawnSize(Vector3.Distance(at, from), handScale);
        headLook.transform.position = handScale < 1f ? eye + (at - eye) * size : at;
        headLook.transform.localScale = Vector3.one * (handScale < 1f ? size : 1f);

        // It hangs a little, and pulls straight while it's wound in with something on it. (Only you and the host know the
        // key is held: everyone else sees it by the rope getting shorter.)
        float length = Vector3.Distance(ring, from), longer = length - ropeWas;
        ropeWas = length;
        bool pulling = state == Harpoon.Hooked && ((base.IsOwner && reelSent) || (IsServerInitialized && reelHeld) || longer < -0.5f * dt);
        float sag = pulling ? 0f : state == Harpoon.Hooked && w.Rope - length < 0.5f ? 0.003f : state == Harpoon.Returning ? 0.012f : 0.03f;
        ropeSag = Mathf.MoveTowards(ropeSag, sag, dt * (sag < ropeSag ? 0.25f : 0.06f));
        reelTurn = HarpoonLooks.Turn(reelTurn, longer, dt);
        rope.Draw(ring, from, ropeSag, eye, handScale);
    }

    // The gun as this PC shows it: in your own hands (drawn smaller and nearer to your eyes than life, FirstPersonHands) or
    // in your Keeper's for everyone else. Null while it's not out.
    private GameObject GunShown(out Vector3 eye, out float handScale)
    {
        bool mine = base.IsOwner && view != null;
        ItemData held = inventory != null ? inventory.HeldItem : null;
        GameObject gun = held == null || held.weapon == null || !held.weapon.tethered ? null : mine ? inventory.ViewVisual : inventory.HandVisual;
        Camera cam = mine ? view : Camera.main;
        eye = cam != null ? cam.transform.position : transform.position;
        handScale = mine && gun != null ? Mathf.Min(1f, gun.transform.lossyScale.x / Mathf.Max(0.01f, held.viewScale)) : 1f;
        return gun;
    }

    // Where a point on your own hands' gun would be at life size: on the same line from your eyes, so it looks the same.
    private static Vector3 LifeSize(Vector3 drawn, Vector3 eye, float handScale) =>
        handScale < 1f ? eye + (drawn - eye) / handScale : drawn;

    // Where the harpoon sits in the barrel, at life size.
    private Vector3 HarpoonHome()
    {
        GameObject gun = GunShown(out Vector3 eye, out float handScale);
        return gun != null ? LifeSize(gun.transform.TransformPoint(HarpoonLooks.Home), eye, handScale) : Muzzle();
    }

    // This PC's copy flies on; once it lands or is spent it waits there for the host's word.
    private void StepLocal(WeaponData w, float dt)
    {
        if (w != null && !lLanded && HarpoonFlight.Step(w, ref lPos, ref lVel, ref lFlown, ref lUnder, dt, out _, out bool spent) | spent)
            lLanded = true;
        head = lPos;
    }

    // Where the rope leaves if the gun itself isn't showing: in front of your view for you, at the gun hand for everyone else.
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
            rope = new HarpoonLooks.Rope();
        }
        if (headLook == null || headShown == on) return;
        headShown = on;
        headLook.SetActive(on);
        rope.Show(on);
    }

    // Host: the first thing a swing reaches that can take a hit (players and our own boat don't count). widthScale /
    // reachScale shape a blade's swipe (wide) or stab (narrow, longer).
    private bool Swing(WeaponData w, Vector3 eyes, Vector3 dir, float damage, float widthScale, float reachScale) =>
        Swing(w, eyes, dir, damage, widthScale, reachScale, out _);

    private bool Swing(WeaponData w, Vector3 eyes, Vector3 dir, float damage, float widthScale, float reachScale, out Vector3 point)
    {
        if (!FindSwingTarget(w, eyes, dir, widthScale, reachScale, out IDamageable target, out point)) return false;
        ServerHitLanded(target.TakeHit(new HitInfo { damage = damage, kind = w.killType, point = point, direction = dir, attacker = NetworkObject }));
        PlayHitSound(w, point);
        Debug.Log($"[Weapons] {w.name} hit something at {point} (damaged).");
        return true;
    }

    // The first thing a swing of this shape reaches that can take a hit. Used by the host to deal it, and by the
    // owner to feel it land straight away.
    private static bool FindSwingTarget(WeaponData w, Vector3 eyes, Vector3 dir, float widthScale, float reachScale,
                                        out IDamageable target, out Vector3 point)
    {
        RaycastHit[] hits = Physics.SphereCastAll(eyes, w.meleeRadius * widthScale, dir, w.meleeRange * reachScale, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        target = null;
        RaycastHit chosen = default;
        foreach (RaycastHit h in hits)
        {
            IDamageable d = h.collider.GetComponentInParent<IDamageable>();
            if (d == null || h.distance >= best) continue;
            best = h.distance;
            target = d;
            chosen = h;
        }
        point = target == null ? Vector3.zero : chosen.point == Vector3.zero ? eyes + dir * chosen.distance : chosen.point;
        return target != null;
    }

    private static void PlayHitSound(WeaponData w, Vector3 point)
    {
        if (w.hitSound != null) SoundMix.PlayAt(w.hitSound, point);
        else Sfx.Play(w.killType == KillType.Blade ? "creature_hit" : "hammer_hit", point, 0.8f, 25f);
    }

    // The weapon's own sound if it has one, else a shared one: a gunshot for guns (WeaponSounds), the harpoon's for the rest.
    private static AudioClip FireClip(WeaponData w) =>
        w.fireSound != null ? w.fireSound : w.killType == KillType.Gun ? (w.pellets > 1 ? WeaponSounds.Blast : WeaponSounds.Shot)
        : w.tethered || w.UsesAmmo ? Sfx.Clip("harpoon_fire") : null;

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
