// Lanternwake - IHoldToUse
// Add to an IInteractable that should need E held down instead of tapped (the sell bell, shop shelves): a press you
// meant, not one you bumped. PlayerInteractor fills a bar under the prompt and calls Interact once it's full.
public interface IHoldToUse
{
    // Seconds E must be held. 0 or less = a normal tap.
    float HoldSeconds { get; }
}
