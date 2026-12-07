// Lanternwake - CoralPillar
// A coral pillar in Old Snapjaw's arena. If he charges into one he crashes: the pillar breaks and his shell is knocked
// open (a free stun, worth ★★★ if it ends the fight). Players can hide behind them. They stand again when he digs back
// in. Not networked itself: the boss syncs which pillars are broken and tells each PC to show it.
// Summoning (SnapjawSummoning): hold E on it while carrying a key item to place it ("Place"); with all four in and him
// asleep after a lost fight, hold E to call him again ("Wake").
// Lanternwake → Combat → Add Coral Pillars Round Old Snapjaw makes four (placeholder look) and hands them to him.
using UnityEngine;

public class CoralPillar : MonoBehaviour, IInteractable, IHoldToUse
{
    [Tooltip("How thick it is (m radius): he crashes when his body reaches this.")]
    [SerializeField] private float radius = 0.9f;
    [Tooltip("The part that breaks off (\"Top\"; its collider goes with it).")]
    [SerializeField] private GameObject top;
    [Tooltip("Shown once it's broken (\"Rubble\").")]
    [SerializeField] private GameObject rubble;

    public float Radius => radius;
    public bool IsBroken { get; private set; }

    private void Awake()
    {
        if (top == null) top = transform.Find("Top")?.gameObject;
        if (rubble == null) rubble = transform.Find("Rubble")?.gameObject;
        SetBroken(false, false);
    }

    /// <summary>Every PC: show it broken or standing. `crash` = it just broke now (a burst of bits).</summary>
    public void SetBroken(bool broken, bool crash)
    {
        IsBroken = broken;
        if (top != null) top.SetActive(!broken);
        if (rubble != null) rubble.SetActive(broken);
        if (crash)
        {
            FogWisps.Puff(transform.position + Vector3.up * 1.5f, 10);
            LanternFlare.Play(transform.position + Vector3.up * 1.5f, new Color(1f, 0.85f, 0.75f), 3f);
        }
    }

    // ============ Summoning: your own PC ============
    public float HoldSeconds => 1f;

    private int Index => SnapjawSummoning.Instance != null ? SnapjawSummoning.Instance.PillarIndex(this) : -1;

    public bool CanInteract(PlayerInteractor who)
    {
        SnapjawSummoning s = SnapjawSummoning.Instance;
        int i = Index;
        return s != null && (s.CanPlace(i, who) || s.CanWake(i));
    }

    public string GetPrompt(PlayerInteractor who)
    {
        SnapjawSummoning s = SnapjawSummoning.Instance;
        int i = Index;
        if (s == null) return null;
        return s.CanPlace(i, who) ? "Place" : s.CanWake(i) ? "Wake" : null;
    }

    public void Interact(PlayerInteractor who)
    {
        SnapjawSummoning s = SnapjawSummoning.Instance;
        int i = Index;
        if (s == null || i < 0) return;
        if (s.CanPlace(i, who)) s.PlaceServerRpc(i);
        else if (s.CanWake(i)) s.WakeServerRpc(i);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.5f, 0.6f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 1.5f, radius);
    }
}
