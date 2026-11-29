// Lanternwake - SupplyChest
// The boat's ammo box: look at it with a gun that isn't full and press E to refill every gun you carry, free.
// Not networked itself: your PlayerWeapons asks the host, which checks you're standing at a chest.
// Lanternwake → Combat → Add Supply Chest At Scene View puts one on the boat.
using System.Collections.Generic;
using UnityEngine;

public class SupplyChest : MonoBehaviour, IInteractable
{
    [Tooltip("Host check: how close you must be to refill (m). A bit more than your reach, for lag.")]
    [SerializeField] private float range = 4f;

    private static readonly List<SupplyChest> all = new List<SupplyChest>();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    /// <summary>Host: is there a chest within reach of this point?</summary>
    public static bool IsNear(Vector3 position)
    {
        foreach (SupplyChest chest in all)
            if (chest != null && Vector3.Distance(chest.transform.position, position) <= chest.range) return true;
        return false;
    }

    public bool CanInteract(PlayerInteractor who) => Weapons(who) != null && Weapons(who).NeedsAmmo();
    public string GetPrompt(PlayerInteractor who) => CanInteract(who) ? "Refill" : null;
    public void Interact(PlayerInteractor who) => Weapons(who)?.RequestRefill();

    private static PlayerWeapons Weapons(PlayerInteractor who) => who != null ? who.GetComponent<PlayerWeapons>() : null;
}
