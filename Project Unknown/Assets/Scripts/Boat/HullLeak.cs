// Lanternwake - HullLeak
// One place on the inside of the hull that can spring a leak. BoatLeaks (on the Boat) decides when it leaks and when
// it's fixed — the host, so everyone agrees — and every PC shows it: a dark hole, water spraying in, a trickling sound.
// Look at it: hold E with a Repair Hammer in your hand (3 s, the hammer knocks away), or press E with a Repair Patch
// (at once, uses one up). Its +Z points into the boat. Lanternwake → Boat → Add Leaks makes a row of these on each side.
using UnityEngine;

public class HullLeak : MonoBehaviour, IInteractable, IHoldToUse
{
    [Tooltip("The hole in the planks, shown while leaking.")]
    [SerializeField] private GameObject hole;
    [Tooltip("Water spraying in (plays while leaking).")]
    [SerializeField] private ParticleSystem spray;
    [Tooltip("What the look ray finds (a trigger, on only while leaking).")]
    [SerializeField] private Collider useCollider;
    [Tooltip("How long E is held with the Repair Hammer (s).")]
    [SerializeField, Min(0.2f)] private float hammerSeconds = 3f;

    // One hammer blow every this many seconds; the head hits the wood this far through each blow.
    public const float BlowSeconds = 0.42f;
    private const float StrikeAt = 0.8f;

    private BoatLeaks leaks;
    private int index;
    private bool open;
    private AudioSource sound;
    private int lastBlow = -1;

    public bool IsOpen => open;

    /// <summary>BoatLeaks: this is leak number i of the boat (the number sent to the host).</summary>
    public void Bind(BoatLeaks owner, int i)
    {
        leaks = owner;
        index = i;
        SetOpen(false, false);
    }

    /// <summary>Every PC: start or stop leaking. loud = it just happened (the crack).</summary>
    public void SetOpen(bool value, bool loud)
    {
        open = value;
        if (hole != null) hole.SetActive(value);
        if (useCollider != null) useCollider.enabled = value;
        if (spray != null)
        {
            if (value) spray.Play();
            else spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // the last drops still fall
        }
        if (sound == null && (value || loud))
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.loop = true;
            sound.clip = LeakSounds.Trickle;
            sound.spatialBlend = 1f;                       // 3D: you find the leak by ear too
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 1.5f;
            sound.maxDistance = 14f;
            sound.volume = 0.35f;
            SoundMix.Route(sound, SoundChannel.Effects);
            sound.dopplerLevel = 0f;
        }
        if (sound == null) return;
        if (value && !sound.isPlaying) sound.Play();
        else if (!value && sound.isPlaying) sound.Stop();
        if (loud) sound.PlayOneShot(LeakSounds.Crack, 1.6f);
    }

    /// <summary>How the hammer in your hand turns while you hold E on a leak (degrees, about the fist's X): lift it,
    /// bring it down hard, settle. FirstPersonHands uses it; Update below knocks at the bottom of each blow.</summary>
    public static float HammerSwing(float heldTime)
    {
        float p = Mathf.Repeat(heldTime / BlowSeconds, 1f);
        float angle;
        if (p < 0.6f) { float s = p / 0.6f; angle = -35f * s * (2f - s); }        // lift (eases out at the top)
        else if (p < StrikeAt) { float s = (p - 0.6f) / (StrikeAt - 0.6f); angle = Mathf.Lerp(-35f, 18f, s * s); }   // down hard
        else angle = Mathf.Lerp(18f, 0f, (p - StrikeAt) / (1f - StrikeAt));      // the bounce back
        return angle * Mathf.Clamp01(heldTime / 0.15f);                            // eases in as you start
    }

    private void Update()
    {
        PlayerInteractor me = PlayerInteractor.Local;
        if (!open || me == null || !ReferenceEquals(me.HoldTarget, this)) { lastBlow = -1; return; }
        if (Repair(me) != RepairUse.Hammer) return;
        // Knock each time the head comes down (only you hear your own blows for now).
        int blow = Mathf.FloorToInt(me.HeldTime / BlowSeconds - StrikeAt);
        if (blow >= 0 && blow > lastBlow)
        {
            lastBlow = blow;
            if (sound != null) sound.PlayOneShot(LeakSounds.Knock, 1.2f);
        }
    }

    private static RepairUse Repair(PlayerInteractor who)
    {
        ItemData held = who != null && who.Inventory != null ? who.Inventory.HeldItem : null;
        return held != null ? held.repair : RepairUse.None;
    }

    // ============ IInteractable / IHoldToUse (your own PC) ============
    public float HoldSeconds => Repair(PlayerInteractor.Local) == RepairUse.Hammer ? hammerSeconds : 0f;   // a patch: just E

    public bool CanInteract(PlayerInteractor who) =>
        open && leaks != null && Repair(who) != RepairUse.None && !who.Inventory.IsPutAway;

    public string GetPrompt(PlayerInteractor who)
    {
        if (!open) return null;
        return Repair(who) switch
        {
            RepairUse.Hammer => "Fix",
            RepairUse.Patch => "Patch",
            _ => "Needs a hammer or patch",   // no key: a note on what fixes it
        };
    }

    public void Interact(PlayerInteractor who)
    {
        if (open && leaks != null) leaks.RequestRepair(index);
    }
}
