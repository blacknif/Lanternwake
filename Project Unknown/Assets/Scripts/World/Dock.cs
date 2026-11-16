// Lanternwake - Dock
// A dock players spawn on and boats moor at. Lanternwake → World → Build Dock At Scene View makes one (placeholder
// planks, posts, steps up from the water). Its MooringPoint child is where a moored boat's middle sits, facing out
// to sea; BoatMooring finds docks through the static list.
using System.Collections.Generic;
using UnityEngine;

public class Dock : MonoBehaviour
{
    [Tooltip("Child 'MooringPoint': where a moored boat's middle goes (its blue arrow = the way the bow points).")]
    [SerializeField] private Transform mooringPoint;

    private static readonly List<Dock> all = new List<Dock>();
    public static IReadOnlyList<Dock> All => all;

    public Transform MooringPoint => mooringPoint;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void OnDrawGizmos()
    {
        if (mooringPoint == null) return;
        Gizmos.color = new Color(0.31f, 0.76f, 0.71f);   // teal: where the boat moors
        Vector3 p = mooringPoint.position;
        Gizmos.DrawWireSphere(p, 0.5f);
        Gizmos.DrawLine(p, p + mooringPoint.forward * 7f);   // bow
        Gizmos.DrawLine(p, p - mooringPoint.forward * 7f);
    }
}
