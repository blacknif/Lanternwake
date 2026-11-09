// Lanternwake - IInteractable
// Anything a player can use by looking at it and pressing E (the helm now; shelves, the bell, the map table later).
// Put it on the object with the collider, or on any parent of it.
public interface IInteractable
{
    // False = show the prompt as information only, with no key (e.g. "Someone is at the helm").
    bool CanInteract(PlayerInteractor who);

    // Short text after the key, e.g. "Take the helm". Null = show nothing.
    string GetPrompt(PlayerInteractor who);

    // Runs on the interacting player's own client. Anything that matters must go to the host in a ServerRpc.
    void Interact(PlayerInteractor who);
}
