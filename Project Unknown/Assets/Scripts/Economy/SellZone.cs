// Lanternwake - SellZone
// The marked area on the dock where the crew sells loot. Put items in it (they can still be picked back up), then hold
// E at the bell beside it: the host sells every item in the zone and adds their Sea Glass to the crew purse.
// The sign is an amber SELL sticker; when there's loot in the zone, a second sticker pops out under it with the gem and
// what it's worth (no other words, Chu 24 Nov). Each PC works that out itself from the items it can see (they're
// networked, so every PC sees the same ones), so nothing is sent until someone rings the bell; the host counts again
// before it pays out, so only what's really there gets sold.
// Lanternwake → Economy → Add Sell Zone To Selected Dock builds it: this trigger box, a border, the sign and the bell.
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SellZone : NetworkBehaviour, IInteractable, IHoldToUse
{
    /// <summary>Host: the crew sold something (at the bell, or to a shopkeeper). Bearing counts these.</summary>
    public static event System.Action Sold;
    public static void RaiseSold() => Sold?.Invoke();

    [Tooltip("The sign's text (the TextMeshPro on the board).")]
    [SerializeField] private TextMeshPro signText;
    [Tooltip("The bell model: where its sound comes from.")]
    [SerializeField] private Transform bell;
    [Tooltip("Seconds E must be held at the bell to sell.")]
    [SerializeField, Min(0f)] private float holdSeconds = 1f;
    [Tooltip("The host only accepts a sale from a player this close to the bell (m).")]
    [SerializeField, Min(1f)] private float maxRingDistance = 4f;
    [Tooltip("How far away the bell can be heard (m).")]
    [SerializeField, Min(1f)] private float bellRange = 40f;

    private const float ScanInterval = 0.25f;   // the sign doesn't need to be faster than this

    private BoxCollider area;
    private readonly List<WorldItem> inside = new List<WorldItem>();
    private int sellCount, sellTotal, unsellable;
    private float nextScan;
    private float lastAsked = -10f;   // this PC: when you last rang (hides the prompt for a moment)
    private float lastSale = -10f;    // host: when the zone last sold
    private WorldSticker signSticker, totalSticker;
    private int shownTotal = -1;
    private AudioSource bellSource;

    public float HoldSeconds => holdSeconds;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        MakeSign();
        area.isTrigger = true;   // marks the area only: nothing bumps into it (it's on Ignore Raycast, so no look ray hits it either)
    }

    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + ScanInterval;
        Scan();
        ShowSign();
    }

    // Every item lying in the box right now, and what the sellable ones are worth.
    private void Scan()
    {
        inside.Clear();
        sellCount = sellTotal = unsellable = 0;
        Vector3 centre = transform.TransformPoint(area.center);
        Vector3 half = Vector3.Scale(area.size, transform.lossyScale) * 0.5f;
        foreach (Collider c in Physics.OverlapBox(centre, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            WorldItem item = c.GetComponentInParent<WorldItem>();
            if (item == null || item.Data == null || inside.Contains(item)) continue;
            inside.Add(item);
            if (item.Data.seaGlassValue > 0) { sellCount++; sellTotal += item.Data.SellPrice(item.Grade); }
            else unsellable++;   // tools (Lantern, Bell) are worth 0: they stay in the zone
        }
    }

    // The stickers sit where the old text was on the board, facing the same way; the old text stays, hidden.
    private void MakeSign()
    {
        if (signText == null) return;
        Color navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
        // In front of the board's frame, not on its panel: the frame's rails stand ~8 cm proud and hid the top of SELL
        // (24 Nov). The text faces away from you (TextMeshPro's way), so towards you is its -forward.
        Vector3 face = signText.transform.position - signText.transform.forward * 0.1f;
        signSticker = WorldSticker.Create(signText.transform.parent, "SellSticker", 0.1f, new Color32(0xF5, 0xA6, 0x23, 0xFF), navy,
                                          WorldSticker.Facing.Fixed);
        signSticker.transform.SetPositionAndRotation(face + signText.transform.up * 0.075f, signText.transform.rotation);
        signSticker.Set("SELL");
        totalSticker = WorldSticker.Create(signText.transform.parent, "SellTotalSticker", 0.07f, new Color32(0xF4, 0xEF, 0xE4, 0xFF), navy,
                                           WorldSticker.Facing.Fixed);
        totalSticker.transform.SetPositionAndRotation(face - signText.transform.up * 0.1f, signText.transform.rotation);
        totalSticker.gameObject.SetActive(false);
        signText.gameObject.SetActive(false);
    }

    private void ShowSign()
    {
        if (totalSticker == null || sellTotal == shownTotal) return;
        shownTotal = sellTotal;
        bool any = sellCount > 0;
        if (totalSticker.gameObject.activeSelf != any) totalSticker.gameObject.SetActive(any);
        if (any) totalSticker.Set(sellTotal.ToString(), withGem: true);   // pops each time the total changes
    }


    // ============ The bell (IInteractable: its collider is a child of this object) ============
    public bool CanInteract(PlayerInteractor who) => sellCount > 0 && Time.time - lastAsked > 1f;

    public string GetPrompt(PlayerInteractor who) => sellCount > 0 ? "Sell" + GameHud.Price(sellTotal) : null;   // empty zone: nothing to say

    public void Interact(PlayerInteractor who)
    {
        lastAsked = Time.time;   // so the prompt doesn't offer it again while the host is selling
        SellServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    private void SellServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;   // the player object the spawner gave this connection
        if (player == null) return;
        Vector3 ringAt = bell != null ? bell.position : transform.position;
        if (Vector3.Distance(player.transform.position, ringAt) > maxRingDistance) return;   // too far: refuse
        if (Time.time - lastSale < 1f) return;   // two crewmates ringing at once sell once
        lastSale = Time.time;

        Scan();   // count again here: only what's really in the zone on the host gets paid for
        int sold = 0, value = 0;
        var soldIds = new List<string>();
        foreach (WorldItem item in inside)
        {
            int worth = item.Data.SellPrice(item.Grade);
            if (worth <= 0 || !item.IsSpawned || !item.TryTake()) continue;   // TryTake: nobody can pick it up mid-sale
            sold++;
            value += worth;
            soldIds.Add(item.Data.Id);
            ServerManager.Despawn(item.NetworkObject);   // gone for everyone (a scene item is just switched off)
        }
        if (sold == 0) return;
        if (ShopRequests.Instance != null) value += ShopRequests.Instance.OnSold(soldIds);   // + any finished order's bonus
        int total = 0;
        if (CrewPurse.Instance != null) { CrewPurse.Instance.Add(value); total = CrewPurse.Instance.SeaGlass; }
        else Debug.LogWarning("[SellZone] No CrewPurse in the scene: the Sea Glass went nowhere. Run Lanternwake → Economy → Add Sell Zone To Selected Dock.", this);
        SoldObserversRpc(sold, value, total);
        RaiseSold();
    }

    // Everyone: the bell rings at the dock, and the whole crew sees what the sale earned. The new total comes with it,
    // so the number and the "+60" change together (the purse's own sync can land a moment later).
    [ObserversRpc]
    private void SoldObserversRpc(int sold, int value, int total)
    {
        Ring();
        if (CrewPurse.Instance != null) GameHud.SetPurse(total);   // the purse pops "+60" by itself: no words needed
    }

    private void Ring()
    {
        if (bellSource == null)
        {
            Transform at = bell != null ? bell : transform;
            bellSource = at.gameObject.AddComponent<AudioSource>();
            bellSource.playOnAwake = false;
            bellSource.spatialBlend = 1f;   // heard from where the bell is
            bellSource.rolloffMode = AudioRolloffMode.Linear;
            bellSource.minDistance = 3f;
            bellSource.maxDistance = bellRange;
            SoundMix.Route(bellSource, SoundChannel.Effects);
        }
        bellSource.PlayOneShot(BellSound.Clip);
    }
}
