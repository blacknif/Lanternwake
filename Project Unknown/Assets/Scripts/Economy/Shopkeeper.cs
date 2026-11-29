// Lanternwake - Shopkeeper
// The person behind the counter: a placeholder Keeper in teal until our own shopkeeper is designed in VRoid. Watches
// whoever comes close (each PC turns the head toward its own player) and buys whatever you're holding: look at them
// and hold E, the host takes ONE of the held item and adds its Sea Glass to the crew purse, and the shopkeeper nods
// and says a line. The sell zone outside still sells a whole pile at once.
// Lives under a Shop building; Lanternwake → Economy → Build Shop At Scene View sets it up.
using TMPro;
using UnityEngine;

public class Shopkeeper : MonoBehaviour, IInteractable, IHoldToUse
{
    [Tooltip("The Keeper model's Animator (stands idle: Locomotion at Speed 0).")]
    [SerializeField] private Animator animator;
    [Tooltip("The model's KeeperLook: dressed in this colour so nobody mistakes them for a crewmate.")]
    [SerializeField] private KeeperLook look;
    [SerializeField] private Color coatColour = new Color32(0x4F, 0xC1, 0xB6, 0xFF);   // lantern teal
    [Tooltip("The line they say after buying something (floats above their head).")]
    [SerializeField] private TextMeshPro speech;
    [Tooltip("Seconds E must be held to sell what's in your hands.")]
    [SerializeField, Min(0f)] private float holdSeconds = 0.5f;
    [Tooltip("They turn their head to watch a player this close (m).")]
    [SerializeField, Min(1f)] private float watchDistance = 6f;
    [SerializeField] private string[] thanks =
    {
        "A fine find!", "That'll fetch a good price.", "Pleasure doing business.", "The sea's been kind to you.",
        "I'll take it!", "Bring me more like that."
    };

    private const float HeadYawLimit = 70f, HeadPitchLimit = 30f, NodSeconds = 0.7f, SpeechSeconds = 2.5f;

    private Shop shop;
    private Transform head;
    private float headYaw, headPitch, nodStart = -10f, speechUntil, lastAsked = -10f;
    private WorldSticker bubble;   // the line, on a cream sticker where the old text was (the old text stays, hidden)

    public float HoldSeconds => holdSeconds;

    internal void Bind(Shop owner) => shop = owner;

    private void Start()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;      // stays behind the counter
            animator.SetBool("Grounded", true);    // Locomotion at Speed 0 = standing idle
            head = animator.GetBoneTransform(HumanBodyBones.Head);
        }
        if (look != null) look.SetCrewColour(coatColour);
        if (speech != null)
        {
            bubble = WorldSticker.Create(speech.transform.parent, "SpeechSticker", 0.07f, new Color32(0xF4, 0xEF, 0xE4, 0xFF),
                                         new Color32(0x0F, 0x1B, 0x26, 0xFF), WorldSticker.Facing.Upright);
            bubble.transform.position = speech.transform.position;
            bubble.gameObject.SetActive(false);
            speech.gameObject.SetActive(false);
        }
    }

    // ============ IInteractable (runs on your own PC) ============
    private static ItemData Held(PlayerInteractor who) => who != null && who.Inventory != null ? who.Inventory.HeldItem : null;

    public bool CanInteract(PlayerInteractor who)
    {
        ItemData held = Held(who);
        return shop != null && held != null && held.seaGlassValue > 0;
    }

    public string GetPrompt(PlayerInteractor who)
    {
        if (shop == null) return null;
        ItemData held = Held(who);
        if (held == null) return null;                          // empty hands: nothing to sell, nothing to say
        if (held.seaGlassValue <= 0) return "Can't sell";      // tools
        return "Sell" + GameHud.Price(held.SellPrice(who.Inventory.HeldGrade));
    }

    public void Interact(PlayerInteractor who)
    {
        if (Time.time - lastAsked <= 0.6f) return;   // the host is still answering the last one
        lastAsked = Time.time;
        shop.RequestSellHeld();
    }

    /// <summary>Every PC, after the host bought something: a nod and a line.</summary>
    public void React()
    {
        nodStart = Time.time;
        if (bubble != null && thanks.Length > 0)
        {
            bubble.gameObject.SetActive(true);
            bubble.Set(thanks[Random.Range(0, thanks.Length)]);   // pops in
            bubble.Alpha = 1f;
            speechUntil = Time.time + SpeechSeconds;
        }
    }

    // ============ Head and speech (after the Animator has posed the body) ============
    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (head != null)
        {
            // Turn toward this PC's player if they're close and in front, within what a neck can do; smoothly.
            float wantYaw = 0f, wantPitch = 0f;
            if (cam != null)
            {
                Vector3 local = transform.InverseTransformPoint(cam.transform.position) - transform.InverseTransformPoint(head.position);
                if (local.magnitude < watchDistance && local.z > 0f)
                {
                    wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -HeadYawLimit, HeadYawLimit);
                    wantPitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -HeadPitchLimit, HeadPitchLimit);
                }
            }
            float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
            headYaw = Mathf.Lerp(headYaw, wantYaw, k);
            headPitch = Mathf.Lerp(headPitch, wantPitch, k);
            float nodAge = Time.time - nodStart;
            float nod = nodAge >= 0f && nodAge < NodSeconds ? 18f * Mathf.Sin(nodAge / NodSeconds * Mathf.PI) : 0f;   // down and back up
            // Turn around the body's own axes (up for yaw, right for pitch), on top of the animated pose.
            Quaternion turn = Quaternion.AngleAxis(headYaw, transform.up) * Quaternion.AngleAxis(headPitch + nod, transform.right);
            head.rotation = turn * head.rotation;
        }

        if (bubble != null && bubble.gameObject.activeSelf)
        {
            float left = speechUntil - Time.time;
            bubble.Alpha = Mathf.Clamp01(left / 0.4f);   // fades over its last 0.4 s (it turns to face you by itself)
            if (left <= 0f) bubble.gameObject.SetActive(false);
        }
    }
}
