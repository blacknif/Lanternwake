// Lanternwake - SellZone
// The marked area on the dock where the crew sells loot. Put items in it (they can still be picked back up), then hold
// E at the bell beside it: the host sells every item in the zone and adds their Sea Glass to the crew purse.
// The sign shows what the zone holds right now. Each PC works that out itself from the items it can see (they're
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
    private string shownSign;
    private AudioSource bellSource;

    public float HoldSeconds => holdSeconds;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        WorldFonts.Use(signText);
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
            if (item.Data.seaGlassValue > 0) { sellCount++; sellTotal += item.Data.seaGlassValue; }
            else unsellable++;   // tools (Lantern, Bell) are worth 0: they stay in the zone
        }
    }

    private void ShowSign()
    {
        if (signText == null) return;
        string text = sellCount == 0
            ? "<b>SELL ZONE</b>\n<size=60%>Put loot here, then ring the bell</size>"
            : $"<b>SELL ZONE</b>\n<size=70%>{Items(sellCount)}  ·  <color=#F5A623>{sellTotal} Sea Glass</color></size>";
        if (unsellable > 0) text += "\n<size=50%>Tools can't be sold</size>";
        if (text == shownSign) return;
        shownSign = text;
        signText.text = text;
    }

    private static string Items(int n) => n == 1 ? "1 item" : $"{n} items";

    // ============ The bell (IInteractable: its collider is a child of this object) ============
    public bool CanInteract(PlayerInteractor who) => sellCount > 0 && Time.time - lastAsked > 1f;

    public string GetPrompt(PlayerInteractor who) =>
        sellCount > 0 ? $"Hold to sell {Items(sellCount)}  ·  {sellTotal} Sea Glass" : "Put loot in the zone to sell it";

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
        foreach (WorldItem item in inside)
        {
            int worth = item.Data.seaGlassValue;
            if (worth <= 0 || !item.IsSpawned || !item.TryTake()) continue;   // TryTake: nobody can pick it up mid-sale
            sold++;
            value += worth;
            ServerManager.Despawn(item.NetworkObject);   // gone for everyone (a scene item is just switched off)
        }
        if (sold == 0) return;
        int total = 0;
        if (CrewPurse.Instance != null) { CrewPurse.Instance.Add(value); total = CrewPurse.Instance.SeaGlass; }
        else Debug.LogWarning("[SellZone] No CrewPurse in the scene: the Sea Glass went nowhere. Run Lanternwake → Economy → Add Sell Zone To Selected Dock.", this);
        SoldObserversRpc(sold, value, total);
    }

    // Everyone: the bell rings at the dock, and the whole crew sees what the sale earned. The new total comes with it,
    // so the number and the "+60" change together (the purse's own sync can land a moment later).
    [ObserversRpc]
    private void SoldObserversRpc(int sold, int value, int total)
    {
        Ring();
        if (CrewPurse.Instance != null) GameHud.SetPurse(total);
        GameHud.ShowToast($"Sold {Items(sold)}  ·  +{value} Sea Glass");
        GameHud.ShowPurseGain(value);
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
        }
        bellSource.PlayOneShot(BellSound.Clip);
    }
}
