// Lanternwake - RequestBoardRow
// One order on the request board (RequestBoardSign makes one per row). Not taken: press E to take it for the crew.
// Taken, and you carry what it asks for: press E to hand it in (the prompt shows what you'll get). Taken, nothing to
// hand in: hold E to give it back. The host checks everything (ShopRequests); here only the prompt.
using UnityEngine;

public class RequestBoardRow : MonoBehaviour, IInteractable, IHoldToUse
{
    public int Index;

    private const float GiveBackSeconds = 1f;   // a hold, so a stray tap can't drop an order you're working on
    private static float acceptedAt = -10f;
    private float handedInAt = -10f;            // don't offer the same items again while the host is taking them

    private static bool TryGet(int index, out ShopRequests requests, out RequestEntry entry)
    {
        requests = ShopRequests.Instance;
        entry = default;
        if (requests == null || index < 0 || index >= requests.Open.Count) return false;
        entry = requests.Open[index];
        return true;
    }

    private static int HandInValue(RequestEntry e, PlayerInteractor who) =>
        who != null ? ShopRequests.HandInValue(e, who.Inventory) : 0;

    // Tap to take or hand in; hold to give back (only when you have nothing for it).
    public float HoldSeconds
    {
        get
        {
            if (!TryGet(Index, out _, out RequestEntry e) || !e.Accepted) return 0f;
            return HandInValue(e, PlayerInteractor.Local) > 0 ? 0f : GiveBackSeconds;
        }
    }

    public bool CanInteract(PlayerInteractor who) =>
        TryGet(Index, out ShopRequests r, out RequestEntry e) && !e.Done && (e.Accepted || r.CanAcceptMore)
        && Time.time - handedInAt > 1f;

    public string GetPrompt(PlayerInteractor who)
    {
        if (!TryGet(Index, out _, out RequestEntry e) || e.Done) return null;
        if (!e.Accepted) return "Accept";
        int value = HandInValue(e, who);
        return value > 0 ? "Hand in" + GameHud.Price(value) : "Give back";
    }

    public void Interact(PlayerInteractor who)
    {
        if (!TryGet(Index, out ShopRequests r, out RequestEntry e) || e.Done) return;
        if (!e.Accepted) { r.Accept(Index); acceptedAt = Time.time; Sfx.Play2D("paper", 0.6f); return; }
        if (HandInValue(e, who) > 0) { r.HandIn(Index); handedInAt = Time.time; return; }
        // Not straight after taking it or handing something in: E still held from that press would fill this hold.
        if (Time.time - Mathf.Max(acceptedAt, handedInAt) > GiveBackSeconds + 2f) r.GiveBack(Index);
    }
}
