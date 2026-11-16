// Lanternwake - PlayerInteractor
// Lets your player use things: a short ray from your eyes finds what you're looking at, the HUD shows "E  Take the helm",
// and E uses it. Runs only for your own player.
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

    private Camera view;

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
            // Never the Ignore Raycast layer (2): the big weather-area trigger boxes live there.
            if (Physics.Raycast(ray, out RaycastHit hit, reach, interactMask & ~(1 << 2), QueryTriggerInteraction.Collide))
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
            prompt = "Hold to return to the boat";
            usable = true;
            key = "R";
            target = null;
        }
        GameHud.SetPrompt(prompt, usable, key);

        Keyboard kb = Keyboard.current;
        if (usable && target != null && kb != null && kb.eKey.wasPressedThisFrame)
            target.Interact(this);
    }
}
