// Lanternwake - PlayerInteractor
// Lets your player use things: a short ray from your eyes finds what you're looking at, the HUD shows "E  Take the helm",
// and E uses it (or holding E fills a bar first, for IHoldToUse things like the sell bell). Runs only for your own player.
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMovement))]
public class PlayerInteractor : NetworkBehaviour
{
    [Tooltip("How far you can reach, in metres.")]
    [SerializeField, Min(0.5f)] private float reach = 2.5f;
    [Tooltip("What the look ray can hit. Untick the Player layer so you never target yourself or other players.")]
    [SerializeField] private LayerMask interactMask = ~0;

    // Your own player on this PC (null until you've spawned).
    public static PlayerInteractor Local { get; private set; }

    public PlayerMovement Movement { get; private set; }
    public PlayerInventory Inventory { get; private set; }   // items ask it "is there room?" and "pick me up"

    // Something (like the helm) has taken over your controls: stop looking for other things to use.
    public bool Busy { get; set; }

    /// <summary>What you're holding E on right now (a hold-to-use thing), or null; and for how long (s). The hammer
    /// swings and knocks off these while you fix a leak.</summary>
    public IInteractable HoldTarget => held > 0f ? holdTarget : null;
    public float HeldTime => held;

    private Camera view;

    // Hold-to-use (IHoldToUse): what you're holding E on, for how long, and "used it, now let go first".
    private IInteractable holdTarget;
    private float held;
    private bool waitForRelease;

    private void Awake()
    {
        Movement = GetComponent<PlayerMovement>();
        Inventory = GetComponent<PlayerInventory>();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!IsOwner) return;
        Local = this;
        view = GetComponentInChildren<Camera>(true);   // Player/OwnerObjects/Camera
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        if (Local != this) return;
        Local = null;
        GameHud.SetPrompt(null, false);
        GameHud.SetPromptProgress(0f);
    }

    private void Update()
    {
        if (!IsOwner || view == null) return;

        IInteractable target = null;
        string prompt = null;
        bool usable = false;
        if (!Busy && !Movement.InUIMode)
        {
            Ray ray = new Ray(view.transform.position, view.transform.forward);
            // Never the Ignore Raycast layer (2): the big weather-area trigger boxes live there. Always the Item layer
            // (dropped loot lives there, and the prefab's mask was set before that layer existed).
            if (Physics.Raycast(ray, out RaycastHit hit, reach, (interactMask | GameLayers.ItemMask) & ~(1 << 2), QueryTriggerInteraction.Collide))
            {
                target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null)
                {
                    prompt = target.GetPrompt(this);
                    usable = prompt != null && target.CanInteract(this);
                }
            }
        }
        // Swum far from the boat with nothing to use: offer the way back (PlayerMovement handles holding R).
        string key = "E";
        if (prompt == null && !Busy && !Movement.InUIMode && Movement.CanReturnToBoat)
        {
            prompt = "Back to boat";
            usable = true;
            key = "R";
            target = null;
        }
        GameHud.SetPrompt(prompt, usable, key);

        Keyboard kb = Keyboard.current;
        bool eHeld = kb != null && kb.eKey.isPressed;
        float progress = 0f;
        if (usable && target != null && kb != null)
        {
            if (target is IHoldToUse hold && hold.HoldSeconds > 0f)
            {
                // Hold E (the sell bell, shop shelves): the bar under the prompt fills; let go and it starts again.
                if (target != holdTarget) { holdTarget = target; held = 0f; }
                held = eHeld && !waitForRelease ? held + Time.deltaTime : 0f;
                progress = held / hold.HoldSeconds;
                if (held >= hold.HoldSeconds)
                {
                    target.Interact(this);
                    held = progress = 0f;
                    waitForRelease = true;   // keep holding and nothing happens again until you let go
                }
            }
            else if (kb.eKey.wasPressedThisFrame)
                target.Interact(this);
        }
        else
        {
            holdTarget = null;
            held = 0f;
        }
        if (!eHeld) waitForRelease = false;
        GameHud.SetPromptProgress(progress);
    }
}
