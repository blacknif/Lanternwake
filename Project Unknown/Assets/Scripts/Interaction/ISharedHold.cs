// Lanternwake - ISharedHold
// Add to an IInteractable that the crew holds E on together (the lighthouse lamp): instead of each player's own bar,
// the host counts everyone holding and one shared bar fills (faster with more hands). PlayerInteractor tells it when
// your E goes down or up while you look at it, and shows SharedProgress under the prompt.
public interface ISharedHold
{
    // True while it wants a crew hold (false = a normal tap / hold, e.g. placing the Ember Heart first).
    bool SharedHoldNow { get; }

    // 0-1, the same on every PC.
    float SharedProgress { get; }

    // Runs on the player's own PC: they started (true) or stopped (false) holding E on it. Send it to the host.
    void SetHolding(PlayerInteractor who, bool holding);
}
